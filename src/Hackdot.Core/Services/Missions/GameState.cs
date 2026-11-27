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

    AlreadySolved,
}

public sealed class MissionProgress
{
    public int HintsUnlocked { get; set; }

    public bool Completed { get; set; }

    public int PointsEarned { get; set; }

    public int FailedAttempts { get; set; }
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
    }

    /// <summary>A fresh file system for the active mission.</summary>
    public VirtualFileSystem CreateFileSystem() => Catalog.CreateFileSystem(ActiveMission);

    /// <summary>What the next hint costs, or <c>null</c> if there are no more hints.</summary>
    public int? NextHintCost()
    {
        var progress = ActiveProgress;

        if (progress.HintsUnlocked >= ActiveMission.Hints.Count)
        {
            return null;
        }

        // Hints are free once the mission is solved – then they are just for learning.
        return progress.Completed ? 0 : HintCost(ActiveMission, progress.HintsUnlocked);
    }

    /// <summary>Unlocks the next hint for the active mission. Returns <c>false</c> if all hints are already shown.</summary>
    public bool UnlockNextHint()
    {
        var progress = ActiveProgress;

        if (progress.HintsUnlocked >= ActiveMission.Hints.Count)
        {
            return false;
        }

        progress.HintsUnlocked++;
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

        if (progress.Completed)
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
            progress.PointsEarned = AvailablePoints(ActiveMission);
            progress.Completed = true;
            return FlagCheckResult.Correct;
        }

        progress.FailedAttempts++;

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
}
