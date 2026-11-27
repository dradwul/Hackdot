using Hackdot.Core.Services;

namespace Hackdot.Core.Tests;

public class PlayerNameTests
{
    [Theory]
    [InlineData("Ada", "Ada")]
    [InlineData("  Ada   Lovelace  ", "Ada Lovelace")]
    [InlineData("Åsa\tÖberg", "Åsa Öberg")]
    [InlineData("<b>{Neo}</b>", "bNeo/b")]
    [InlineData("Abcdefghijklmnopqrstuvwxyz", "Abcdefghijklmnopqrst")]
    [InlineData("Abcdefghijklmnopqrs tuv", "Abcdefghijklmnopqrs")]
    public void Clean_TidiesTheName(string input, string expected) => Assert.Equal(expected, PlayerName.Clean(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{}<>")]
    public void Clean_NothingUsable_IsNull(string? input) => Assert.Null(PlayerName.Clean(input));

    [Fact]
    public void Personalize_ReplacesThePlaceholder() =>
        Assert.Equal("Hi Ada, welcome! Ada rocks.", PlayerName.Personalize("Hi {player}, welcome! {player} rocks.", "Ada"));

    [Theory]
    [InlineData("Ada Lovelace", "Ada")]
    [InlineData("Neo", "Neo")]
    public void FirstName_IsTheFirstWord(string name, string expected) => Assert.Equal(expected, PlayerName.FirstName(name));

    [Fact]
    public void Personalize_LeavesOtherTextAlone() =>
        Assert.Equal("Hi, FLAG{abc}", PlayerName.Personalize("Hi, FLAG{abc}", "Ada"));
}
