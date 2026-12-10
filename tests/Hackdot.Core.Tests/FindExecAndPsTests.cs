using Hackdot.Core.Models;
using Hackdot.Core.Services;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

public class FindExecAndPsTests
{
    private static CommandInterpreter Create(string? sudoers = null) => TestTerminal.Create(fs =>
    {
        fs.WriteFile("/home/user/logs/a.log", "alpha");
        fs.WriteFile("/home/user/logs/b.log", "beta");
        fs.WriteFile("/root/flag.txt", "FLAG{root}", owner: "root", mode: 0b110_000_000);
        if (sudoers is not null)
        {
            fs.WriteFile(Sudoers.FilePath, sudoers, owner: "root", mode: 0b100_100_000);
        }

        fs.AddProcess(new VirtualProcess(1, "root", "/sbin/init"));
        fs.AddProcess(new VirtualProcess(777, "root", "/tmp/.x/miner --pool 203.0.113.9:3333", 97.5, 4.2));
        fs.AddProcess(new VirtualProcess(1201, "user", "-bash", 0, 0.2));
    });

    [Fact]
    public void Exec_RunsTheCommandForEveryMatch()
    {
        Assert.Equal("alpha\nbeta", Create().Run("find logs -name '*.log' -exec cat {} \\;"));
    }

    [Fact]
    public void Exec_NeedsTheSemicolon() =>
        Assert.Equal("find: missing argument to '-exec'", Create().Run("find logs -exec cat {}"));

    [Fact]
    public void Quit_StopsAfterTheFirstMatch() =>
        Assert.Equal("logs/a.log", Create().Run("find logs -name '*.log' -quit"));

    [Fact]
    public void Exec_AShell_AsYourself_ChangesNothing()
    {
        var terminal = Create();

        Assert.Contains("who you already are", terminal.Run("find . -exec /bin/sh \\; -quit"));
        Assert.Equal("user", terminal.Run("whoami"));
    }

    [Fact]
    public void SudoFind_ExecShell_GivesARootShell_UntilExit()
    {
        var terminal = Create("user ALL=(root) NOPASSWD: /usr/bin/find");

        Assert.Contains("you are now root", terminal.Run("sudo find . -exec /bin/sh \\; -quit"));
        Assert.Equal("root", terminal.Run("whoami"));
        Assert.Equal("FLAG{root}", terminal.Run("cat /root/flag.txt"));

        terminal.Run("exit");
        Assert.Equal("user", terminal.Run("whoami"));
    }

    [Fact]
    public void Ps_ShowsYourOwnProcesses() =>
        Assert.Equal("    PID CMD\n   1201 bash", Create().Run("ps"));

    [Fact]
    public void PsAux_ShowsEveryoneWithTheFullCommand()
    {
        var output = Create().Run("ps aux");

        Assert.StartsWith("USER          PID %CPU %MEM COMMAND", output);
        Assert.Contains("root          777 97.5  4.2 /tmp/.x/miner --pool 203.0.113.9:3333", output);
        Assert.Equal(output, Create().Run("ps -ef"));
        Assert.Equal("root          777 97.5  4.2 /tmp/.x/miner --pool 203.0.113.9:3333", Create().Run("ps aux | grep miner"));
    }

    [Fact]
    public void Ps_UnknownOption() => Assert.Equal("ps: invalid option -- 'z'. Try 'help ps'.", Create().Run("ps -z"));
}
