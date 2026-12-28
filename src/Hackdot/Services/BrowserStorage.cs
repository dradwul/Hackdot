using Hackdot.Core.Services.Saving;
using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>Saves in the browser's local storage, on this device only.</summary>
public sealed class BrowserStorage(IJSRuntime js) : IPlayerStorage
{
    // Blazor WebAssembly can call JavaScript synchronously, which keeps loading and saving simple.
    private readonly IJSInProcessRuntime? _js = js as IJSInProcessRuntime;

    public string? Read(string key)
    {
        try
        {
            return _js?.Invoke<string?>("localStorage.getItem", key);
        }
        catch (JSException)
        {
            // Storage can be blocked (private mode, strict settings).
            return null;
        }
    }

    public bool Write(string key, string value)
    {
        try
        {
            _js?.InvokeVoid("localStorage.setItem", key, value);
            return _js is not null;
        }
        catch (JSException)
        {
            return false;
        }
    }

    public void Remove(string key)
    {
        try
        {
            _js?.InvokeVoid("localStorage.removeItem", key);
        }
        catch (JSException)
        {
        }
    }
}
