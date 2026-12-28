using Hackdot.Core.Services.Desktop;
using Hackdot.Core.Services.Saving;
using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>
/// Where the desktop icons sit. The player drags them around (wwwroot/js/icons.js); phones and larger screens
/// keep separate layouts, saved in the browser.
/// </summary>
public sealed class DesktopIconService
{
    private readonly IJSRuntime _js;
    private readonly IPlayerStorage _storage;
    private readonly IReadOnlyList<string> _ids;
    private DotNetObjectReference<DesktopIconService>? _self;

    public DesktopIconService(IJSRuntime js, IPlayerStorage storage, ShellService shell)
    {
        _js = js;
        _storage = storage;
        Apps = [.. shell.Apps.Where(app => app.OnDesktop)];
        _ids = [.. Apps.Select(app => app.Id.ToString())];
        Icons = DesktopIcons.Load(_ids, storage.Read(SaveKeys.Icons));
    }

    /// <summary>The apps with an icon on the desktop, in default order.</summary>
    public IReadOnlyList<AppInfo> Apps { get; }

    public DesktopIcons Icons { get; private set; }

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
            await _js.InvokeVoidAsync("hackdotIcons.subscribe", _self);
        }
        catch (JSException)
        {
            // icons.js isn't loaded: the icons just stay where they are.
        }
    }

    /// <summary>A screen big enough for windows side by side (the same breakpoint as the CSS).</summary>
    public bool IsWide()
    {
        try
        {
            return (_js as IJSInProcessRuntime)?.Invoke<bool>("hackdotIcons.isWide") ?? false;
        }
        catch (JSException)
        {
            return false;
        }
    }

    /// <summary>An icon dropped on a cell of the grid (icons.js keeps the cell on screen).</summary>
    [JSInvokable]
    public void Move(string id, int column, int row, bool wide)
    {
        if (Icons.For(wide).Move(id, new GridCell(column, row)))
        {
            Write();
        }

        // Always re-render: the dragged icon has to go back to its (possibly unchanged) cell.
        Changed?.Invoke();
    }

    /// <summary>Back to the default order – on this kind of screen only.</summary>
    public void Reset(bool wide)
    {
        var defaults = DesktopIcons.Default(_ids);
        foreach (var id in _ids)
        {
            Icons.For(wide).Move(id, defaults.For(wide)[id]);
        }

        Write();
        Changed?.Invoke();
    }

    private void Write() => _storage.Write(SaveKeys.Icons, Icons.Serialize());
}
