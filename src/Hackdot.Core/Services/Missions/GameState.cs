using System.Text.Json;
using Hackdot.Core.Models;
using Hackdot.Core.Models.Missions;

namespace Hackdot.Core.Services.Missions;

public enum FlagCheckResult
{
    /// <summary>Nothing was entered.</summary>
    Empty,

    /// <summary>The answer does not look like <c>FLAG{...}</c> at all.</summary>
    WrongFormat,

    Incorrect,

    Correct,

    /// <summary>Right, but remembered from last time: in a replay the flag has to be found again.</summary>
    NotFoundAgain,

    AlreadySolved,
}

public sealed class MissionProgress
{
    public int HintsUnlocked { get; set; }

    public bool Completed { get; set; }

    public int PointsEarned { get; set; }

    public int FailedAttempts { get; set; }

    /// <summary>The best result so far, 0–3. Never goes down.</summary>
    public int Stars { get; set; }
}

/// <summary>
/// The player's progress: which mission is active, which are solved, hints used and score.
/// Plain C# so it can be tested and saved; the UI only calls into it.
/// </summary>
public sealed class GameState
{
    /// <summary>
    /// What each hint costs, in percent of the mission's points. Hints get more specific – and more expensive.
    /// Using all three still leaves half the points: we want players to ask for help rather than give up.
    /// </summary>
    public static readonly IReadOnlyList<int> HintCostPercent = [10, 15, 25];

    /// <summary>The most stars a mission can give: solved, without hints, and in few commands (or with no wrong flags).</summary>
    public const int MaxStars = 3;

    private readonly Dictionary<string, MissionProgress> _progress = new(StringComparer.Ordinal);
    private readonly HashSet<string> _readMail;
    private readonly Dictionary<string, PhishingVerdict> _phishing = new(StringComparer.Ordinal);

    public GameState(MissionCatalog catalog, GameProgressSnapshot? snapshot = null)
    {
        if (catalog.Missions.Count == 0)
        {
            throw new ArgumentException("The catalog has no missions.", nameof(catalog));
        }

        Catalog = catalog;

        foreach (var (id, saved) in snapshot?.Missions ?? [])
        {
            if (catalog.Find(id) is { } mission)
            {
                _progress[id] = new MissionProgress
                {
                    Completed = saved.Completed,
                    HintsUnlocked = Math.Clamp(saved.HintsUnlocked, 0, mission.Hints.Count),
                    PointsEarned = Math.Clamp(saved.PointsEarned, 0, mission.Points),
                    FailedAttempts = Math.Max(0, saved.FailedAttempts),
                };
                _progress[id].Stars = RestoreStars(mission, _progress[id], saved.Stars);
            }
        }

        Achievements = new AchievementTracker(catalog, snapshot?.Achievements, snapshot?.Stats);

        // A save from before the Mail app existed: what has already arrived counts as read, so nobody returns to
        // twenty unread mails.
        foreach (var (id, verdict) in snapshot?.Phishing ?? [])
        {
            if (catalog.Phishing.Any(phish => phish.Id == id) && Enum.TryParse<PhishingVerdict>(verdict, out var parsed))
            {
                _phishing[id] = parsed;
            }
        }

        _readMail = new HashSet<string>(snapshot?.ReadMail ?? [], StringComparer.Ordinal);
        if (snapshot is not null && snapshot.ReadMail is null)
        {
            _readMail.UnionWith(Mailbox.Arrived(this).Select(message => message.Id));
        }

        ActiveMission = snapshot?.ActiveMissionId is { } activeId && catalog.Find(activeId) is { } active && IsUnlocked(active)
            ? active
            : catalog.Missions.FirstOrDefault(mission => !Progress(mission).Completed && IsUnlocked(mission)) ?? catalog.Missions[0];
        Run = new MissionRun();
    }

    public MissionCatalog Catalog { get; }

    /// <summary>Earned achievements and the counters behind them.</summary>
    public AchievementTracker Achievements { get; }

    /// <summary>The player's title, earned with points.</summary>
    public Rank Rank => Ranks.For(TotalScore);

    /// <summary>The mails that have arrived, newest first.</summary>
    public IReadOnlyList<MailMessage> Inbox => Mailbox.Arrived(this);

    public int UnreadMailCount => Inbox.Count(message => !IsRead(message));

    public bool IsRead(MailMessage message) => _readMail.Contains(message.Id);

    /// <returns><c>false</c> if it was already read.</returns>
    public bool MarkRead(MailMessage message) => _readMail.Add(message.Id);

    public MissionDefinition ActiveMission { get; private set; }

    public MissionProgress ActiveProgress => Progress(ActiveMission);

    /// <summary>The current go at the active mission.</summary>
    public MissionRun Run { get; private set; }

    /// <summary>The active mission is waiting for its flag: not solved yet, or being played again.</summary>
    public bool IsPlaying => !ActiveProgress.Completed || (Run.IsReplay && Run.StarsEarned is null);

    /// <summary>How many hints the player has open right now. A replay starts without any.</summary>
    public int HintsShown => Run.IsReplay ? Run.HintsUnlocked : ActiveProgress.HintsUnlocked;

    /// <summary>
    /// The most stars this run can still give: one for solving it, a second without hints, and a third for doing it
    /// neatly as well – in few commands, or with no wrong flags.
    /// </summary>
    public int StarsWithinReach
    {
        get
        {
            if (HintsShown > 0)
            {
                return 1;
            }

            // The first time through, wrong flags are remembered even if the page was reloaded in between.
            var wrongFlags = Run.IsReplay ? Run.FailedAttempts : ActiveProgress.FailedAttempts;
            var neat = ActiveMission.CommandLimit is { } limit ? Run.Commands <= limit : wrongFlags == 0;
            return neat ? MaxStars : MaxStars - 1;
        }
    }

    public int TotalStars => _progress.Values.Sum(progress => progress.Stars);

    /// <summary>Points from missions, plus the bonus for every phishing mail the player reported.</summary>
    public int TotalScore =>
        _progress.Values.Sum(progress => progress.PointsEarned)
        + Catalog.Phishing.Where(phish => Verdict(phish) == PhishingVerdict.Reported).Sum(phish => phish.Points);

    public PhishingVerdict Verdict(PhishingMail phish) => _phishing.GetValueOrDefault(phish.Id);

    /// <summary>Reports a phishing mail. Only the first decision counts.</summary>
    /// <returns><c>false</c> if the player had already decided.</returns>
    public bool Report(PhishingMail phish) => Decide(phish, PhishingVerdict.Reported);

    /// <summary>The player clicked the link or opened the attachment – in the simulation, of course.</summary>
    public bool FallFor(PhishingMail phish) => Decide(phish, PhishingVerdict.Fooled);

    private bool Decide(PhishingMail phish, PhishingVerdict verdict) => _phishing.TryAdd(phish.Id, verdict);

    public int CompletedCount => _progress.Values.Count(progress => progress.Completed);

    /// <summary>The mission after the active one, if any.</summary>
    public MissionDefinition? NextMission
    {
        get
        {
            var index = Catalog.IndexOf(ActiveMission);
            return index + 1 < Catalog.Missions.Count ? Catalog.Missions[index + 1] : null;
        }
    }

    public MissionProgress Progress(MissionDefinition mission)
    {
        if (!_progress.TryGetValue(mission.Id, out var progress))
        {
            progress = new MissionProgress();
            _progress[mission.Id] = progress;
        }

        return progress;
    }

    /// <summary>Missions unlock in order: the first is always open, the rest once the previous one is solved.</summary>
    public bool IsUnlocked(MissionDefinition mission)
    {
        var index = Catalog.IndexOf(mission);
        return index <= 0 || Progress(mission).Completed || Progress(Catalog.Missions[index - 1]).Completed;
    }

    /// <summary>
    /// The player went past this mission without solving it: it was added after they had already solved a later
    /// one (like the tutorial for players who started before it existed). It stays playable, but it's optional.
    /// </summary>
    public bool IsSkipped(MissionDefinition mission) =>
        !Progress(mission).Completed
        && Catalog.Missions.Skip(Catalog.IndexOf(mission) + 1).Any(later => Progress(later).Completed);

    public void Activate(MissionDefinition mission)
    {
        if (!IsUnlocked(mission))
        {
            throw new InvalidOperationException($"Mission '{mission.Id}' is still locked.");
        }

        ActiveMission = mission;
        Run = new MissionRun();
    }

    /// <summary>Plays the active mission again, for more stars. Points, stars and unlocked missions are never lost.</summary>
    public void Replay()
    {
        if (!ActiveProgress.Completed)
        {
            throw new InvalidOperationException($"Mission '{ActiveMission.Id}' has not been solved yet.");
        }

        Run = new MissionRun { IsReplay = true };
    }

    /// <summary>The terminal ran a command line.</summary>
    /// <returns><c>true</c> if it counted towards the third star.</returns>
    public bool RecordCommand(CommandRun command) => IsPlaying && Run.Record(command);

    /// <summary>Text was shown to the player: did it have the flag in it?</summary>
    public void RecordShown(string text)
    {
        if (!Run.FlagSeen && text.Contains(ActiveMission.Flag, StringComparison.OrdinalIgnoreCase))
        {
            Run.FlagSeen = true;
        }
    }

    /// <summary>A fresh file system for the active mission.</summary>
    public VirtualFileSystem CreateFileSystem() => Catalog.CreateFileSystem(ActiveMission);

    /// <summary>What the next hint costs, or <c>null</c> if there are no more hints.</summary>
    public int? NextHintCost()
    {
        if (HintsShown >= ActiveMission.Hints.Count)
        {
            return null;
        }

        // Hints cost no points once the mission is solved – then they are just for learning (or cost a star in a replay).
        return ActiveProgress.Completed ? 0 : HintCost(ActiveMission, HintsShown);
    }

    /// <summary>Unlocks the next hint for the active mission. Returns <c>false</c> if all hints are already shown.</summary>
    public bool UnlockNextHint()
    {
        if (HintsShown >= ActiveMission.Hints.Count)
        {
            return false;
        }

        if (Run.IsReplay)
        {
            Run.HintsUnlocked++;
        }
        else
        {
            ActiveProgress.HintsUnlocked++;
        }

        return true;
    }

    /// <summary>The points the active mission is worth right now, after hint costs.</summary>
    public int AvailablePoints(MissionDefinition mission)
    {
        var progress = Progress(mission);

        if (progress.Completed)
        {
            return progress.PointsEarned;
        }

        var cost = Enumerable.Range(0, progress.HintsUnlocked).Sum(level => HintCost(mission, level));
        return Math.Max(0, mission.Points - cost);
    }

    public FlagCheckResult SubmitFlag(string? answer)
    {
        var progress = ActiveProgress;
        var attempt = answer?.Trim() ?? "";

        if (!IsPlaying)
        {
            return FlagCheckResult.AlreadySolved;
        }

        if (attempt.Length == 0)
        {
            return FlagCheckResult.Empty;
        }

        // Friendly on purpose: case and surrounding whitespace don't matter.
        if (string.Equals(attempt, ActiveMission.Flag, StringComparison.OrdinalIgnoreCase))
        {
            if (Run.IsReplay && !Run.FlagSeen)
            {
                return FlagCheckResult.NotFoundAgain;
            }

            // A solved mission keeps its points; only the stars can grow.
            progress.PointsEarned = AvailablePoints(ActiveMission);
            Run.StarsEarned = StarsForRun();
            progress.Stars = Math.Max(progress.Stars, Run.StarsEarned.Value);
            progress.Completed = true;
            return FlagCheckResult.Correct;
        }

        Run.FailedAttempts++;

        if (!Run.IsReplay)
        {
            progress.FailedAttempts++;
        }

        return attempt.StartsWith("FLAG{", StringComparison.OrdinalIgnoreCase) && attempt.EndsWith('}')
            ? FlagCheckResult.Incorrect
            : FlagCheckResult.WrongFormat;
    }

    public GameProgressSnapshot ToSnapshot() => new()
    {
        ActiveMissionId = ActiveMission.Id,
        Missions = _progress
            .Where(entry => entry.Value is { Completed: true } or { HintsUnlocked: > 0 } or { FailedAttempts: > 0 })
            .ToDictionary(entry => entry.Key, entry => new MissionProgressSnapshot
            {
                Completed = entry.Value.Completed,
                HintsUnlocked = entry.Value.HintsUnlocked,
                PointsEarned = entry.Value.PointsEarned,
                FailedAttempts = entry.Value.FailedAttempts,
                Stars = entry.Value.Stars,
            }),
        Achievements = [.. Achievements.Unlocked.Order(StringComparer.Ordinal)],
        Stats = new Dictionary<string, int>(Achievements.Stats),
        ReadMail = [.. _readMail.Order(StringComparer.Ordinal)],
        Phishing = _phishing.ToDictionary(entry => entry.Key, entry => entry.Value.ToString()),
    };

    public static string SerializeSnapshot(GameProgressSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, CoreJsonContext.Default.GameProgressSnapshot);

    /// <summary>Returns <c>null</c> for missing or unreadable data, so a corrupt save never breaks the game.</summary>
    public static GameProgressSnapshot? DeserializeSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            var snapshot = JsonSerializer.Deserialize(json, CoreJsonContext.Default.GameProgressSnapshot);
            return snapshot?.Version == GameProgressSnapshot.CurrentVersion ? snapshot : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Commands only say something if the flag was found on this machine, not before it was started again.</summary>
    private int StarsForRun() =>
        ActiveMission.CommandLimit is not null && !Run.FlagSeen ? Math.Min(StarsWithinReach, MaxStars - 1) : StarsWithinReach;

    /// <summary>Saves from before the stars have none: then the points tell whether hints were used.</summary>
    private static int RestoreStars(MissionDefinition mission, MissionProgress progress, int saved)
    {
        if (!progress.Completed)
        {
            return 0;
        }

        return Math.Clamp(saved, progress.PointsEarned == mission.Points ? 2 : 1, MaxStars);
    }

    private static int HintCost(MissionDefinition mission, int level) =>
        mission.Points * HintCostPercent[Math.Min(level, HintCostPercent.Count - 1)] / 100;
}

/// <summary>Saved progress (e.g. in the browser's local storage).</summary>
public sealed class GameProgressSnapshot
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public string? ActiveMissionId { get; set; }

    public Dictionary<string, MissionProgressSnapshot> Missions { get; set; } = [];

    public List<string> Achievements { get; set; } = [];

    public Dictionary<string, int> Stats { get; set; } = [];

    /// <summary>Ids of read mails. <c>null</c> in saves from before the Mail app.</summary>
    public List<string>? ReadMail { get; set; }

    /// <summary>What the player did with each phishing mail: <c>Reported</c> or <c>Fooled</c>.</summary>
    public Dictionary<string, string> Phishing { get; set; } = [];
}

public sealed class MissionProgressSnapshot
{
    public bool Completed { get; set; }

    public int HintsUnlocked { get; set; }

    public int PointsEarned { get; set; }

    public int FailedAttempts { get; set; }

    /// <summary>0 in saves from before the stars.</summary>
    public int Stars { get; set; }
}
