namespace Hackdot.Core.Services.Saving;

/// <summary>
/// The one place everything about the player is saved: a text (mostly JSON) per kind of data. Today that is the
/// browser's local storage; a synced copy in a database can be added behind the same interface later.
/// </summary>
public interface IPlayerStorage
{
    /// <summary>What was saved, or <c>null</c> – also when storage is blocked. The game then works, but won't remember.</summary>
    string? Read(string key);

    /// <summary>Returns <c>false</c> when it couldn't be saved (storage is blocked or full).</summary>
    bool Write(string key, string value);

    void Remove(string key);
}

/// <summary>
/// The kinds of data that belong to the player and follow them to another device. Released names never change. Window
/// sizes and the wallpaper aren't here: they belong to the device.
/// </summary>
public static class SaveKeys
{
    public const string Progress = "hackdot.progress.v1";
    public const string PlayerName = "hackdot.player.v1";
    public const string Settings = "hackdot.settings.v1";
    public const string Notebook = "hackdot.notebook.v1";

    /// <summary>The single note from before there were several.</summary>
    public const string LegacyNotes = "hackdot.notes.v1";
    public const string Icons = "hackdot.icons.v1";
    public const string Snake = "hackdot.snake.v1";

    public static IReadOnlyList<string> All { get; } = [Progress, PlayerName, Settings, Notebook, LegacyNotes, Icons, Snake];
}
