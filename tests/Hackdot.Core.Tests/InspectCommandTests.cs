using Hackdot.Core.Services.Terminal;
using Hackdot.Core.Services.Terminal.Commands;

namespace Hackdot.Core.Tests;

public class InspectCommandTests
{
    // An unknown program: a binary header, unreadable bytes and a few readable strings in between.
    private static readonly string Binary =
        (char)0x7F + "ELF" + (char)2 + (char)1 + (char)0 + "èÿ" + "abc" + (char)0 + "http://203.0.113.50/beacon" + (char)0 + (char)0x90 + "FLAG{str1ngs}" + (char)1;

    private static CommandInterpreter Create() => TestTerminal.Create(fs =>
    {
        fs.WriteFile("/home/user/agent", Binary);
        fs.WriteFile("/home/user/holiday.jpg", "RkxBR3tmMWwzX3QzbGxzX3RoM190cnV0aH0K");
        fs.WriteFile("/home/user/beach.jpg", ((char)0xFF).ToString() + (char)0xD8 + (char)0xFF + (char)0xE0 + "JFIF");
        fs.WriteFile("/home/user/run.sh", "#!/bin/bash\necho hi\n");
        fs.WriteFile("/home/user/empty.txt", "");
        fs.WriteFile("/home/user/secret.txt", "x", owner: "root", mode: 0b110_000_000); // 600
    });

    [Theory]
    [InlineData("agent", "ELF 64-bit LSB executable, x86-64, dynamically linked, stripped")]
    [InlineData("holiday.jpg", "ASCII text")]
    [InlineData("beach.jpg", "JPEG image data, JFIF standard 1.01")]
    [InlineData("run.sh", "Bourne-Again shell script, ASCII text executable")]
    [InlineData("empty.txt", "empty")]
    [InlineData("secret.txt", "regular file, no read permission")]
    [InlineData("Downloads", "directory")]
    [InlineData("nope", "cannot open `nope' (No such file or directory)")]
    public void File_JudgesByContentNotName(string path, string expected)
    {
        Assert.Equal($"{path}: {expected}", Create().Run($"file {path}"));
    }

    [Fact]
    public void File_ChecksSeveralFiles()
    {
        Assert.Equal("beach.jpg: JPEG image data, JFIF standard 1.01\nholiday.jpg: ASCII text", Create().Run("file beach.jpg holiday.jpg"));
    }

    [Fact]
    public void File_NeedsAFile() => Assert.Equal("file: missing operand. Try 'help file'.", Create().Run("file"));

    [Fact]
    public void Strings_FindsTheReadableText()
    {
        Assert.Equal("http://203.0.113.50/beacon\nFLAG{str1ngs}", Create().Run("strings agent"));
    }

    [Fact]
    public void Strings_MinimumLength_AndPipes()
    {
        var terminal = Create();

        Assert.Equal("ELF\nabc\nhttp://203.0.113.50/beacon\nFLAG{str1ngs}", terminal.Run("strings -n 3 agent"));
        Assert.Equal("FLAG{str1ngs}", terminal.Run("strings agent | grep FLAG"));
        Assert.Equal("FLAG{str1ngs}", terminal.Run("cat agent | strings -n 10 | grep -v http"));
        Assert.Equal("strings: invalid minimum string length x", terminal.Run("strings -n x agent"));
    }

    [Fact]
    public void Strings_Find_SkipsShortRuns() =>
        Assert.Equal(["four", "longer"], StringsCommand.Find("ab\u0001four\u0002xyz\u0003longer"));
}
