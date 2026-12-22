using Hackdot.Core.Services.Settings;
using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>
/// The player's settings (saved in the browser) and the help for new players: the desktop tour, a tip the first
/// time each app opens and dots on apps not yet tried.
/// </summary>
public sealed class SettingsService
{
    private const string StorageKey = "hackdot.settings.v1";

    private readonly IJSInProcessRuntime? _js;
    private readonly ShellService _shell;
    private readonly HashSet<AppId> _openTips = [];

    public SettingsService(IJSRuntime js, ShellService shell, GameService game)
    {
        _js = js as IJSInProcessRuntime;
        _shell = shell;
        Settings = PlayerSettings.Load(Read())
            ?? PlayerSettings.New(returningPlayer: !game.IsFirstLaunch, shell.Apps.Where(app => !app.Secret).Select(app => app.Id.ToString()));
        ApplyLook();

        shell.Changed += OnShellChanged;
    }

    public PlayerSettings Settings { get; }

    /// <summary>The tour's current step (1 = desktop, 2 = start menu), or 0 when no tour is showing.</summary>
    public int TourStep { get; private set; }

    public event Action? Changed;

    public bool HasOpened(AppId app) => Settings.HasOpened(app.ToString());

    /// <summary>A dot on the desktop icon: tips are on and the player has not tried the app yet.</summary>
    public bool ShowDot(AppId app) => Settings.ShowTips && Settings.TourDone && !HasOpened(app);

    /// <summary>The app's "how to use" card is showing (first time it opened, or the ⓘ button).</summary>
    public bool IsTipOpen(AppId app) => _openTips.Contains(app);

    public void ShowTip(AppId app)
    {
        if (_openTips.Add(app))
        {
            Changed?.Invoke();
        }
    }

    public void CloseTip(AppId app)
    {
        if (_openTips.Remove(app))
        {
            Changed?.Invoke();
        }
    }

    public void Update(Action<PlayerSettings> change)
    {
        change(Settings);
        if (!Settings.ShowTips)
        {
            _openTips.Clear();
        }

        ApplyLook();
        Save();
        Changed?.Invoke();
    }

    /// <summary>Starts the tour if the player hasn't seen it (call once they are logged in).</summary>
    public void StartTourIfNew()
    {
        if (!Settings.TourDone && TourStep == 0)
        {
            TourStep = 1;
            Changed?.Invoke();
        }
    }

    /// <summary>Settings → "Restart the tour".</summary>
    public void RestartTour()
    {
        _shell.ShowDesktop();
        TourStep = 1;
        Changed?.Invoke();
    }

    public void NextTourStep()
    {
        TourStep = TourStep >= 2 ? 0 : TourStep + 1;
        if (TourStep == 0)
        {
            FinishTour();
            return;
        }

        Changed?.Invoke();
    }

    /// <summary>Done or skipped: never shown again by itself.</summary>
    public void FinishTour()
    {
        TourStep = 0;
        Settings.TourDone = true;
        Save();
        Changed?.Invoke();
    }

    /// <summary>The first time an app opens, it is marked as tried and – with tips on – shows its card.</summary>
    private void OnShellChanged()
    {
        var changed = false;
        foreach (var app in _shell.OpenApps)
        {
            if (Settings.MarkOpened(app.ToString()))
            {
                changed = true;
                if (Settings.ShowTips && app != AppId.Settings)
                {
                    _openTips.Add(app);
                }
            }
        }

        if (changed)
        {
            Save();
            Changed?.Invoke();
        }
    }

    /// <summary>The theme and "Reduce animations" are set on the page itself.</summary>
    private void ApplyLook()
    {
        try
        {
            _js?.InvokeVoid("document.documentElement.classList.toggle", "reduce-motion", Settings.ReduceMotion);
            _js?.InvokeVoid("hackdotTheme.set", Settings.ThemeName);
        }
        catch (JSException)
        {
        }
    }

    private string? Read()
    {
        try
        {
            return _js?.Invoke<string?>("localStorage.getItem", StorageKey);
        }
        catch (JSException)
        {
            return null;
        }
    }

    private void Save()
    {
        try
        {
            _js?.InvokeVoid("localStorage.setItem", StorageKey, Settings.Serialize());
        }
        catch (JSException)
        {
            // Storage blocked: the settings still work until the page is closed.
        }
    }
}
