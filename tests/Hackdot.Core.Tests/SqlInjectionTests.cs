using Hackdot.Core.Models.Definitions;
using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;
using Hackdot.Core.Services.Web;

namespace Hackdot.Core.Tests;

public class SqlInjectionTests
{
    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    private static readonly List<SqlTableDefinition> Tables =
    [
        new() { Name = "staff", Columns = ["name", "phone"], Rows = [["Max", "10"], ["Vera", "9"], ["Kim", null], ["O'Neil", "11"]] },
        new() { Name = "notes", Columns = ["title"], Rows = [["Secret"]] },
    ];

    private static WebBrowser Open(string mission) => new(Catalog.CreateFileSystem(Catalog.Find(mission)!));

    private static CommandInterpreter Terminal(string mission) =>
        new(new ShellSession(Catalog.CreateFileSystem(Catalog.Find(mission)!)), TestTerminal.Text);

    private static WebBrowser LogIn(string name, string password)
    {
        var browser = Open("any-password-will-do");
        browser.Open("http://192.0.2.80/");
        browser.Submit("/login", "post", new Dictionary<string, string> { ["username"] = name, ["password"] = password });
        return browser;
    }

    private static WebBrowser Search(string mission, string address, string text)
    {
        var browser = Open(mission);
        browser.Open(address);
        browser.Submit("search", null, new Dictionary<string, string> { ["q"] = text });
        return browser;
    }

    [Theory]
    [InlineData("SELECT name FROM staff WHERE name = 'Max' AND phone = '10'", "Max")]
    [InlineData("SELECT name FROM staff WHERE name = 'x' OR 1=1 --' AND phone = 'y'", "Max,Vera,Kim,O'Neil")]
    [InlineData("SELECT name FROM staff WHERE name = 'x' AND phone = '' OR '1'='1'", "Max,Vera,Kim,O'Neil")]
    [InlineData("select NAME from STAFF where name like '%M%'", "Max,Kim")]
    [InlineData("SELECT name FROM staff WHERE name NOT LIKE '%m%'", "Vera,O'Neil")]
    [InlineData("SELECT name FROM staff WHERE name = 'O''Neil'", "O'Neil")]
    [InlineData("SELECT name FROM staff WHERE name = 'O'''", "")]
    [InlineData("SELECT name FROM staff ORDER BY 1 DESC LIMIT 2", "Vera,O'Neil")]
    [InlineData("SELECT name FROM staff WHERE phone > 9 ORDER BY name", "Max,O'Neil")]
    [InlineData("SELECT name FROM staff WHERE phone IS NULL", "Kim")]
    [InlineData("SELECT name FROM staff WHERE NOT (phone IN (10, 11)) /* and */", "Vera")]
    [InlineData("SELECT name FROM staff WHERE 0 UNION SELECT title FROM notes", "Secret")]
    [InlineData("SELECT 1 UNION SELECT 1 UNION ALL SELECT 1;", "1,1")]
    [InlineData("SELECT s.name || '-' || phone AS x FROM staff s LIMIT 1", "Max-10")]
    [InlineData("SELECT name FROM sqlite_master", "staff,notes")]
    [InlineData("SELECT sql FROM sqlite_master WHERE name = \"notes\"", "CREATE TABLE notes (title)")]
    public void Sql_AnswersQuestions(string sql, string expected) =>
        Assert.Equal(expected, string.Join(',', MiniSql.Run(Tables, sql).Rows.Select(row => row[0])));

    [Theory]
    [InlineData("SELECT name FROM staff WHERE name = ''' AND phone = ''", "unrecognized token: \"''' AND phone = ''\"")]
    [InlineData("SELECT name FROM staff WHERE name = '' x", "near \"x\": syntax error")]
    [InlineData("SELECT name FROM staff WHERE", "incomplete input")]
    [InlineData("SELECT name FROM nowhere", "no such table: nowhere")]
    [InlineData("SELECT nothing FROM notes WHERE 0", "no such column: nothing")]
    [InlineData("SELECT name, phone FROM staff UNION SELECT title FROM notes", "SELECTs to the left and right of UNION do not have the same number of result columns")]
    [InlineData("SELECT name FROM staff ORDER BY 2", "1st ORDER BY term out of range - should be between 1 and 1")]
    [InlineData("SELECT name FROM staff; DROP TABLE staff", "You can only execute one statement at a time.")]
    [InlineData("DROP TABLE staff", "near \"DROP\": syntax error")]
    [InlineData("SELECT load_extension('x')", "no such function: load_extension")]
    public void Sql_ExplainsWhatIsWrong(string sql, string message) =>
        Assert.Equal(message, Assert.Throws<SqlException>(() => MiniSql.Run(Tables, sql)).Message);

    [Fact]
    public void Sql_NeverHangsOrCrashesOnStrangeText()
    {
        Assert.Throws<SqlException>(() => MiniSql.Run(Tables, "SELECT " + new string('(', 1500)));
        Assert.Throws<SqlException>(() => MiniSql.Run(Tables, new string('x', 5000)));

        const string alphabet = "'\"()-*,;=%| 1aOR";
        var random = new Random(1);

        for (var i = 0; i < 5000; i++)
        {
            var typed = string.Concat(Enumerable.Range(0, random.Next(1, 25)).Select(_ => alphabet[random.Next(alphabet.Length)]));

            try
            {
                MiniSql.Run(Tables, $"SELECT name FROM staff WHERE name = '{typed}' AND phone = 'x'");
            }
            catch (SqlException)
            {
                // The only kind of error a page can show.
            }
        }
    }

    [Theory]
    [InlineData("' OR 1=1 --", "x")]
    [InlineData("' or '1'='1' --", "")]
    [InlineData("max' --", "x")]
    [InlineData("x", "' OR '1'='1")]
    [InlineData("’ OR 1=1 —", "x")]   // typed on a phone that "improves" quotes and dashes
    [InlineData("' UNION SELECT 'nobody' --", "x")]
    public void AnyPasswordWillDo_IsSolvedWithAnyCorrectInjection(string name, string password)
    {
        var browser = LogIn(name, password);

        Assert.Equal("http://192.0.2.80/planner/", browser.Page!.Address);
        Assert.Contains(Catalog.Find("any-password-will-do")!.Flag, browser.Page.Source);
    }

    [Theory]
    [InlineData("max", "wrong", 401)]
    [InlineData("", "", 401)]
    [InlineData("'", "x", 500)]
    [InlineData("{password}", "' OR 1=1 --", 200)]   // the password still works on its own
    public void AnyPasswordWillDo_KeepsOthersOut(string name, string password, int status) =>
        Assert.Equal(status, LogIn(name, password).Page!.Response!.Status);

    [Fact]
    public void ADatabaseError_ShowsTheQuestion_WithoutBecomingPartOfThePage()
    {
        var page = LogIn("<b>'", "x").Page!;

        Assert.Contains("SELECT name FROM users WHERE name = '&lt;b&gt;''", page.Source);
        Assert.DoesNotContain("<b>", page.Source);
    }

    [Fact]
    public void TheTalkativeSearchBox_FindsPeople_AndThenEverything()
    {
        const string site = "http://192.0.2.81/";
        var mission = Catalog.Find("the-talkative-search-box")!;

        var normal = Search(mission.Id, site, "vera").Page!;
        Assert.Contains("1001", normal.Source);
        Assert.DoesNotContain("Max Ek", normal.Source);
        Assert.Contains("No matches", Search(mission.Id, site, "nobody").Page!.Source);

        Assert.Contains("SELECT name, department, phone FROM staff", Search(mission.Id, site, "'").Page!.Source);
        Assert.Contains("hr_notes (title, body)", Search(mission.Id, site, "zzz' UNION SELECT name, sql, 1 FROM sqlite_master --").Page!.Source);
        Assert.Contains(mission.Flag, Search(mission.Id, site, "zzz' UNION SELECT title, body, 1 FROM hr_notes --").Page!.Source);
        Assert.DoesNotContain(mission.Flag, Search(mission.Id, site, "' OR 1=1 --").Page!.Source);
    }

    [Fact]
    public void Gobuster_FindsWhatNobodyLinksTo()
    {
        var terminal = Terminal("the-door-nobody-listed");
        var output = terminal.Run("gobuster dir -u http://intranet -w /usr/share/wordlists/web.txt");

        Assert.Matches(@"/tickets\s+\(Status: 200\)", output);
        Assert.Matches(@"/images\s+\(Status: 403\)", output);
        Assert.DoesNotContain("/admin", output);
        Assert.DoesNotContain("/login", output);
        Assert.Contains("/logo.txt", terminal.Run("echo logo > w.txt\n") + terminal.Run("gobuster dir -u 192.0.2.90/images -w w.txt -x txt"));

        // A protected folder sends you to the login.
        Assert.Matches(@"/planner\s+\(Status: 302\).*--> /", Terminal("any-password-will-do") is var cake
            ? cake.Run("echo planner > w.txt") + cake.Run("gobuster dir -u http://192.0.2.80/ -w w.txt") : "");
    }

    [Theory]
    [InlineData("gobuster", "dir")]
    [InlineData("gobuster dir -u http://localhost/", "\"wordlist\" not set")]
    [InlineData("gobuster dir -w x", "\"url\" not set")]
    [InlineData("gobuster dir -u http://localhost/ -w missing.txt", "missing.txt")]
    [InlineData("gobuster dir -u http://nowhere/ -w /usr/share/wordlists/web.txt", "unable to connect")]
    [InlineData("gobuster dir -u http://localhost:22/ -w /usr/share/wordlists/web.txt", "unable to connect")]
    [InlineData("gobuster dir -u", "-u")]
    [InlineData("gobuster dir -z", "z")]
    public void Gobuster_ExplainsWhatIsWrong(string command, string message)
    {
        var lines = TestTerminal.Create().Execute(command).Lines;
        Assert.Contains(lines, line => line.IsError && line.Text.Contains(message));
    }

    [Fact]
    public void Gobuster_TabCompletesFoundMachines()
    {
        var terminal = Terminal("the-door-nobody-listed");
        terminal.Run("nmap 192.0.2.90");

        Assert.Equal("gobuster dir -u http://intranet/", TabCompleter.Complete(terminal, "gobuster dir -u http://int").Input);
    }
}
