using System.Globalization;
using System.Text.Json;
using Hackdot.Core.Services.Desktop;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Notes;
using Hackdot.Core.Services.Settings;

namespace Hackdot.Core.Services.Saving;

public enum BackupProblem
{
    None,

    /// <summary>Some other file.</summary>
    NotABackup,

    /// <summary>Made by a newer Hackdot than this one.</summary>
    TooNew,

    /// <summary>A Hackdot file, but something in it can't be read.</summary>
    Damaged,
}

/// <summary>What the player has, in short – to compare a file with this device before replacing anything.</summary>
public sealed record SaveSummary(string? PlayerName, int Missions, int Points, int Notes);

/// <summary>
/// Everything the player has saved, as one file to keep or move to another device. A file is checked completely before
/// anything is replaced, so a broken one can never harm what is already there.
/// </summary>
public sealed class Backup
{
    public const int CurrentVersion = 1;

    /// <summary>Far more than a player can fill; keeps a wrong file from being read into memory.</summary>
    public const int MaxFileSize = 5 * 1024 * 1024;

    private const string AppName = "hackdot";

    private readonly Dictionary<string, string> _data;

    private Backup(DateTimeOffset created, Dictionary<string, string> data)
    {
        Created = created;
        _data = data;
    }

    public DateTimeOffset Created { get; }

    public static string FileName(DateTimeOffset now) => $"hackdot-{now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.json";

    public static Backup From(IPlayerStorage storage, DateTimeOffset now) => new(
        now,
        SaveKeys.All.Select(key => (Key: key, Value: storage.Read(key))).Where(saved => saved.Value is not null).ToDictionary(saved => saved.Key, saved => saved.Value!));

    public string Serialize() => JsonSerializer.Serialize(
        new BackupSnapshot { App = AppName, Version = CurrentVersion, Created = Created, Data = _data.ToDictionary(saved => saved.Key, string? (saved) => saved.Value) },
        CoreJsonContext.Default.BackupSnapshot);

    /// <summary>Reads and checks a file. Returns <c>null</c> and says why if it can't be used.</summary>
    public static Backup? Parse(string json, MissionCatalog catalog, out BackupProblem problem)
    {
        problem = BackupProblem.NotABackup;
        BackupHeader? header;

        try
        {
            // The header first: a newer file may have parts this version doesn't know.
            header = JsonSerializer.Deserialize(json, CoreJsonContext.Default.BackupHeader);
        }
        catch (JsonException)
        {
            // A download that was cut off still starts like ours.
            if (json.StartsWith($"{{\"app\":\"{AppName}\"", StringComparison.Ordinal))
            {
                problem = BackupProblem.Damaged;
            }

            return null;
        }

        if (header?.App != AppName)
        {
            return null;
        }

        if (header.Version > CurrentVersion)
        {
            problem = BackupProblem.TooNew;
            return null;
        }

        problem = BackupProblem.Damaged;

        try
        {
            if (JsonSerializer.Deserialize(json, CoreJsonContext.Default.BackupSnapshot) is not { Data: { } saved } snapshot)
            {
                return null;
            }

            var data = saved.Where(entry => SaveKeys.All.Contains(entry.Key) && entry.Value is not null).ToDictionary(entry => entry.Key, entry => entry.Value!);

            if (data.Count == 0 || !data.All(entry => IsUsable(entry.Key, entry.Value, catalog)))
            {
                return null;
            }

            problem = BackupProblem.None;
            return new Backup(snapshot.Created, data);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public SaveSummary Summarize(MissionCatalog catalog)
    {
        var state = new GameState(catalog, GameState.DeserializeSnapshot(_data.GetValueOrDefault(SaveKeys.Progress)));
        var notebook = Notebook.Load(_data.GetValueOrDefault(SaveKeys.Notebook), _data.GetValueOrDefault(SaveKeys.LegacyNotes));

        return new SaveSummary(
            PlayerName.Clean(_data.GetValueOrDefault(SaveKeys.PlayerName)),
            state.CompletedCount,
            state.TotalScore,
            notebook.Notes.Count(note => !string.IsNullOrWhiteSpace(note.Text)));
    }

    /// <summary>
    /// Replaces everything saved with what is in the file. If it doesn't all fit, everything is put back as it was and
    /// the answer is <c>false</c>.
    /// </summary>
    public bool Restore(IPlayerStorage storage)
    {
        var before = SaveKeys.All.ToDictionary(key => key, storage.Read);

        if (Replace(storage, SaveKeys.All.ToDictionary(key => key, key => _data.GetValueOrDefault(key))))
        {
            return true;
        }

        Replace(storage, before);
        return false;
    }

    private static bool Replace(IPlayerStorage storage, Dictionary<string, string?> data)
    {
        // Make room first, so old and new never have to fit at the same time.
        foreach (var key in data.Keys)
        {
            storage.Remove(key);
        }

        return data.Where(entry => entry.Value is not null).All(entry => storage.Write(entry.Key, entry.Value!));
    }

    /// <summary>The game must be able to start with it. Loaded for real, since a strange value can be fine JSON.</summary>
    private static bool IsUsable(string key, string value, MissionCatalog catalog)
    {
        try
        {
            switch (key)
            {
                case SaveKeys.Progress:
                    if (GameState.DeserializeSnapshot(value) is not { Missions: not null } progress)
                    {
                        return false;
                    }

                    var state = new GameState(catalog, progress);
                    state.Achievements.CheckMissions(state, DateTime.UnixEpoch);
                    return state.Inbox.Count >= 0 && state.TotalScore >= 0;

                case SaveKeys.PlayerName:
                    return PlayerName.Clean(value) is not null;

                case SaveKeys.Settings:
                    return PlayerSettings.Load(value) is not null;

                case SaveKeys.Notebook:
                    return JsonSerializer.Deserialize(value, CoreJsonContext.Default.NotebookSnapshot) is { Notes: not null } && Notebook.Load(value).Notes.Count > 0;

                case SaveKeys.Icons:
                    return JsonSerializer.Deserialize(value, CoreJsonContext.Default.DesktopIconsSnapshot) is not null;

                case SaveKeys.Snake:
                    return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out _);

                default:
                    return true;
            }
        }
        catch (Exception ex) when (ex is JsonException or NullReferenceException or ArgumentException or InvalidOperationException)
        {
            // A null or a double where there should be none.
            return false;
        }
    }
}

/// <summary>Just enough of the file to know what it is. Everything else is allowed.</summary>
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Skip)]
public sealed class BackupHeader
{
    public string? App { get; set; }

    public int Version { get; set; }
}

/// <summary>The file: <c>{ "app": "hackdot", "version": 1, "created": "…", "data": { "hackdot.progress.v1": "…" } }</c>.</summary>
public sealed class BackupSnapshot
{
    public string? App { get; set; }

    public int Version { get; set; }

    public DateTimeOffset Created { get; set; }

    public Dictionary<string, string?>? Data { get; set; }
}
