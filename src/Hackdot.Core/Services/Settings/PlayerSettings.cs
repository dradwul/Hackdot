using System.Text.Json;

namespace Hackdot.Core.Services.Settings;

/// <summary>
/// The player's choices in the Settings app, and what the game remembers about helping them get started:
/// whether the desktop tour is done and which apps they have opened (apps not yet tried get a dot and a tip).
/// </summary>
public sealed class PlayerSettings
{
    private readonly HashSet<string> _openedApps;

    private PlayerSettings(PlayerSettingsSnapshot snapshot)
    {
        ShowTips = snapshot.ShowTips ?? true;
        TourDone = snapshot.TourDone ?? false;
        ShowTerminalShortcuts = snapshot.ShowTerminalShortcuts ?? true;
        ShowMissionStrip = snapshot.ShowMissionStrip ?? true;
        ReduceMotion = snapshot.ReduceMotion ?? false;
        _openedApps = new HashSet<string>(snapshot.OpenedApps ?? [], StringComparer.Ordinal);
    }

    /// <summary>Tips the first time an app opens, and dots on apps not yet tried. On by default.</summary>
    public bool ShowTips { get; set; }

    /// <summary>The desktop tour after the first login has been finished or skipped.</summary>
    public bool TourDone { get; set; }

    /// <summary>The row of shortcut buttons above the terminal's input.</summary>
    public bool ShowTerminalShortcuts { get; set; }

    /// <summary>The current mission at the top of the terminal.</summary>
    public bool ShowMissionStrip { get; set; }

    /// <summary>No animations, whatever the device says.</summary>
    public bool ReduceMotion { get; set; }

    public IReadOnlyCollection<string> OpenedApps => _openedApps;

    public bool HasOpened(string app) => _openedApps.Contains(app);

    /// <summary>Remembers that an app was opened. Returns true the first time.</summary>
    public bool MarkOpened(string app) => _openedApps.Add(app);

    /// <summary>
    /// Fresh settings. A player who already has progress (from before these settings existed) has found their way
    /// around: no tour and no dots for them.
    /// </summary>
    public static PlayerSettings New(bool returningPlayer, IEnumerable<string> apps) =>
        returningPlayer
            ? new PlayerSettings(new PlayerSettingsSnapshot { TourDone = true, OpenedApps = [.. apps] })
            : new PlayerSettings(new PlayerSettingsSnapshot());

    /// <summary>Reads what <see cref="Serialize"/> wrote; <c>null</c> when nothing usable was saved.</summary>
    public static PlayerSettings? Load(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(json, CoreJsonContext.Default.PlayerSettingsSnapshot) is { } snapshot
                ? new PlayerSettings(snapshot)
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string Serialize() => JsonSerializer.Serialize(
        new PlayerSettingsSnapshot
        {
            ShowTips = ShowTips,
            TourDone = TourDone,
            ShowTerminalShortcuts = ShowTerminalShortcuts,
            ShowMissionStrip = ShowMissionStrip,
            ReduceMotion = ReduceMotion,
            OpenedApps = [.. _openedApps.Order(StringComparer.Ordinal)],
        },
        CoreJsonContext.Default.PlayerSettingsSnapshot);
}

/// <summary>Saved settings. Missing values (from older versions) get their defaults.</summary>
public sealed class PlayerSettingsSnapshot
{
    public bool? ShowTips { get; set; }

    public bool? TourDone { get; set; }

    public bool? ShowTerminalShortcuts { get; set; }

    public bool? ShowMissionStrip { get; set; }

    public bool? ReduceMotion { get; set; }

    public List<string>? OpenedApps { get; set; }
}
