using System.Text;
using System.Text.Json;

namespace Hackdot.Core.Services.Notes;

/// <summary>One page in dotNote. <see cref="Title"/> is <c>null</c> for the scratch note (its name is translated).</summary>
public sealed class NotebookNote
{
    public required string Id { get; init; }

    public string? Title { get; set; }

    public string Text { get; set; } = "";

    /// <summary>Set for the note that collects what was saved during a mission.</summary>
    public string? MissionId { get; init; }

    public bool IsScratch => Id == Notebook.ScratchId;

    public int LineCount => Text.Length == 0 ? 0 : Text.TrimEnd().Split('\n').Length;
}

/// <summary>
/// The player's notes in dotNote: a scratch note that is always there, one note per mission (made the first time
/// something is saved during it) and notes of their own. Everything but the scratch note can be renamed and deleted.
/// </summary>
public sealed class Notebook
{
    public const string ScratchId = "scratch";

    public const int MaxTitleLength = 32;

    private readonly List<NotebookNote> _notes;

    private Notebook(List<NotebookNote> notes)
    {
        _notes = notes;
        if (_notes.FirstOrDefault(note => note.IsScratch) is not { } scratch)
        {
            scratch = new NotebookNote { Id = ScratchId };
        }
        else
        {
            _notes.Remove(scratch);
        }

        scratch.Title = null;
        _notes.Insert(0, scratch);
    }

    /// <summary>The scratch note first, then the others in the order they were made.</summary>
    public IReadOnlyList<NotebookNote> Notes => _notes;

    public NotebookNote Scratch => _notes[0];

    public NotebookNote? Find(string? id) => _notes.FirstOrDefault(note => note.Id == id);

    /// <summary>The note for a mission – made (named after it) the first time it is asked for.</summary>
    public NotebookNote ForMission(string missionId, string title)
    {
        if (_notes.FirstOrDefault(note => note.MissionId == missionId) is { } existing)
        {
            return existing;
        }

        var note = new NotebookNote { Id = UniqueId($"mission-{missionId}"), Title = CleanTitle(title) ?? missionId, MissionId = missionId };
        _notes.Add(note);
        return note;
    }

    /// <summary>A new, empty note of the player's own, named by <paramref name="name"/> from its number ("Note 2").</summary>
    public NotebookNote Create(Func<int, string> name)
    {
        var number = 1;
        while (_notes.Any(note => note.Id == $"note-{number}"))
        {
            number++;
        }

        var note = new NotebookNote { Id = $"note-{number}", Title = CleanTitle(name(number)) ?? $"{number}" };
        _notes.Add(note);
        return note;
    }

    /// <summary>Renames a note (not the scratch note). False when nothing usable was typed.</summary>
    public bool Rename(string id, string title)
    {
        if (Find(id) is not { IsScratch: false } note || CleanTitle(title) is not { } clean)
        {
            return false;
        }

        note.Title = clean;
        return true;
    }

    /// <summary>Deletes a note – never the scratch note.</summary>
    public bool Delete(string id) => Find(id) is { IsScratch: false } note && _notes.Remove(note);

    /// <summary>Adds an entry at the end of a note, after a blank line.</summary>
    public static void Append(NotebookNote note, string entry)
    {
        var current = note.Text.TrimEnd();
        note.Text = (current.Length == 0 ? "" : current + "\n\n") + entry.TrimEnd() + "\n";
    }

    /// <summary>Trimmed, spaces collapsed, no control characters, at most <see cref="MaxTitleLength"/> characters.</summary>
    public static string? CleanTitle(string? input)
    {
        if (input is null)
        {
            return null;
        }

        var builder = new StringBuilder(input.Length);
        foreach (var c in input)
        {
            if (char.IsWhiteSpace(c))
            {
                if (builder.Length > 0 && builder[^1] != ' ')
                {
                    builder.Append(' ');
                }
            }
            else if (!char.IsControl(c))
            {
                builder.Append(c);
            }
        }

        var title = builder.ToString().Trim();
        if (title.Length > MaxTitleLength)
        {
            title = title[..MaxTitleLength].TrimEnd();
        }

        return title.Length == 0 ? null : title;
    }

    /// <summary>
    /// Reads what <see cref="Serialize"/> wrote. Before there were several notes, dotNote kept one text
    /// (<paramref name="legacyText"/>): it becomes the scratch note.
    /// </summary>
    public static Notebook Load(string? json, string? legacyText = null)
    {
        if (!string.IsNullOrWhiteSpace(json))
        {
            try
            {
                if (JsonSerializer.Deserialize(json, CoreJsonContext.Default.NotebookSnapshot) is { Notes: { } saved })
                {
                    var notes = saved
                        .Where(note => !string.IsNullOrWhiteSpace(note.Id))
                        .DistinctBy(note => note.Id)
                        .Select(note => new NotebookNote
                        {
                            Id = note.Id!,
                            Title = CleanTitle(note.Title) ?? note.Id,
                            Text = note.Text ?? "",
                            MissionId = note.MissionId,
                        })
                        .ToList();
                    return new Notebook(notes);
                }
            }
            catch (JsonException)
            {
            }
        }

        var notebook = new Notebook([]);
        notebook.Scratch.Text = legacyText ?? "";
        return notebook;
    }

    public string Serialize() => JsonSerializer.Serialize(
        new NotebookSnapshot([.. _notes.Select(note => new NoteSnapshot(note.Id, note.Title, note.Text, note.MissionId))]),
        CoreJsonContext.Default.NotebookSnapshot);

    private string UniqueId(string id)
    {
        var unique = id;
        for (var n = 2; _notes.Any(note => note.Id == unique); n++)
        {
            unique = $"{id}-{n}";
        }

        return unique;
    }
}

/// <summary>Saved as <c>{ "notes": [ { "id": "scratch", "text": "…" }, … ] }</c>.</summary>
public sealed record NotebookSnapshot(List<NoteSnapshot>? Notes);

public sealed record NoteSnapshot(string? Id, string? Title, string? Text, string? MissionId);
