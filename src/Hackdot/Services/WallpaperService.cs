using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>
/// The player's own wallpaper (wwwroot/js/wallpaper.js does the work: file picker, scaling, IndexedDB). This only
/// knows whether one is set, and whether the last picked image could not be used.
/// </summary>
public sealed class WallpaperService(IJSRuntime js)
{
    private DotNetObjectReference<WallpaperService>? _self;

    public bool HasWallpaper { get; private set; }

    /// <summary>The last picked file could not be turned into a wallpaper (not an image the browser can read).</summary>
    public bool Failed { get; private set; }

    public event Action? Changed;

    public async Task InitializeAsync()
    {
        if (_self is not null)
        {
            return;
        }

        _self = DotNetObjectReference.Create(this);
        try
        {
            await js.InvokeVoidAsync("hackdotWallpaper.subscribe", _self);
            // The saved wallpaper may have been put back before we were listening.
            OnChanged(await js.InvokeAsync<bool>("hackdotWallpaper.has"), failed: false);
        }
        catch (JSException)
        {
            // wallpaper.js isn't loaded: the default wallpaper stays.
        }
    }

    /// <summary>Opens the device's file picker. Called straight from a click, as browsers require.</summary>
    public void Pick()
    {
        Failed = false;
        _ = InvokeAsync("hackdotWallpaper.pick");
    }

    public void Reset() => _ = InvokeAsync("hackdotWallpaper.reset");

    [JSInvokable]
    public void OnChanged(bool hasWallpaper, bool failed)
    {
        HasWallpaper = hasWallpaper;
        Failed = failed;
        Changed?.Invoke();
    }

    private async Task InvokeAsync(string identifier)
    {
        try
        {
            await js.InvokeVoidAsync(identifier);
        }
        catch (JSException)
        {
        }
    }
}
