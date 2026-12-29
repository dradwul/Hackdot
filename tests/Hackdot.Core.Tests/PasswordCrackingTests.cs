using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

public class PasswordCrackingTests
{
    private const string SunshineHash = "a941a4c4fd0c01cddef61b8be963bf4c1e2b0811c037ce3f1835fddf6ef6c223";

    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    private static CommandInterpreter Play(string id) =>
        new(new ShellSession(Catalog.CreateFileSystem(Catalog.Find(id)!)), TestTerminal.Text);

    [Fact]
    public void Sha256Sum_GivesTheRealHash()
    {
        var terminal = TestTerminal.Create(fs => fs.WriteFile("/home/user/word.txt", "sunshine"));

        Assert.Equal($"{SunshineHash}  -", terminal.Run("echo -n sunshine | sha256sum"));
        Assert.Equal($"{SunshineHash}  word.txt", terminal.Run("sha256sum word.txt"));
        Assert.NotEqual($"{SunshineHash}  -", terminal.Run("echo sunshine | sha256sum"));   // the line break counts
    }

    [Fact]
    public void John_CracksCommonPasswords_AndRemembersThem()
    {
        var terminal = Play("hash-browns");

        Assert.Equal("0 password hashes cracked, 4 left", terminal.Run("john --show ~/evidence/lunch-users.txt"));

        var lines = terminal.Run("john ~/evidence/lunch-users.txt").Split('\n');
        Assert.Equal("Loaded 4 password hashes (Raw-SHA256)", lines[0]);
        Assert.Equal("butterfly        (kim)", lines[1]);
        Assert.Equal("1 password hash cracked, 3 left", lines[2]);
        Assert.Contains("--rules", lines[3]);

        Assert.StartsWith("kim:butterfly\n", terminal.Run("john --show ~/evidence/lunch-users.txt"));
    }

    [Fact]
    public void John_NeedsRulesForDecoratedWords_AndTheRightWordForTheRest()
    {
        var forum = Play("one-key-many-doors");
        Assert.DoesNotContain("max_ek", forum.Run("john ~/evidence/forum-leak.txt"));
        Assert.Contains("Dragon2019!      (max_ek)", forum.Run("john --rules ~/evidence/forum-leak.txt"));

        // The standard list doesn't know the project's name, not even with rules.
        var chain = Play("chain-reaction");
        chain.Run("curl http://192.0.2.60/export/users.csv > users.txt");
        Assert.Contains("0 password hashes cracked, 3 left", chain.Run("john --rules users.txt"));
        chain.Run("echo kingfisher > words.txt");
        Assert.Contains("Kingfisher2026!  (robin)", chain.Run("john --rules --wordlist words.txt users.txt"));
    }

    [Fact]
    public void John_ExplainsWhatIsWrong()
    {
        var terminal = TestTerminal.Create();

        Assert.Contains("No password hashes loaded", terminal.Run("john /etc/passwd"));
        Assert.Contains("missing.txt", terminal.Run($"echo {SunshineHash} | john --wordlist=missing.txt"));
        Assert.Contains("raw-sha256", terminal.Run("john --format=bcrypt /etc/passwd"));
        Assert.Contains("sunshine", terminal.Run($"echo {SunshineHash} | john --format=raw-sha256"));
    }

    [Fact]
    public void OneKey_OpensOnlyOneOfTheThreeMachines()
    {
        var terminal = Play("one-key-many-doors");

        foreach (var (host, opens) in new[] { ("dev-web", false), ("dev-db", false), ("dev-build", true) })
        {
            terminal.Run($"ssh max@{host}");
            terminal.Run("Dragon2019!");
            Assert.Equal(opens, terminal.IsRemote);
        }
    }

    [Theory]
    [InlineData("harbour2024!", "the harbour", true)]
    [InlineData("harbour2024!", "the lighthouse", false)]
    [InlineData("harbour-x9-2024", "the harbour", false)]
    public void Validate_KnowsWhichHashesCanBeCracked(string password, string clue, bool solvable)
    {
        var mission = MissionCatalog.Parse($$"""
            {
              "id": "crack", "title": "t", "summary": "s", "briefing": "b", "objective": "o", "debrief": "d",
              "flag": "FLAG{cracked}", "commandLimit": 5, "hints": [ "1", "2", "3" ],
              "fileSystem": {
                "users": [ { "name": "boss", "password": "{{password}}" } ],
                "directories": [ { "path": "/home/boss", "owner": "boss", "mode": "700" } ],
                "files": [
                  { "path": "/home/boss/flag.txt", "content": "FLAG{cracked}", "mode": "600" },
                  { "path": "/tmp/dump.txt", "content": "boss:{{PasswordHash.Sha256(password)}} {{clue}}" }
                ]
              }
            }
            """);

        Assert.Equal(solvable, Catalog.Validate(mission).Count == 0);
    }

    [Fact]
    public void Tab_CompletesMachinesOnceTheyAreFound_NeverBefore()
    {
        var terminal = Play("anyone-home");
        string Tab(string input) => TabCompleter.Complete(terminal, input).Input;

        Assert.Equal("ping lab-o", Tab("ping lab-o"));

        terminal.Run("nmap -sn 192.0.2.0/24");

        Assert.Equal("ping lab-old ", Tab("ping lab-o"));
        Assert.Equal("ssh deploy@lab-old ", Tab("ssh deploy@lab-o"));
        Assert.Equal("ssh deploy@192.0.2.42 ", Tab("ssh deploy@192.0.2.4"));
        Assert.Equal("nmap -sV lab-files ", Tab("nmap -sV lab-f"));
        Assert.Equal("curl http://lab-web/", Tab("curl http://lab-w"));
        Assert.Equal("curl http://lab-web/ > lab/", Tab("curl http://lab-web/ > la"));   // a file, not a machine
    }

    [Fact]
    public void Tab_CompletesTheWordlistPath()
    {
        Assert.Equal(
            "john --wordlist=/usr/share/wordlists/common.txt ",
            TabCompleter.Complete(TestTerminal.Create(), "john --wordlist=/usr/share/wordlists/c").Input);
    }
}
