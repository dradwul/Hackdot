namespace Hackdot.Core.Services.Missions;

/// <summary>
/// One go at the active mission, from a freshly started machine. It lives as long as the machine does: starting the
/// mission again, or reloading the page, begins a new run.
/// </summary>
public sealed class MissionRun
{
    /// <summary>Commands that only help or tidy up. Asking for help never costs a star.</summary>
    private static readonly HashSet<string> FreeCommands = new(StringComparer.Ordinal) { "help", "clear", "history" };

    /// <summary>The mission was already solved, and the player is going for more stars.</summary>
    public bool IsReplay { get; init; }

    /// <summary>Command lines run in the terminal. A whole pipeline is one; answers to prompts don't count.</summary>
    public int Commands { get; private set; }

    /// <summary>Hints opened in a replay. The first time through they are saved in <see cref="MissionProgress"/>.</summary>
    public int HintsUnlocked { get; internal set; }

    public int FailedAttempts { get; internal set; }

    /// <summary>The flag has been on the screen – in the terminal, a file or a web page.</summary>
    public bool FlagSeen { get; internal set; }

    /// <summary>The stars this run gave, or <c>null</c> while it is still going.</summary>
    public int? StarsEarned { get; internal set; }

    /// <returns><c>true</c> if the command counted.</returns>
    internal bool Record(CommandRun command)
    {
        if (StarsEarned is not null || !command.Stages.Any(words => words.Count > 0 && !FreeCommands.Contains(words[0])))
        {
            return false;
        }

        Commands++;
        return true;
    }
}
