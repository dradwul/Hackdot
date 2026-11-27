using Hackdot.Core.Services.Desktop;

namespace Hackdot.Core.Tests;

public class DesktopIconsTests
{
    private static readonly string[] Ids = ["Files", "Notes", "Mail", "Mission", "Terminal"];

    [Fact]
    public void Default_PhoneFillsRowsOfThree()
    {
        var icons = DesktopIcons.Default(Ids);

        Assert.Equal(new GridCell(0, 0), icons.Phone["Files"]);
        Assert.Equal(new GridCell(2, 0), icons.Phone["Mail"]);
        Assert.Equal(new GridCell(0, 1), icons.Phone["Mission"]);
        Assert.Equal(new GridCell(1, 1), icons.Phone["Terminal"]);
    }

    [Fact]
    public void Default_WideGoesDownOneColumn()
    {
        var icons = DesktopIcons.Default(Ids);

        Assert.Equal(Enumerable.Range(0, Ids.Length).Select(row => new GridCell(0, row)), Ids.Select(id => icons.Wide[id]));
    }

    [Fact]
    public void Move_ToAFreeCell()
    {
        var icons = DesktopIcons.Default(Ids);

        Assert.True(icons.Wide.Move("Terminal", new GridCell(3, 2)));

        Assert.Equal(new GridCell(3, 2), icons.Wide["Terminal"]);
    }

    [Fact]
    public void Move_OntoAnotherIcon_SwapsThem()
    {
        var icons = DesktopIcons.Default(Ids);

        icons.Phone.Move("Terminal", new GridCell(0, 0));

        Assert.Equal(new GridCell(0, 0), icons.Phone["Terminal"]);
        Assert.Equal(new GridCell(1, 1), icons.Phone["Files"]);
    }

    [Fact]
    public void Move_StaysInsideThePhoneGrid()
    {
        var icons = DesktopIcons.Default(Ids);

        icons.Phone.Move("Files", new GridCell(7, -2));

        Assert.Equal(new GridCell(2, 0), icons.Phone["Files"]);
    }

    [Fact]
    public void Layouts_AreSeparate()
    {
        var icons = DesktopIcons.Default(Ids);

        icons.Phone.Move("Mail", new GridCell(2, 4));

        Assert.Equal(new GridCell(0, 2), icons.Wide["Mail"]);
    }

    [Fact]
    public void SerializeAndLoad_KeepsThePlaces()
    {
        var icons = DesktopIcons.Default(Ids);
        icons.Phone.Move("Mail", new GridCell(1, 3));
        icons.Wide.Move("Files", new GridCell(5, 1));

        var loaded = DesktopIcons.Load(Ids, icons.Serialize());

        Assert.Equal(new GridCell(1, 3), loaded.Phone["Mail"]);
        Assert.Equal(new GridCell(5, 1), loaded.Wide["Files"]);
        Assert.Equal(icons.Wide["Notes"], loaded.Wide["Notes"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"phone\":{\"Files\":[1]}}")]
    public void Load_BrokenData_FallsBackToDefaults(string? json)
    {
        var loaded = DesktopIcons.Load(Ids, json);

        Assert.Equal(DesktopIcons.Default(Ids).Phone.Cells, loaded.Phone.Cells);
    }

    [Fact]
    public void Load_DropsDoublesAndCellsOutsideTheGrid_AndPlacesNewIcons()
    {
        const string json = """{"phone":{"Files":[1,1],"Notes":[1,1],"Mail":[5,0],"Gone":[0,0]}}""";

        var loaded = DesktopIcons.Load(Ids, json).Phone;

        Assert.Equal(new GridCell(1, 1), loaded["Files"]);
        Assert.Equal(Ids.Length, loaded.Cells.Values.Distinct().Count());
        Assert.All(loaded.Cells.Values, cell => Assert.InRange(cell.Column, 0, DesktopIcons.PhoneColumns - 1));
        Assert.False(loaded.Cells.ContainsKey("Gone"));
    }
}
