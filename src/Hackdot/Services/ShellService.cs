namespace Hackdot.Services;

public enum AppId
{
    Mail,
    Mission,
    Terminal,
    Files,
    Guide,
    Notes,
    Settings,
    Snake,
    Browser,
}

/// <param name="Accent">CSS color (or variable) used for the app's icon.</param>
/// <param name="OnDesktop">Has an icon on the desktop.</param>
/// <param name="InMenu">Listed with the apps in the start menu (Settings has its own button there).</param>
/// <param name="Secret">A hidden app: in the start menu only once the player has found and opened it.</param>
public sealed record AppInfo(AppId Id, string Accent, bool OnDesktop = true, bool InMenu = true, bool Secret = false)
{
    /// <summary>Resource key for the app title, e.g. <c>App.Terminal.Title</c>.</summary>
    public string TitleKey => $"App.{Id}.Title";

    /// <summary>Resource key for the short app description.</summary>
    public string DescriptionKey => $"App.{Id}.Description";
}

/// <summary>
/// Window manager for the DotOS shell. Tracks which apps are open and which one is visible.
/// On a phone one window shows at a time; on larger screens two can sit side by side (<see cref="Split"/>).
/// Minimized apps stay in the dock and keep their state.
/// </summary>
public sealed class ShellService
{
    private readonly List<AppId> _openApps = [];

    public IReadOnlyList<AppInfo> Apps { get; } =
    [
        new(AppId.Files, "var(--app-files)"),
        new(AppId.Notes, "var(--app-notes)"),
        new(AppId.Mail, "var(--app-mail)"),
        new(AppId.Mission, "var(--app-mission)"),
        new(AppId.Terminal, "var(--app-terminal)"),
        new(AppId.Browser, "var(--app-browser)"),
        // Opened from the round help button in the corner instead of an icon.
        new(AppId.Guide, "var(--app-guide)", OnDesktop: false),
        new(AppId.Settings, "var(--app-settings)", OnDesktop: false, InMenu: false),
        // The secret game: started with 'dotsnake' in the terminal (the clue is in /usr/games).
        new(AppId.Snake, "var(--app-snake)", OnDesktop: false, Secret: true),
    ];

    public IReadOnlyList<AppId> OpenApps => _openApps;

    /// <summary>The focused window: the only visible one, or the focused half of a split.</summary>
    public AppId? ActiveApp { get; private set; }

    /// <summary>
    /// Two apps side by side (larger screens only – on a phone just the active one shows). <c>null</c> when not split.
    /// </summary>
    public (AppId Left, AppId Right)? Split { get; private set; }

    public event Action? Changed;

    /// <summary>A mail to show as soon as the Mail app is there (see <see cref="OpenMail"/>).</summary>
    private string? _requestedMail;

    public event Action? MailRequested;

    /// <summary>Opens the Mail app on one particular mail.</summary>
    public void OpenMail(string messageId)
    {
        _requestedMail = messageId;
        Open(AppId.Mail);
        MailRequested?.Invoke();
    }

    /// <summary>The mail asked for with <see cref="OpenMail"/>, once.</summary>
    public string? TakeRequestedMail()
    {
        var id = _requestedMail;
        _requestedMail = null;
        return id;
    }

    public AppInfo Get(AppId id) => Apps.First(app => app.Id == id);

    public WindowPane PaneOf(AppId id) => Split switch
    {
        { Left: var left } when left == id => WindowPane.Left,
        { Right: var right } when right == id => WindowPane.Right,
        _ => WindowPane.None,
    };

    /// <summary>
    /// Shows an app. In a split it goes into the half that isn't focused – so "Open Terminal" from the Mission app
    /// puts the terminal next to the mission instead of over it.
    /// </summary>
    public void Open(AppId id)
    {
        if (!_openApps.Contains(id))
        {
            _openApps.Add(id);
        }

        if (Split is { } split && PaneOf(id) == WindowPane.None)
        {
            Split = ActiveApp == split.Left ? (split.Left, id) : (id, split.Right);
        }

        Remember(id);
        ActiveApp = id;
        Changed?.Invoke();
    }

    /// <summary>
    /// Puts <paramref name="id"/> on the left and the app used before it (or a sensible partner) on the right.
    /// </summary>
    public void SplitWith(AppId id)
    {
        var partner = _recent.FirstOrDefault(other => other != id && _openApps.Contains(other), DefaultPartner(id));

        foreach (var app in new[] { id, partner }.Where(app => !_openApps.Contains(app)))
        {
            _openApps.Add(app);
        }

        Split = (id, partner);
        Remember(partner);
        Remember(id);
        ActiveApp = id;
        Changed?.Invoke();
    }

    /// <summary>Focuses a window that is already showing (the other half of a split).</summary>
    public void Focus(AppId id)
    {
        if (ActiveApp == id)
        {
            return;
        }

        Remember(id);
        ActiveApp = id;
        Changed?.Invoke();
    }

    /// <summary>Puts two given apps side by side, focusing the right one.</summary>
    public void SplitPair(AppId left, AppId right)
    {
        foreach (var app in new[] { left, right }.Where(app => !_openApps.Contains(app)))
        {
            _openApps.Add(app);
        }

        Split = (left, right);
        Remember(left);
        Remember(right);
        ActiveApp = right;
        Changed?.Invoke();
    }

    /// <summary>Back to one window: <paramref name="keep"/>.</summary>
    public void Unsplit(AppId keep)
    {
        Split = null;
        ActiveApp = keep;
        Changed?.Invoke();
    }

    public void Minimize(AppId id)
    {
        if (Split is { } split && PaneOf(id) != WindowPane.None)
        {
            // The other half takes over the whole screen.
            Unsplit(split.Left == id ? split.Right : split.Left);
            return;
        }

        if (ActiveApp != id)
        {
            return;
        }

        ActiveApp = null;
        Changed?.Invoke();
    }

    public void Close(AppId id)
    {
        if (!_openApps.Remove(id))
        {
            return;
        }

        _recent.Remove(id);

        if (Split is { } split && PaneOf(id) != WindowPane.None)
        {
            Split = null;
            ActiveApp = split.Left == id ? split.Right : split.Left;
        }
        else if (ActiveApp == id)
        {
            ActiveApp = null;
        }

        Changed?.Invoke();
    }

    /// <summary>Dock button: show the app, or minimize it if it is already visible.</summary>
    public void ToggleFromDock(AppId id)
    {
        if (ActiveApp == id)
        {
            Minimize(id);
        }
        else if (PaneOf(id) != WindowPane.None)
        {
            // Visible in the other half already: just focus it.
            Focus(id);
        }
        else
        {
            Open(id);
        }
    }

    public void ShowDesktop()
    {
        Split = null;
        ActiveApp = null;
        Changed?.Invoke();
    }

    /// <summary>Closes every window (e.g. when logging out).</summary>
    public void CloseAll()
    {
        _openApps.Clear();
        _recent.Clear();
        Split = null;
        ActiveApp = null;
        Changed?.Invoke();
    }

    // Most recently focused first – the partner for a new split.
    private readonly List<AppId> _recent = [];

    private void Remember(AppId id)
    {
        _recent.Remove(id);
        _recent.Insert(0, id);
    }

    /// <summary>The terminal goes well with everything; the terminal itself goes best with the mission.</summary>
    private static AppId DefaultPartner(AppId id) => id == AppId.Terminal ? AppId.Mission : AppId.Terminal;
}

public enum WindowPane
{
    None,
    Left,
    Right,
}
