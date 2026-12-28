using System.Text.Json.Nodes;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Notes;
using Hackdot.Core.Services.Saving;

namespace Hackdot.Core.Tests;

public class BackupTests
{
    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.FromHours(1));

    private sealed class MemoryStorage(int room = int.MaxValue) : IPlayerStorage
    {
        public Dictionary<string, string> Saved { get; } = [];

        public string? Read(string key) => Saved.GetValueOrDefault(key);

        public bool Write(string key, string value)
        {
            if (Saved.Where(entry => entry.Key != key).Sum(entry => entry.Value.Length) + value.Length > room)
            {
                return false;
            }

            Saved[key] = value;
            return true;
        }

        public void Remove(string key) => Saved.Remove(key);
    }

    private static MemoryStorage Player(int missions = 3)
    {
        var state = new GameState(Catalog);

        foreach (var mission in Catalog.Missions.Take(missions))
        {
            state.Activate(mission);
            state.SubmitFlag(mission.Flag);
        }

        var notebook = Notebook.Load(null);
        notebook.Scratch.Text = "Räksmörgås 🦐 \"quotes\" <b>";
        notebook.Create(number => $"Note {number}").Text = "Two";

        var storage = new MemoryStorage();
        storage.Saved[SaveKeys.Progress] = GameState.SerializeSnapshot(state.ToSnapshot());
        storage.Saved[SaveKeys.PlayerName] = "Alex";
        storage.Saved[SaveKeys.Notebook] = notebook.Serialize();
        storage.Saved[SaveKeys.Settings] = """{"showTips":false,"theme":"dark"}""";
        storage.Saved[SaveKeys.Icons] = """{"phone":{"Files":[1,2]},"wide":null}""";
        storage.Saved[SaveKeys.Snake] = "17";
        return storage;
    }

    private static string File(MemoryStorage storage) => Backup.From(storage, Now).Serialize();

    private static string With(string key, string? value)
    {
        var file = JsonNode.Parse(File(Player()))!;
        file["data"]![key] = value;
        return file.ToJsonString();
    }

    [Fact]
    public void ABackup_MovesEverythingToAnotherDevice()
    {
        var old = Player();
        var other = new MemoryStorage();
        other.Saved[SaveKeys.LegacyNotes] = "from before";
        other.Saved["hackdot.windows.v1"] = "stays";

        var backup = Backup.Parse(File(old), Catalog, out var problem)!;

        Assert.Equal(BackupProblem.None, problem);
        Assert.Equal(Now, backup.Created);
        Assert.True(backup.Restore(other));
        Assert.Equal("stays", other.Saved["hackdot.windows.v1"]);
        other.Saved.Remove("hackdot.windows.v1");
        Assert.Equal(old.Saved.OrderBy(entry => entry.Key), other.Saved.OrderBy(entry => entry.Key));
    }

    [Fact]
    public void TheSummary_SaysWhatIsInTheFile()
    {
        var summary = Backup.From(Player(), Now).Summarize(Catalog);

        Assert.Equal(new SaveSummary("Alex", 3, Catalog.Missions.Take(3).Sum(mission => mission.Points), 2), summary);
        Assert.Equal(new SaveSummary(null, 0, 0, 0), Backup.From(new MemoryStorage(), Now).Summarize(Catalog));
        Assert.Equal("hackdot-2026-12-28.json", Backup.FileName(Now));
    }

    [Theory]
    [InlineData("", BackupProblem.NotABackup)]
    [InlineData("hello", BackupProblem.NotABackup)]
    [InlineData("null", BackupProblem.NotABackup)]
    [InlineData("[1]", BackupProblem.NotABackup)]
    [InlineData("""{"name":"package","version":1}""", BackupProblem.NotABackup)]
    [InlineData("""{"app":"hackdot","version":2,"data":{},"somethingNew":[1]}""", BackupProblem.TooNew)]
    [InlineData("""{"app":"hackdot","version":1}""", BackupProblem.Damaged)]
    [InlineData("""{"app":"hackdot","version":1,"created":"2026-12-28T10:00:00+01:00","data":{}}""", BackupProblem.Damaged)]
    public void OtherFiles_AreRefused(string file, BackupProblem expected)
    {
        Assert.Null(Backup.Parse(file, Catalog, out var problem));
        Assert.Equal(expected, problem);
    }

    [Theory]
    [InlineData(SaveKeys.Progress, "{")]
    [InlineData(SaveKeys.Progress, """{"version":99}""")]
    [InlineData(SaveKeys.Progress, """{"version":1,"missions":null}""")]
    [InlineData(SaveKeys.Progress, """{"version":1,"missions":{"first-steps":null}}""")]
    [InlineData(SaveKeys.Notebook, "{}")]
    [InlineData(SaveKeys.Notebook, """{"notes":[null]}""")]
    [InlineData(SaveKeys.Settings, "[]")]
    [InlineData(SaveKeys.Icons, "x")]
    [InlineData(SaveKeys.Snake, "many")]
    [InlineData(SaveKeys.PlayerName, "   ")]
    public void ADamagedPart_RefusesTheWholeFile(string key, string value)
    {
        Assert.Null(Backup.Parse(With(key, value), Catalog, out var problem));
        Assert.Equal(BackupProblem.Damaged, problem);
    }

    [Fact]
    public void ACutOffFile_IsRefused()
    {
        var file = File(Player());
        Assert.Null(Backup.Parse(file[..(file.Length / 2)], Catalog, out var problem));
        Assert.Equal(BackupProblem.Damaged, problem);
    }

    [Fact]
    public void UnknownKeys_AreNeverWritten()
    {
        var storage = new MemoryStorage();
        Assert.True(Backup.Parse(With("somebody.elses.key", "x"), Catalog, out _)!.Restore(storage));
        Assert.DoesNotContain("somebody.elses.key", storage.Saved.Keys);
    }

    [Fact]
    public void WhenItDoesntFit_NothingChanges()
    {
        var before = Player(missions: 1).Saved;
        var full = new MemoryStorage(before.Sum(entry => entry.Value.Length) + 10);

        foreach (var (key, value) in before)
        {
            full.Saved[key] = value;
        }

        Assert.False(Backup.From(Player(missions: 20), Now).Restore(full));
        Assert.Equal(before.OrderBy(entry => entry.Key), full.Saved.OrderBy(entry => entry.Key));
    }
}
