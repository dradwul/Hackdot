using Hackdot.Core.Services.Terminal;

namespace Hackdot.Core.Tests;

public class WildcardTests
{
    private static CommandInterpreter Create() => TestTerminal.Create(fs =>
    {
        fs.WriteFile("/home/user/photos/IMG_1.jpg", "a");
        fs.WriteFile("/home/user/photos/IMG_2.jpg", "b");
        fs.WriteFile("/home/user/photos/notes.txt", "c");
        fs.WriteFile("/home/user/photos/.hidden.jpg", "d");
        fs.WriteFile("/home/user/logs/app.log", "x");
        fs.WriteFile("/home/user/logs/web.log", "y");
        fs.WriteFile("/root/secret.jpg", "s", owner: "root", mode: 0b110_000_000);
    });

    [Fact]
    public void Star_BecomesTheMatchingFiles_InOrder()
    {
        var terminal = Create();
        terminal.Run("cd photos");

        Assert.Equal("IMG_1.jpg IMG_2.jpg", terminal.Run("echo *.jpg"));
        Assert.Equal("IMG_1.jpg IMG_2.jpg notes.txt", terminal.Run("echo *"));
        Assert.Equal("IMG_2.jpg", terminal.Run("echo IMG_?.jpg | cut -d' ' -f2"));
    }

    [Fact]
    public void HiddenFiles_OnlyMatchAPatternStartingWithADot()
    {
        var terminal = Create();
        terminal.Run("cd photos");

        Assert.DoesNotContain(".hidden.jpg", terminal.Run("echo *"));
        Assert.Equal(".hidden.jpg", terminal.Run("echo .*.jpg"));
    }

    [Fact]
    public void Paths_KeepTheirFormAsTyped()
    {
        var terminal = Create();

        Assert.Equal("photos/IMG_1.jpg photos/IMG_2.jpg", terminal.Run("echo photos/*.jpg"));
        Assert.Equal("/home/user/logs/app.log /home/user/logs/web.log", terminal.Run("echo /home/user/logs/*"));
        Assert.Equal("/home/user/logs/app.log /home/user/logs/web.log", terminal.Run("echo ~/logs/*.log"));
        Assert.Equal("logs/app.log photos/IMG_1.jpg", terminal.Run("echo */app.log */IMG_1.jpg"));
    }

    [Fact]
    public void QuotedPatterns_AndNoMatches_StayAsTyped()
    {
        var terminal = Create();

        Assert.Equal("*.jpg", terminal.Run("echo '*.jpg'"));
        Assert.Equal("*.jpg", terminal.Run("echo \\*.jpg"));
        Assert.Equal("*.png", terminal.Run("echo *.png"));
    }

    [Fact]
    public void Commands_GetEveryMatch()
    {
        var terminal = Create();

        Assert.Equal("a\nb", terminal.Run("cat photos/IMG_*.jpg"));
        Assert.Equal("photos/IMG_1.jpg: ASCII text\nphotos/IMG_2.jpg: ASCII text", terminal.Run("file photos/*.jpg"));
        Assert.Equal("2 total", terminal.Run("wc -l logs/* | tail -n 1").Trim());
    }

    [Fact]
    public void FoldersYouCannotRead_AreNotListed() =>
        Assert.Equal("/root/*.jpg", Create().Run("echo /root/*.jpg"));

    [Fact]
    public void FindPatterns_StillWorkWhenQuoted() =>
        Assert.Equal("/home/user/logs/app.log\n/home/user/logs/web.log", Create().Run("find /home -name '*.log'"));
}
