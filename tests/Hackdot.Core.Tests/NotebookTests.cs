using Hackdot.Core.Services.Notes;

namespace Hackdot.Core.Tests;

public class NotebookTests
{
    private static string Name(int number) => $"Note {number}";

    [Fact]
    public void ANewNotebook_HasOnlyTheScratchNote()
    {
        var notebook = Notebook.Load(null);

        var note = Assert.Single(notebook.Notes);
        Assert.True(note.IsScratch);
        Assert.Null(note.Title);
        Assert.Equal("", note.Text);
    }

    [Fact]
    public void TheOldSingleNote_BecomesTheScratchNote()
    {
        var notebook = Notebook.Load(null, legacyText: "root password: hunter2\n");

        Assert.Equal("root password: hunter2\n", notebook.Scratch.Text);
    }

    [Fact]
    public void ForMission_MakesOneNotePerMission()
    {
        var notebook = Notebook.Load(null);

        var first = notebook.ForMission("first-steps", "First Steps");
        var again = notebook.ForMission("first-steps", "First Steps");

        Assert.Same(first, again);
        Assert.Equal("First Steps", first.Title);
        Assert.Equal("first-steps", first.MissionId);
        Assert.Equal(2, notebook.Notes.Count);
    }

    [Fact]
    public void Create_NumbersNewNotes()
    {
        var notebook = Notebook.Load(null);

        var one = notebook.Create(Name);
        var two = notebook.Create(Name);

        Assert.Equal("Note 1", one.Title);
        Assert.Equal("Note 2", two.Title);
        Assert.NotEqual(one.Id, two.Id);
    }

    [Fact]
    public void Rename_CleansTheTitle_ButNeverTheScratchNote()
    {
        var notebook = Notebook.Load(null);
        var note = notebook.Create(Name);

        Assert.True(notebook.Rename(note.Id, "  Passwords   found  "));
        Assert.Equal("Passwords found", note.Title);
        Assert.False(notebook.Rename(note.Id, "   "));
        Assert.False(notebook.Rename(Notebook.ScratchId, "Mine"));
        Assert.Null(notebook.Scratch.Title);
    }

    [Fact]
    public void Rename_CutsLongTitles()
    {
        var notebook = Notebook.Load(null);
        var note = notebook.Create(Name);

        notebook.Rename(note.Id, new string('a', 50));

        Assert.Equal(Notebook.MaxTitleLength, note.Title!.Length);
    }

    [Fact]
    public void Delete_RemovesANote_ButNeverTheScratchNote()
    {
        var notebook = Notebook.Load(null);
        var note = notebook.Create(Name);

        Assert.True(notebook.Delete(note.Id));
        Assert.False(notebook.Delete(Notebook.ScratchId));
        Assert.Single(notebook.Notes);
    }

    [Fact]
    public void Append_AddsAfterABlankLine()
    {
        var notebook = Notebook.Load(null);

        Notebook.Append(notebook.Scratch, "first");
        Notebook.Append(notebook.Scratch, "second\n\n");

        Assert.Equal("first\n\nsecond\n", notebook.Scratch.Text);
        Assert.Equal(3, notebook.Scratch.LineCount);
    }

    [Fact]
    public void SerializeAndLoad_KeepsEveryNoteInOrder()
    {
        var notebook = Notebook.Load(null);
        notebook.Scratch.Text = "scratch";
        var mission = notebook.ForMission("sloppy-intern", "Sloppy Intern");
        mission.Text = "max's password";
        var own = notebook.Create(Name);
        notebook.Rename(own.Id, "Ideas");

        var loaded = Notebook.Load(notebook.Serialize(), legacyText: "ignored");

        Assert.Equal(["scratch", mission.Id, own.Id], loaded.Notes.Select(note => note.Id));
        Assert.Equal("scratch", loaded.Scratch.Text);
        Assert.Equal("max's password", loaded.Find(mission.Id)!.Text);
        Assert.Equal("sloppy-intern", loaded.Find(mission.Id)!.MissionId);
        Assert.Equal("Ideas", loaded.Find(own.Id)!.Title);
        Assert.Same(loaded.Find(mission.Id), loaded.ForMission("sloppy-intern", "Sloppy Intern"));
    }

    [Fact]
    public void Load_KeepsTheScratchNoteFirst_EvenIfSavedElsewhere()
    {
        const string json = """{"notes":[{"id":"note-1","title":"A","text":"a"},{"id":"scratch","text":"s"},{"id":"note-1","text":"double"}]}""";

        var loaded = Notebook.Load(json);

        Assert.Equal(["scratch", "note-1"], loaded.Notes.Select(note => note.Id));
        Assert.Equal("s", loaded.Scratch.Text);
        Assert.Equal("a", loaded.Find("note-1")!.Text);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{}")]
    public void Load_BrokenData_FallsBackToTheOldNote(string json)
    {
        var loaded = Notebook.Load(json, legacyText: "old");

        Assert.Equal("old", Assert.Single(loaded.Notes).Text);
    }
}
