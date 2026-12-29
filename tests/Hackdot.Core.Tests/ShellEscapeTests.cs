using Hackdot.Core.Models;
using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

/// <summary>less, tar, bash, PATH and variables – and the holes chapter 12 is built on.</summary>
public class ShellEscapeTests
{
    private static readonly MissionCatalog Catalog = MissionCatalog.LoadEmbedded();

    private static CommandInterpreter Play(string id) =>
        new(new ShellSession(Catalog.CreateFileSystem(Catalog.Find(id)!)), TestTerminal.Text);

    // ---------- Variables ----------

    [Theory]
    [InlineData("echo $PATH", "/usr/local/bin:/usr/bin:/bin")]
    [InlineData("echo \"I am $USER in ${HOME}!\"", "I am user in /home/user!")]
    [InlineData("echo '$PATH'", "$PATH")]
    [InlineData("echo \\$PATH", "$PATH")]
    [InlineData("echo \"\\$PATH\"", "$PATH")]
    [InlineData("echo a$NOTHING b", "a b")]
    [InlineData("echo $5 100$ $(x)", "$5 100$ $(x)")]
    public void Variables_AreFilledIn(string command, string expected) =>
        Assert.Equal(expected, TestTerminal.Create().Run(command));

    [Fact]
    public void Export_AndAssignments_SetVariables()
    {
        var terminal = TestTerminal.Create();

        terminal.Run("export NAME='two words'");
        terminal.Run("OTHER=x");
        Assert.Equal("two words x", terminal.Run("echo $NAME $OTHER"));
        Assert.Contains("declare -x NAME=\"two words\"", terminal.Run("export"));
        Assert.Contains("not a valid identifier", terminal.Run("export 1=2"));

        terminal.Run("echo hi > /tmp/$OTHER.txt");
        Assert.Equal("hi", terminal.Run("cat /tmp/x.txt"));
    }

    // ---------- PATH ----------

    [Fact]
    public void ThePath_IsSearchedInOrder_ForRunnableFiles()
    {
        var terminal = TestTerminal.Create();
        terminal.Run("echo 'echo fake' > /tmp/date");

        terminal.Run("export PATH=/tmp:$PATH");
        Assert.DoesNotContain("fake", terminal.Run("date"));

        terminal.Run("chmod +x /tmp/date");
        Assert.Equal("fake", terminal.Run("date"));
        Assert.DoesNotContain("fake", terminal.Run("/usr/bin/date"));
        Assert.DoesNotContain("fake", terminal.Run("PATH=/usr/bin:/tmp date"));
        Assert.Equal("fake", terminal.Run("date"));
    }

    [Fact]
    public void ABrokenPath_NeverLocksThePlayerOut()
    {
        var terminal = TestTerminal.Create();
        terminal.Run("export PATH=/nowhere");
        Assert.Equal("user", terminal.Run("whoami"));
    }

    [Fact]
    public void AScriptThatStartsItself_Stops()
    {
        var terminal = TestTerminal.Create();
        terminal.Run("echo date > /tmp/date");
        terminal.Run("chmod +x /tmp/date");
        terminal.Run("export PATH=/tmp:$PATH");
        Assert.Contains("too many scripts", terminal.Run("date"));
    }

    [Fact]
    public void SetUserIdPrograms_RunAsTheirOwner_WithTheCallersPath()
    {
        var terminal = Play("first-match-wins");

        var normal = terminal.Run("status-report");
        Assert.Contains("coffee machine   DOWN", normal);
        Assert.Contains("2026", normal);
        Assert.Contains("Permission denied", terminal.Run("cat /var/lib/status/servers.txt"));

        var strings = terminal.Run("strings /usr/local/bin/status-report").Split('\n');
        Assert.Contains("date", strings);
        Assert.Contains("/usr/bin/cat /var/lib/status/servers.txt", strings);
        Assert.Contains("/usr/local/bin/status-report", terminal.Run("find / -perm -4000 2>/dev/null"));

        // A fake cat changes nothing: that one has its full path.
        terminal.Run("echo 'whoami' > /tmp/cat");
        terminal.Run("chmod +x /tmp/cat");
        Assert.Equal(normal.Split('\n')[^1], terminal.Run("PATH=/tmp:$PATH status-report").Split('\n')[^1]);

        // A fake date can be a whole root shell.
        terminal.Run("echo '/bin/sh' > /tmp/date");
        terminal.Run("chmod +x /tmp/date");
        Assert.Contains("you are now root", terminal.Run("PATH=/tmp:$PATH /usr/local/bin/status-report"));
        Assert.Equal("root", terminal.Run("whoami"));
        terminal.Run("exit");
        Assert.Equal("user", terminal.Run("whoami"));
    }

    [Fact]
    public void Scripts_IgnoreSetUserId()
    {
        var terminal = TestTerminal.Create(fileSystem =>
            fileSystem.WriteFile("/usr/local/bin/who", "#!/bin/bash\nwhoami\n", "root", FilePermissions.Parse("4755")));

        Assert.Equal("user", terminal.Run("who"));
    }

    [Fact]
    public void Sudo_IgnoresThePlayersPath()
    {
        var terminal = Play("just-reading");
        terminal.Run("echo 'whoami' > /tmp/less");
        terminal.Run("chmod +x /tmp/less");
        terminal.Run("export PATH=/tmp:$PATH");

        Assert.Contains("order service started", terminal.Run("sudo less /var/log/orders.log"));
    }

    // ---------- bash ----------

    [Fact]
    public void Bash_RunsScriptsAndLines()
    {
        var terminal = TestTerminal.Create();
        terminal.Run("echo 'cd /etc' > /tmp/run.sh");
        terminal.Run("echo 'pwd' >> /tmp/run.sh");

        Assert.Contains("Permission denied", terminal.Run("/tmp/run.sh"));
        Assert.Equal("/etc", terminal.Run("sh /tmp/run.sh"));
        Assert.Equal("/etc", terminal.Run("cat /tmp/run.sh | bash"));
        Assert.Equal("user\n/home/user", terminal.Run("bash -c 'whoami; pwd'"));
        Assert.Contains("who you already are", terminal.Run("bash"));
        Assert.Contains("No such file", terminal.Run("bash /tmp/nope.sh"));
    }

    [Fact]
    public void ASetUserIdBash_OnlyKeepsItsRightsWithP()
    {
        var terminal = TestTerminal.Create(fileSystem => fileSystem.WriteFile("/bin/bash", "ELF", "root", FilePermissions.Parse("4755")));

        Assert.Equal("user", terminal.Run("bash -c whoami"));
        Assert.Equal("root", terminal.Run("bash -p -c whoami"));
        Assert.Contains("you are now root", terminal.Run("bash -p"));
        Assert.Equal("root", terminal.Run("whoami"));
    }

    // ---------- less ----------

    [Fact]
    public void Less_ShowsPages_SearchesAndQuits()
    {
        var terminal = TestTerminal.Create(fileSystem =>
            fileSystem.WriteFile("/tmp/long.txt", string.Join('\n', Enumerable.Range(1, 40).Select(n => $"line {n}")) + "\n"));

        var first = terminal.Run("less /tmp/long.txt");
        Assert.Contains("line 15", first);
        Assert.DoesNotContain("line 16", first);
        Assert.Equal(":", terminal.PendingInputLabel);
        Assert.False(terminal.PendingInputIsSecret);

        Assert.StartsWith("line 16\n", terminal.Run(""));
        Assert.StartsWith("line 33\n", terminal.Run("/LINE 33"));
        Assert.Equal("(END)", terminal.PendingInputLabel);
        Assert.Equal("Pattern not found", terminal.Run("/nothing"));
        Assert.StartsWith("line 1\n", terminal.Run("g"));
        Assert.Contains("!command", terminal.Run("h"));
        Assert.Contains("Type q to quit", terminal.Run("ls"));
        Assert.Equal("user", terminal.Run("!whoami"));
        Assert.Equal("", terminal.Run("q"));
        Assert.Null(terminal.PendingInputLabel);

        Assert.Equal(40, terminal.Run("less /tmp/long.txt | cat").Split('\n').Length);
        Assert.Contains("line 15", terminal.Run("cat /tmp/long.txt | less"));
    }

    [Fact]
    public void JustReading_TheRuleIsExact_ButLessCanStartAShell()
    {
        var terminal = Play("just-reading");

        Assert.Contains("Permission denied", terminal.Run("less /var/log/orders.log"));
        Assert.Contains("not allowed", terminal.Run("sudo less /root/flag.txt"));
        Assert.Contains("not allowed", terminal.Run("sudo less /var/log/orders.log /root/flag.txt"));

        terminal.Run("sudo less /var/log/orders.log");
        Assert.Contains("FLAG{", terminal.Run("!cat /root/flag.txt"));
        Assert.Contains("you are now root", terminal.Run("!/bin/bash"));
        Assert.Null(terminal.PendingInputLabel);
        Assert.Equal("root", terminal.Run("whoami"));
    }

    // ---------- tar ----------

    [Theory]
    [InlineData("-czf", "gzip compressed data, from Unix")]
    [InlineData("cf", "POSIX tar archive")]
    public void Tar_PacksListsAndUnpacks(string options, string kind)
    {
        var terminal = TestTerminal.Create();
        terminal.Run("echo 'åäö' > Documents/a.txt");

        Assert.Equal("", terminal.Run($"tar {options} /tmp/docs.tar Documents"));
        Assert.Equal($"/tmp/docs.tar: {kind}", terminal.Run("file /tmp/docs.tar"));
        Assert.Equal("Documents/a.txt\nDocuments/welcome.txt", terminal.Run("tar tf /tmp/docs.tar"));
        Assert.Equal("", terminal.Run("tar -xf /tmp/docs.tar -C /tmp Documents/a.txt"));
        Assert.Equal("åäö", terminal.Run("cat /tmp/Documents/a.txt"));
        Assert.Contains("No such file", terminal.Run("cat /tmp/Documents/welcome.txt"));
    }

    [Theory]
    [InlineData("tar", "say what to do")]
    [InlineData("tar -cf /tmp/x.tar", "Cowardly")]
    [InlineData("tar -cf /tmp/x.tar nope", "Cannot stat")]
    [InlineData("tar -tf /etc/passwd", "does not look like")]
    [InlineData("tar -cf /etc/x.tar Documents", "Permission denied")]
    [InlineData("tar -cf /tmp/x.tar /root", "Permission denied")]
    public void Tar_ExplainsWhatWentWrong(string command, string error) =>
        Assert.Contains(error, TestTerminal.Create().Run(command));

    [Fact]
    public void Tar_RunsCheckpointActions_AsWhoeverStartedIt()
    {
        var terminal = TestTerminal.Create();
        Assert.Equal("user", terminal.Run("tar -cf /tmp/x.tar Documents --checkpoint=1 --checkpoint-action=exec=whoami"));
        Assert.Equal("", terminal.Run("tar -cf /tmp/x.tar Documents --checkpoint-action=exec=whoami"));
    }

    [Fact]
    public void WildCard_NothingElseIsOpen_AndMistakesDontBreakTheJob()
    {
        var terminal = Play("wild-card");

        Assert.Contains("Permission denied", terminal.Run("echo whoami >> /opt/scripts/backup-uploads.sh"));
        Assert.Contains("Permission denied", terminal.Run("ls /var/backups"));

        // Mistyped names stay in the folder (there is no rm), but the right ones still work next to them.
        terminal.Run("cd /srv/uploads");
        terminal.Run("touch -- --chekpoint=1 '--checkpoint-action=exec=sh rnu.sh' --checkpoint=1 '--checkpoint-action=exec=sh run.sh'");
        terminal.Run("echo 'chmod u+s /bin/bash' > run.sh");
        Assert.Contains("--checkpoint=1", terminal.Run("ls"));
        terminal.Run("sleep 5m");

        Assert.Contains("-rwsr-xr-x", terminal.Run("ls -l /bin/bash"));
        Assert.Contains("you are now root", terminal.Run("bash -p"));
        Assert.Contains("README.txt", terminal.Run("tar -tf /var/backups/uploads.tgz"));
    }

    [Fact]
    public void WildCard_TheFixFromTheDebrief_Works()
    {
        foreach (var star in new[] { "./*", "-- *" })
        {
            var terminal = Play("wild-card");
            var script = terminal.Session.FileSystem.GetFile("/opt/scripts/backup-uploads.sh")!;
            script.Content = script.Content.Replace("*", star);
            terminal.Run("cd /srv/uploads");
            terminal.Run("echo 'cat /root/flag.txt > /tmp/flag.txt' > run.sh");
            terminal.Run("touch -- --checkpoint=1 '--checkpoint-action=exec=sh run.sh'");
            terminal.Run("sleep 5m");

            Assert.Contains("No such file", terminal.Run("cat /tmp/flag.txt"));
            Assert.NotNull(terminal.Session.FileSystem.GetFile("/var/backups/uploads.tgz"));
        }
    }

    [Fact]
    public void AShellInACronJob_DoesNotReachThePlayer()
    {
        var terminal = Play("wild-card");
        terminal.Run("cd /srv/uploads");
        terminal.Run("touch -- --checkpoint=1 --checkpoint-action=exec=sh");
        Assert.Equal("", terminal.Run("sleep 5m"));
        Assert.Equal("user", terminal.Run("whoami"));
    }
}
