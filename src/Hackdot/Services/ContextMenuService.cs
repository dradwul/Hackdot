using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>One line in the right-click menu. Use <see cref="Separator"/> for a dividing line.</summary>
public sealed record MenuItem(string Label, Action? Action = null, bool Disabled = false, bool Danger = false)
{
    public static MenuItem Separator { get; } = new("—");

    public bool IsSeparator => ReferenceEquals(this, Separator);
}

/// <summary>
/// What was right-clicked: the element's <c>data-menu-id</c> and any text the player had selected. <see cref="IsWide"/>
/// is a screen big enough for windows side by side (on a phone those menu items are left out).
/// </summary>
public sealed record MenuRequest(string? Id, string Selection, bool IsWide);

/// <summary>An open menu, positioned where it was asked for (wwwroot/js/contextmenu.js decides when).</summary>
public sealed record OpenMenu(IReadOnlyList<MenuItem> Items, double X, double Y, double ViewportWidth, double ViewportHeight);

/// <summary>
/// DotOS's own right-click menu. Elements say what they are with <c>data-menu="kind"</c> (and <c>data-menu-id</c>);
/// the component that owns that kind registers a provider that builds the menu for it.
/// </summary>
public sealed class ContextMenuService(IJSRuntime js)
{
    private readonly Dictionary<string, Func<MenuRequest, IReadOnlyList<MenuItem>>> _providers = new(StringComparer.Ordinal);
    private DotNetObjectReference<ContextMenuService>? _self;

    /// <summary>The width (px) from which two windows can sit side by side – the same as the CSS breakpoint.</summary>
    public const double WideScreen = 768;

    public OpenMenu? Current { get; private set; }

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
            await js.InvokeVoidAsync("hackdotMenu.subscribe", _self);
        }
        catch (JSException)
        {
            // contextmenu.js isn't loaded: the browser's own menu stays.
        }
    }

    /// <summary>Builds the menu for every element with <c>data-menu="<paramref name="kind"/>"</c>.</summary>
    public void Register(string kind, Func<MenuRequest, IReadOnlyList<MenuItem>> provider) => _providers[kind] = provider;

    public void Unregister(string kind, Func<MenuRequest, IReadOnlyList<MenuItem>> provider)
    {
        if (_providers.TryGetValue(kind, out var current) && current == provider)
        {
            _providers.Remove(kind);
        }
    }

    [JSInvokable]
    public void Open(string kind, string? id, double x, double y, double viewportWidth, double viewportHeight, string selection)
    {
        if (!_providers.TryGetValue(kind, out var provider) || provider(new MenuRequest(id, selection, viewportWidth >= WideScreen)) is not { Count: > 0 } items)
        {
            return;
        }

        Current = new OpenMenu(items, x, y, viewportWidth, viewportHeight);
        Changed?.Invoke();
    }

    [JSInvokable]
    public void Close()
    {
        if (Current is null)
        {
            return;
        }

        Current = null;
        Changed?.Invoke();
    }

    public void Run(MenuItem item)
    {
        Close();

        if (!item.Disabled)
        {
            item.Action?.Invoke();
        }
    }

    public async Task CopyAsync(string text)
    {
        try
        {
            await js.InvokeAsync<bool>("hackdotMenu.copy", text);
        }
        catch (JSException)
        {
        }
    }

    public async Task OpenUrlAsync(string url)
    {
        try
        {
            await js.InvokeVoidAsync("hackdotMenu.openUrl", url);
        }
        catch (JSException)
        {
        }
    }
}
