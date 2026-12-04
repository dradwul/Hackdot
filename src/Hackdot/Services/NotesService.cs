using Hackdot.Core.Services.Notes;
using Microsoft.JSInterop;

namespace Hackdot.Services;

/// <summary>
/// The player's notebook in dotNote, saved in the browser – like a real hacker's notes. A scratch note is always
/// there; what the terminal and Mail save goes into a note for the current mission.
/// </summary>
public sealed class NotesService
{
    private const string StorageKey = "hackdot.notebook.v1";

    // The single note from before there were several; it becomes the scratch note.
    private const string LegacyKey = "hackdot.notes.v1";

    private readonly IJSInProcessRuntime? _js;
    private readonly GameService _game;

    public NotesService(IJSRuntime js, GameService game)
    {
        _js = js as IJSInProcessRuntime;
        _game = game;
        Notebook = Notebook.Load(Read(StorageKey), Read(LegacyKey));
        CurrentId = Notebook.Scratch.Id;
    }

    public Notebook Notebook { get; }

    /// <summary>The note showing in dotNote.</summary>
    public string CurrentId { get; private set; }

    public NotebookNote Current => Notebook.Find(CurrentId) ?? Notebook.Scratch;

    /// <summary>Another app added to the notes, or the notes were rearranged.</summary>
    public event Action? Changed;

    public void Select(string id)
    {
        if (Notebook.Find(id) is not null && id != CurrentId)
        {
            CurrentId = id;
            Changed?.Invoke();
        }
    }

    /// <summary>The player typing in dotNote.</summary>
    public void Save(string id, string text)
    {
        if (Notebook.Find(id) is { } note)
        {
            note.Text = text;
            Write();
        }
    }

    /// <summary>
    /// Adds an entry (the terminal's last output, a mail's sender) to the current mission's note, which dotNote then
    /// shows. Returns that note's name.
    /// </summary>
    public string Append(string entry)
    {
        var mission = _game.ActiveMission;
        var note = Notebook.ForMission(mission.Id, mission.Title.Get());
        Notebook.Append(note, entry);
        CurrentId = note.Id;
        Write();
        Changed?.Invoke();
        return note.Title ?? "";
    }

    public NotebookNote Create(Func<int, string> name)
    {
        var note = Notebook.Create(name);
        CurrentId = note.Id;
        Write();
        Changed?.Invoke();
        return note;
    }

    public bool Rename(string id, string title)
    {
        if (!Notebook.Rename(id, title))
        {
            return false;
        }

        Write();
        Changed?.Invoke();
        return true;
    }

    public void Delete(string id)
    {
        var index = Notebook.Notes.ToList().FindIndex(note => note.Id == id);
        if (!Notebook.Delete(id))
        {
            return;
        }

        // Show the note before it – there is always at least the scratch note.
        if (CurrentId == id)
        {
            CurrentId = Notebook.Notes[Math.Max(0, index - 1)].Id;
        }

        Write();
        Changed?.Invoke();
    }

    private string? Read(string key)
    {
        try
        {
            return _js?.Invoke<string?>("localStorage.getItem", key);
        }
        catch (JSException)
        {
            return null;
        }
    }

    private void Write()
    {
        try
        {
            _js?.InvokeVoid("localStorage.setItem", StorageKey, Notebook.Serialize());
        }
        catch (JSException)
        {
            // Storage blocked: the notes still work for this session.
        }
    }
}
