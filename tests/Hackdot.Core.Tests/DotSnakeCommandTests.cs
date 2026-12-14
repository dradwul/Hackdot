using Hackdot.Core.Services;
using Hackdot.Core.Services.Missions;
using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

public class DotSnakeCommandTests
{
    private static CommandInterpreter Create()
    {
        var catalog = MissionCatalog.LoadEmbedded();
        return new CommandInterpreter(new ShellSession(catalog.CreateFileSystem(catalog.Missions[0])), TestTerminal.Text);
    }

    [Fact]
    public void Dotsnake_AsksTheDesktopToOpenTheGame()
    {
        var terminal = Create();
        string? requested = null;
        terminal.AppRequested += app => requested = app;

        Assert.StartsWith("Starting dotSnake", terminal.Run("dotsnake"));
        Assert.Equal("Snake", requested);
    }

    [Fact]
    public void TheScriptInUsrGames_OpensItToo()
    {
        var terminal = Create();
        string? requested = null;
        terminal.AppRequested += app => requested = app;

        Assert.Equal("dotsnake  README", terminal.Run("ls /usr/games"));
        Assert.Contains("dotsnake", terminal.Run("cat /usr/games/README"));
        terminal.Run("/usr/games/dotsnake");

        Assert.Equal("Snake", requested);
    }

    [Fact]
    public void ItIsASecret_NotInHelpOrTab()
    {
        var terminal = Create();

        Assert.DoesNotContain("dotsnake", terminal.Run("help"));
        Assert.DoesNotContain(terminal.Commands, command => command.Name == "dotsnake");
        Assert.Equal("dotsn", TabCompleter.Complete(terminal, "dotsn").Input);
    }
}
