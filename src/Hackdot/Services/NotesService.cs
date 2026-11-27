using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>
/// The player's notebook in dotNote, saved in the browser – like a real hacker's notes. Other apps can add to it
/// (the terminal's last output, a mail's sender).
/// </summary>
public sealed class NotesService
{
    // The same key the Guide's old Notes tab used, so existing notes move over.
    private const string StorageKey = "hackdot.notes.v1";

    private readonly IJSInProcessRuntime? _js;

    public NotesService(IJSRuntime js)
    {
        _js = js as IJSInProcessRuntime;
        Text = Read();
    }

    public string Text { get; private set; }

    public event Action? Changed;

    /// <summary>Replaces the notes (the player typing in dotNote).</summary>
    public void Save(string text)
    {
        Text = text;
        Write();
    }

    /// <summary>Adds an entry at the end, after a blank line.</summary>
    public void Append(string entry)
    {
        var current = Text.TrimEnd();
        Text = (current.Length == 0 ? "" : current + "\n\n") + entry.TrimEnd() + "\n";
        Write();
        Changed?.Invoke();
    }

    private string Read()
    {
        try
        {
            return _js?.Invoke<string?>("localStorage.getItem", StorageKey) ?? "";
        }
        catch (JSException)
        {
            return "";
        }
    }

    private void Write()
    {
        try
        {
            _js?.InvokeVoid("localStorage.setItem", StorageKey, Text);
        }
        catch (JSException)
        {
            // Storage blocked: the notes still work for this session.
        }
    }
}
