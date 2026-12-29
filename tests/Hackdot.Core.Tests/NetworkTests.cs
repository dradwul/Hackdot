using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

public class NetworkTests
{
    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    private static CommandInterpreter Play(string id) =>
        new(new ShellSession(Catalog.CreateFileSystem(Catalog.Find(id)!)), TestTerminal.Text);

    private static string Run(CommandInterpreter terminal, params string[] inputs) =>
        inputs.Select(terminal.Run).ToList().Last();

    [Fact]
    public void Ping_AnswersForKnownMachines_AndExplainsUnknownNames()
    {
        var terminal = Play("anyone-home");

        var output = terminal.Run("ping lab-web");
        Assert.StartsWith("PING lab-web (192.0.2.10) 56(84) bytes of data.", output);
        Assert.Contains("4 packets transmitted, 4 received, 0% packet loss", output);
        Assert.Equal(output, terminal.Run("ping lab-web"));                     // the same every time

        Assert.Contains("2 packets transmitted", terminal.Run("ping -c 2 192.0.2.42"));
        Assert.Contains("100% packet loss", terminal.Run("ping 192.0.2.99"));

        var unknown = terminal.Execute("ping lab-wbe").Lines;
        Assert.Equal("ping: lab-wbe: Name or service not known", unknown[0].Text);
        Assert.Contains("nmap -sn 192.0.2.0/24", unknown[1].Text);
        Assert.Contains("invalid count", terminal.Run("ping -c 0 lab-web"));
    }

    [Fact]
    public void Ping_Localhost_WorksWithoutANetwork()
    {
        var terminal = TestTerminal.Create();

        Assert.StartsWith("PING localhost (127.0.0.1)", terminal.Run("ping localhost"));
    }

    [Fact]
    public void Nmap_FindsTheMachines_ThenThePorts_ThenTheVersions()
    {
        var terminal = Play("anyone-home");
        var flag = Catalog.Find("anyone-home")!.Flag;

        var discovery = terminal.Run("nmap -sn 192.0.2.0/24");
        Assert.Contains("Nmap scan report for dottech-lab (192.0.2.5)", discovery);
        Assert.Contains("Nmap scan report for lab-old (192.0.2.42)", discovery);
        Assert.Contains("256 IP addresses (4 hosts up)", discovery);
        Assert.DoesNotContain("PORT", discovery);

        var ports = terminal.Execute("nmap 192.0.2.42").Lines;
        Assert.Contains(ports, line => line.Text == "PORT     STATE SERVICE");
        Assert.Contains(ports, line => line.Text == "9000/tcp open  dottech-status");
        Assert.DoesNotContain(ports, line => line.Text.Contains(flag));
        Assert.Contains(ports, line => line.IsError && line.Text.Contains("-sV"));   // the beginner tip

        var versions = terminal.Run("nmap -sV lab-old");
        Assert.Contains("22/tcp   open  ssh            OpenSSH 7.6p1 Ubuntu 4ubuntu0.7", versions);
        Assert.Contains(flag, versions);

        Assert.Equal("22/tcp open  ssh     OpenSSH 9.6p1 Ubuntu 3ubuntu13", terminal.Run("nmap -sV -p 22 lab-web | grep tcp"));
    }

    [Fact]
    public void Nmap_ReportsDownHosts_TyposAndUnsupportedNetworks()
    {
        var terminal = Play("anyone-home");

        Assert.Contains("Host seems down", terminal.Run("nmap 192.0.2.77"));
        Assert.Contains("(0 hosts up)", terminal.Run("nmap 192.0.2.77"));
        Assert.Contains("Failed to resolve \"lab-nope\".", terminal.Run("nmap lab-nope"));
        Assert.Contains("only a whole /24 network", terminal.Run("nmap 192.0.0.0/16"));
        Assert.Contains("invalid port list", terminal.Run("nmap -p abc lab-web"));
        Assert.Contains("missing operand", terminal.Run("nmap"));
    }

    [Fact]
    public void Ssh_LogsInToTheOtherMachine_AndExitComesBack()
    {
        var terminal = Play("door-number-22");

        Assert.Contains("Permanently added '192.0.2.42'", terminal.Run("ssh deploy@192.0.2.42"));
        Assert.Equal("deploy@192.0.2.42's password:", terminal.PendingInputLabel);
        Assert.True(terminal.PendingInputIsSecret);

        var welcome = terminal.Run("D3ploy!2019");
        Assert.Contains("Ubuntu 18.04.6 LTS", welcome);
        Assert.Contains("You are now deploy on lab-old. Type exit to go back to dottech-lab.", welcome);
        Assert.True(terminal.IsRemote);
        Assert.Equal("deploy@lab-old:~$ ", terminal.Prompt().Text);
        Assert.Equal("deploy", terminal.Run("whoami"));
        Assert.Equal("lab-old", terminal.Run("cat /etc/hostname"));
        Assert.Contains("deploy.sh", terminal.Run("ls ~/app"));

        // The other machine has its own files: the player's lab folder isn't there.
        Assert.Contains("No such file", terminal.Run("ls /home/user/lab"));

        var bye = terminal.Run("exit");
        Assert.StartsWith("Connection to lab-old closed.", bye);
        Assert.False(terminal.IsRemote);
        Assert.Equal("user@dottech-lab:~$ ", terminal.Prompt().Text);
        Assert.Contains("There is no previous user", terminal.Run("exit"));

        // The second visit is not a new machine any more.
        Assert.DoesNotContain("Permanently added", terminal.Run("ssh deploy@lab-old"));
    }

    [Fact]
    public void Ssh_WrongPassword_KeepsYouWhereYouAre()
    {
        var terminal = Play("door-number-22");

        terminal.Run("ssh deploy@192.0.2.42");
        var denied = terminal.Execute("guess").Lines;

        Assert.Equal("deploy@192.0.2.42: Permission denied (publickey,password).", denied[0].Text);
        Assert.False(terminal.IsRemote);
        Assert.Equal("user", terminal.Run("whoami"));

        // A user that doesn't exist gets exactly the same answer – ssh never tells you which part was wrong.
        terminal.Run("ssh nobody@192.0.2.42");
        Assert.Equal(denied[0].Text.Replace("deploy", "nobody"), terminal.Execute("D3ploy!2019").Lines[0].Text);
    }

    [Fact]
    public void Ssh_NeedsAnOpenSshPortOnAMachineThatExists()
    {
        var terminal = Play("dear-robots");

        Assert.Equal("ssh: connect to host 192.0.2.10 port 2222: Connection refused", terminal.Run("ssh -p 2222 robin@192.0.2.10"));
        Assert.Equal("ssh: connect to host 192.0.2.99 port 22: No route to host", terminal.Run("ssh robin@192.0.2.99"));
        Assert.StartsWith("ssh: Could not resolve hostname lab-wbe", terminal.Run("ssh robin@lab-wbe"));
        Assert.Contains("isn't supported here", terminal.Run("ssh robin@lab-web cat /etc/passwd"));
        Assert.Null(terminal.PendingInputLabel);
    }

    [Fact]
    public void Exit_UndoesSuOnTheOtherMachineFirst_ThenTheConnection()
    {
        var terminal = Play("door-number-22");
        Run(terminal, "ssh deploy@lab-old", "D3ploy!2019");
        var fileSystem = terminal.Session.FileSystem;
        fileSystem.AddUser(new Models.VirtualUser("ops", "/home/ops", "0ps"));

        Run(terminal, "su - ops", "0ps");
        Assert.Equal("ops@lab-old:~$ ", terminal.Prompt().Text);
        Assert.Equal("Back to deploy.", terminal.Run("exit"));
        Assert.Equal("deploy@lab-old:~$ ", terminal.Prompt().Text);
        Assert.StartsWith("Connection to lab-old closed.", terminal.Run("exit"));
    }

    [Fact]
    public void Ssh_TimePassesOnTheMachineYouAreOn()
    {
        var terminal = Play("door-number-22");
        var local = terminal.Session.FileSystem;
        Run(terminal, "ssh deploy@lab-old", "D3ploy!2019");
        var remote = terminal.Session.FileSystem;
        var before = local.Now;

        terminal.Run("sleep 60");
        terminal.Run("exit");

        Assert.Equal(before, local.Now);
        Assert.True(remote.Now > local.Now);
    }

    [Fact]
    public void Curl_ShowsThePageSource_IncludingComments()
    {
        var terminal = Play("dear-robots");

        Assert.Equal("Disallow: /staging-admin/\nDisallow: /tmp/", terminal.Run("curl http://192.0.2.10/robots.txt | grep Disallow"));
        Assert.Contains("<!-- TODO (Robin): delete backup-2026-02.txt", terminal.Run("curl lab-web/staging-admin/"));
        Assert.Contains("<h1>DotTech Lab</h1>", terminal.Run("curl http://lab-web"));
        Assert.Contains("FLAG{", terminal.Run("curl 'http://192.0.2.10/staging-admin/backup-2026-02.txt?x=1'"));
    }

    [Fact]
    public void Curl_LikeNginx_404_403_AndNothingAboveTheWebFolder()
    {
        var terminal = Play("dear-robots");

        Assert.Contains("<title>404 Not Found</title>", terminal.Run("curl http://192.0.2.10/admin/"));
        Assert.Contains("<hr><center>nginx/1.24.0 (Ubuntu)</center>", terminal.Run("curl http://192.0.2.10/admin/"));
        Assert.Contains("403 Forbidden", terminal.Run("curl http://192.0.2.10/tmp/"));            // no index.html
        Assert.Contains("403 Forbidden", terminal.Run("curl http://192.0.2.10/tmp/notes.txt"));   // mode 600
        Assert.Contains("400 Bad Request", terminal.Run("curl http://192.0.2.10/../../etc/passwd"));
    }

    [Fact]
    public void Curl_Headers_AndHelpfulErrors()
    {
        var terminal = Play("dear-robots");

        var headers = terminal.Run("curl -I http://192.0.2.10/robots.txt").Split('\n');
        Assert.Equal(["HTTP/1.1 200 OK", "Server: nginx/1.24.0 (Ubuntu)", "Content-Type: text/plain", "Content-Length: 56", ""], headers);
        Assert.StartsWith("HTTP/1.1 404 Not Found", terminal.Run("curl -i http://192.0.2.10/nope"));

        var ssh = terminal.Execute("curl http://192.0.2.10:22/").Lines;
        Assert.Equal("curl: (1) Received HTTP/0.9 when not allowed", ssh[0].Text);
        Assert.Equal("Port 22 runs ssh, not a web server.", ssh[1].Text);

        var refused = terminal.Execute("curl http://192.0.2.10:8080/").Lines;
        Assert.Equal("curl: (7) Failed to connect to 192.0.2.10 port 8080: Connection refused", refused[0].Text);
        Assert.Contains("curl http://192.0.2.10:80/", refused[1].Text);

        Assert.Equal("curl: (6) Could not resolve host: lab-wbe", terminal.Execute("curl lab-wbe").Lines[0].Text);
        Assert.Contains("No route to host", terminal.Run("curl 192.0.2.99"));
        Assert.Contains("Protocol \"ftp\" not supported", terminal.Run("curl ftp://lab-web/"));
    }

    [Fact]
    public void Curl_OnTheBaseSystem_ServesYourOwnWebFolder()
    {
        var terminal = TestTerminal.Create();

        Assert.Contains("<html", terminal.Run("curl http://localhost/"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("22/tcp open  ssh", terminal.Run("nmap localhost"));
    }

    [Fact]
    public void Validate_FollowsPasswordsAcrossMachines()
    {
        const string template = """
            {
              "id": "net", "title": "t", "summary": "s", "briefing": "b", "objective": "o", "debrief": "d",
              "flag": "FLAG{far_away}", "commandLimit": 5, "hints": [ "1", "2", "3" ],
              "fileSystem": { "files": [ CLUE ] },
              "network": {
                "hosts": [
                  {
                    "hostname": "far", "address": "192.0.2.50",
                    "services": [ SERVICES ],
                    "fileSystem": {
                      "users": [ { "name": "kim", "password": "k1m-pw" } ],
                      "directories": [ { "path": "/home/kim", "owner": "kim", "mode": "700" } ],
                      "files": [ { "path": "/home/kim/flag.txt", "content": "FLAG{far_away}", "owner": "kim", "mode": "600" } ]
                    }
                  }
                ]
              }
            }
            """;
        const string ssh = """{ "port": 22, "name": "ssh" }""";
        const string clue = """{ "path": "/tmp/note.txt", "content": "far: kim / k1m-pw" }""";

        string Mission(string clueFile, string services) => template.Replace("CLUE", clueFile).Replace("SERVICES", services);

        Assert.Empty(Catalog.Validate(MissionCatalog.Parse(Mission(clue, ssh))));
        Assert.Contains(Catalog.Validate(MissionCatalog.Parse(Mission("", ssh))), error => error.Contains("cannot read"));
        Assert.Contains(Catalog.Validate(MissionCatalog.Parse(Mission(clue, ""))), error => error.Contains("cannot read"));   // no way in
    }

    [Fact]
    public void Validate_AcceptsFlagsOnWebPagesAndInServiceVersions()
    {
        const string template = """
            {
              "id": "net", "title": "t", "summary": "s", "briefing": "b", "objective": "o", "debrief": "d",
              "flag": "FLAG{public}", "commandLimit": 5, "hints": [ "1", "2", "3" ],
              "network": {
                "hosts": [
                  { "hostname": "web", "address": "192.0.2.80", "services": [ SERVICE ], "fileSystem": { "files": [ FILE ] } }
                ]
              }
            }
            """;
        const string page = """{ "path": "/var/www/html/a.txt", "content": "FLAG{public}" }""";
        const string privatePage = """{ "path": "/var/www/html/a.txt", "content": "FLAG{public}", "mode": "600" }""";

        Assert.Empty(Catalog.Validate(MissionCatalog.Parse(template.Replace("SERVICE", """{ "port": 80, "name": "http" }""").Replace("FILE", page))));
        Assert.NotEmpty(Catalog.Validate(MissionCatalog.Parse(template.Replace("SERVICE", """{ "port": 80, "name": "http" }""").Replace("FILE", privatePage))));
        Assert.NotEmpty(Catalog.Validate(MissionCatalog.Parse(template.Replace("SERVICE", """{ "port": 22, "name": "ssh" }""").Replace("FILE", page))));
        Assert.Empty(Catalog.Validate(MissionCatalog.Parse(template
            .Replace("SERVICE", """{ "port": 9, "name": "x", "version": "x 1.0 FLAG{public}" }""").Replace("FILE", ""))));
    }

    [Theory]
    [InlineData("""{ "hostname": "a", "address": "192.0.2.5" }""", "address 192.0.2.5")]
    [InlineData("""{ "hostname": "a", "address": "300.1.2.3" }""", "not an IPv4 address")]
    [InlineData("""{ "hostname": "a b", "address": "192.0.2.9" }""", "Host name")]
    [InlineData("""{ "hostname": "a", "address": "192.0.2.9", "services": [ { "port": 22, "name": "ssh" }, { "port": 22, "name": "ssh" } ] }""", "listed twice")]
    [InlineData("""{ "hostname": "a", "address": "192.0.2.9", "services": [ { "port": 0, "name": "ssh" } ] }""", "between 1 and 65535")]
    public void Validate_ReportsBrokenNetworks(string host, string expected)
    {
        var mission = MissionCatalog.Parse($$"""
            {
              "id": "net", "title": "t", "summary": "s", "briefing": "b", "objective": "o", "debrief": "d",
              "flag": "FLAG{x}", "commandLimit": 5, "hints": [ "1", "2", "3" ],
              "fileSystem": { "files": [ { "path": "/tmp/f", "content": "FLAG{x}" } ] },
              "network": { "hosts": [ {{host}} ] }
            }
            """);

        Assert.Contains(Catalog.Validate(mission), error => error.Contains(expected));
    }

    [Fact]
    public void NetworkMissions_EveryMachineSharesTheSameNetwork()
    {
        var fileSystem = Catalog.CreateFileSystem(Catalog.Find("anyone-home")!);

        Assert.Equal(4, fileSystem.Network.Hosts.Count);
        Assert.All(fileSystem.Network.Hosts, host => Assert.Same(fileSystem.Network, host.FileSystem.Network));
        Assert.Equal("192.0.2.5", fileSystem.Network.Local.Address);
    }
}
