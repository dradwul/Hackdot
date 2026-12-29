using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;
using Hackdot.Core.Services.Web;

namespace Hackdot.Core.Tests;

public class WebBrowserTests
{
    private const string Portal = "http://192.0.2.70/";

    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    private static WebBrowser Open(string mission) => new(Catalog.CreateFileSystem(Catalog.Find(mission)!));

    private static void LogIn(WebBrowser browser, string name, string password) =>
        browser.Submit("/login", "post", new Dictionary<string, string> { ["username"] = name, ["password"] = password });

    [Fact]
    public void BehindThePage_IsSolvedWithTheSourceAndBase64()
    {
        var mission = Catalog.Find("behind-the-page")!;
        var browser = Open(mission.Id);

        browser.Open(mission.Bookmarks[0].Url);
        Assert.DoesNotContain("demo", Text(browser.Page!.Html!.Body));   // only in the source…
        Assert.Contains(WebBrowser.SourceParts(browser.Page.Source), part => part.IsComment && part.Text.Contains("demo login"));

        browser.Follow(WebBrowser.SourceParts(browser.Page.Source).First(part => part.IsLink).Text);
        Assert.Null(browser.Page.Html);
        var encoded = browser.Page.Source.Split("atob(\"")[1].Split('"')[0];
        var password = TestTerminal.Create().Run($"echo {encoded} | base64 -d");

        browser.Back();
        LogIn(browser, "demo", password);

        Assert.Equal(Portal + "home/", browser.Page.Address);
        Assert.Contains(mission.Flag, browser.Page.Source);
    }

    [Fact]
    public void SomeoneElsesPayslip_IsSolvedByChangingTheNumber()
    {
        var mission = Catalog.Find("someone-elses-payslip")!;
        var browser = Open(mission.Id);

        // Not without logging in, neither in the browser nor with curl.
        browser.Open(Portal + "payslip?id=1011");
        Assert.Equal(Portal, browser.Page!.Address);
        var curl = new CommandInterpreter(new ShellSession(Catalog.CreateFileSystem(mission)), TestTerminal.Text).Run($"curl -i {Portal}payslip?id=1011");
        Assert.Contains("302 Found", curl);
        Assert.Contains("Location: /", curl);
        Assert.DoesNotContain(mission.Flag, curl);

        LogIn(browser, "pat", "p4y-day-tester");
        browser.Follow("/payslip?id=1008");
        Assert.Contains("Pat Tester", browser.Page.Source);

        browser.Open("192.0.2.70/payslip?id=1011");
        Assert.Contains(mission.Flag, browser.Page.Source);

        // By name it's the same machine, so still logged in – until you log out.
        browser.Open("http://portal/payslip?id=1009");
        Assert.Contains("Max Ek", browser.Page.Source);
        browser.Follow("/logout");
        browser.Open(Portal + "payslip?id=1011");
        Assert.Equal(Portal, browser.Page.Address);
    }

    [Theory]
    [InlineData("payslip?id=9999")]
    [InlineData("payslip")]
    [InlineData("payslip?id=../../../etc/passwd")]
    public void Records_OnlyServeWhatIsInTheFolder(string path)
    {
        var browser = Open("someone-elses-payslip");
        browser.Open(Portal);
        LogIn(browser, "pat", "p4y-day-tester");
        browser.Open(Portal + path);

        Assert.Equal(404, browser.Page!.Response!.Status);
    }

    [Fact]
    public void WrongPassword_IsRefused_AndTheHomePageStaysClosed()
    {
        var browser = Open("behind-the-page");
        browser.Open(Portal);
        LogIn(browser, "demo", "wrong");
        Assert.Equal(401, browser.Page!.Response!.Status);

        browser.Open(Portal + "home/index.html");
        Assert.Equal(Portal, browser.Page.Address);
        browser.Open(Portal + "%68ome/");
        Assert.Equal(Portal, browser.Page.Address);
    }

    [Fact]
    public void BackAndForward_WalkThroughTheHistory()
    {
        var browser = Open("dear-robots");
        browser.Open("192.0.2.10");
        browser.Open("http://192.0.2.10/robots.txt");
        browser.Back();
        Assert.Equal("http://192.0.2.10/", browser.Page!.Address);
        browser.Forward();
        Assert.Equal("http://192.0.2.10/robots.txt", browser.Page.Address);
        browser.Back();
        browser.Back();
        Assert.Null(browser.Page);
        Assert.False(browser.CanGoBack);
    }

    [Theory]
    [InlineData("http://nowhere/", BrowserProblem.UnknownHost)]
    [InlineData("http://192.0.2.10:8080/", BrowserProblem.Refused)]
    [InlineData("http://192.0.2.10:22/", BrowserProblem.NotWeb)]
    [InlineData("ftp://192.0.2.10/", BrowserProblem.BadAddress)]
    public void Problems_AreExplained(string address, BrowserProblem problem)
    {
        var browser = Open("dear-robots");
        browser.Open(address);
        Assert.Equal(problem, browser.Page!.Problem);
    }

    [Theory]
    [InlineData("/a/b.html?x=1", "c.html", "http://web/a/c.html")]
    [InlineData("/a/b.html?x=1", "/c.html", "http://web/c.html")]
    [InlineData("/a/b.html?x=1", "?x=2", "http://web/a/b.html?x=2")]
    [InlineData("/a/", "https://other:8443/z", "https://other:8443/z")]
    public void Links_AreFollowedLikeInARealBrowser(string path, string link, string expected) =>
        Assert.Equal(expected, WebAddress.Parse("http://web" + path, out _)!.Follow(link)!.ToString());

    [Fact]
    public void Links_ThatAreNotWebPages_GoNowhere() =>
        Assert.Null(WebAddress.Parse("http://web/", out _)!.Follow("javascript:alert(1)"));

    [Fact]
    public void Html_KeepsHarmlessElements_AndDropsEverythingElse()
    {
        var page = HtmlPage.Parse("""
            <title>A &amp; B</title><script>alert("<p>x</p>")</script><style>p{}</style><!-- hidden <b>x</b> -->
            <iframe src="http://x"></iframe><p onclick="evil()" class="note">1 < 2 &lt;ok&gt;<br>next<img src=x onerror=evil()></p><p>open
            """);

        Assert.Equal("A & B", page.Title);
        var paragraph = page.Body.OfType<HtmlElement>().First();
        Assert.Equal(["class"], paragraph.Attributes.Keys);
        Assert.Equal("1 < 2 <ok>next", Text([paragraph]));
        Assert.Equal(["p", "p"], page.Body.OfType<HtmlElement>().Select(element => element.Tag));
    }

    [Theory]
    [InlineData("the password is s3cret-door", true)]
    [InlineData("no clue here", false)]
    public void Validate_NeedsAPasswordForPagesBehindALogin(string clue, bool solvable)
    {
        var mission = MissionCatalog.Parse($$"""
            {
              "id": "site", "title": "t", "summary": "s", "briefing": "b", "objective": "o", "debrief": "d",
              "flag": "FLAG{inside}", "commandLimit": 5, "hints": [ "1", "2", "3" ],
              "network": { "hosts": [ { "hostname": "web", "address": "192.0.2.10",
                "services": [ { "port": 80, "name": "http", "site": { "protected": [ "/home" ], "accounts": [ { "name": "a", "password": "s3cret-door" } ] } } ],
                "fileSystem": { "files": [
                  { "path": "/var/www/html/index.html", "content": "{{clue}}" },
                  { "path": "/var/www/html/home/index.html", "content": "FLAG{inside}" } ] } } ] }
            }
            """);

        Assert.Equal(solvable, Catalog.Validate(mission).Count == 0);
    }

    [Fact]
    public void Bookmarks_OpenRealPages()
    {
        foreach (var mission in Catalog.Missions)
        {
            foreach (var bookmark in mission.Bookmarks)
            {
                var browser = Open(mission.Id);
                browser.Open(bookmark.Url);
                Assert.Equal(200, browser.Page!.Response?.Status);
            }
        }
    }

    private static string Text(IEnumerable<HtmlNode> nodes) => string.Concat(nodes.Select(node => node switch
    {
        HtmlText text => text.Text,
        HtmlElement element => Text(element.Children),
        _ => "",
    }));
}
