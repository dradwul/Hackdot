using Hackdot.Core.Services.Settings;

namespace Hackdot.Core.Tests;

public class PlayerSettingsTests
{
    private static readonly string[] Apps = ["Files", "Notes", "Mail", "Mission", "Terminal", "Guide"];

    [Fact]
    public void NewPlayer_GetsTheTourTipsAndEverything()
    {
        var settings = PlayerSettings.New(returningPlayer: false, Apps);

        Assert.True(settings.ShowTips);
        Assert.False(settings.TourDone);
        Assert.True(settings.ShowTerminalShortcuts);
        Assert.True(settings.ShowMissionStrip);
        Assert.False(settings.ReduceMotion);
        Assert.Equal(Theme.Auto, settings.Theme);
        Assert.Empty(settings.OpenedApps);
    }

    [Fact]
    public void ReturningPlayer_SkipsTheTourAndHasNoDots()
    {
        var settings = PlayerSettings.New(returningPlayer: true, Apps);

        Assert.True(settings.TourDone);
        Assert.All(Apps, app => Assert.True(settings.HasOpened(app)));
    }

    [Fact]
    public void MarkOpened_IsTrueOnlyTheFirstTime()
    {
        var settings = PlayerSettings.New(returningPlayer: false, Apps);

        Assert.True(settings.MarkOpened("Mail"));
        Assert.False(settings.MarkOpened("Mail"));
        Assert.True(settings.HasOpened("Mail"));
    }

    [Fact]
    public void SerializeAndLoad_KeepsEverything()
    {
        var settings = PlayerSettings.New(returningPlayer: false, Apps);
        settings.ShowTips = false;
        settings.TourDone = true;
        settings.ShowTerminalShortcuts = false;
        settings.ShowMissionStrip = false;
        settings.ReduceMotion = true;
        settings.Theme = Theme.Light;
        settings.MarkOpened("Terminal");

        var loaded = PlayerSettings.Load(settings.Serialize());

        Assert.NotNull(loaded);
        Assert.False(loaded.ShowTips);
        Assert.True(loaded.TourDone);
        Assert.False(loaded.ShowTerminalShortcuts);
        Assert.False(loaded.ShowMissionStrip);
        Assert.True(loaded.ReduceMotion);
        Assert.Equal(Theme.Light, loaded.Theme);
        Assert.Contains("\"theme\":\"light\"", settings.Serialize());   // read by wwwroot/js/theme.js
        Assert.Equal(["Terminal"], loaded.OpenedApps);
    }

    [Fact]
    public void Load_MissingValues_GetDefaults()
    {
        var loaded = PlayerSettings.Load("""{"tourDone":true}""");

        Assert.NotNull(loaded);
        Assert.True(loaded.TourDone);
        Assert.True(loaded.ShowTips);
        Assert.True(loaded.ShowTerminalShortcuts);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("null")]
    public void Load_NothingUsable_IsNull(string? json) => Assert.Null(PlayerSettings.Load(json));
}
