using Xunit;

namespace SeraphAtlas.Tests;

public class NavigationTests
{
    [Fact]
    public void CompactWindowLeavesSpaceBelowCompassAndAboveHotbar()
    {
        var (_, height) = AtlasLayout.Size(1298, 881);
        int top = AtlasLayout.Top(881, height);
        Assert.InRange(top, 40, 48);
        Assert.True(top + height + 34 <= 881 - 120);
    }

    [Fact]
    public void ReferenceFrameLeavesRoomForHotbar()
    {
        Assert.Equal((1300, 692), AtlasLayout.Size(1440, 900));
        var (width, height) = AtlasLayout.Size(960, 540);
        Assert.InRange(width, 500, 940);
        Assert.InRange(height, 330, 440);
    }

    [Fact]
    public void TooltipKeepsWaypointDetailsAfterMovingCoordinatesToFooter()
    {
        var lines = new System.Text.StringBuilder("-1, 128, 53\r\nMina\n");
        AtlasLayout.RemoveCoordinates(lines);
        Assert.Equal("Mina\n", lines.ToString());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void SwitchingOffDepositsRestoresOriginalPixels(int scale)
    {
        var surface = new Surface();
        surface.Materials[0] = Deposit.Clay;
        surface.Materials[16] = Deposit.Peat;
        var image = surface.Draw();
        var page = new AtlasPage(256, scale);
        page.Apply(default, image);
        var original = page.Pixels.ToArray();
        var filters = new DepositFilters();
        page.Apply(default, image, filters.Tint);
        Assert.NotEqual(original[0], page.Pixels[0]);
        Assert.NotEqual(original[16 / scale], page.Pixels[16 / scale]);
        filters.Visible = false;
        page.Apply(default, image, filters.Tint);
        Assert.Equal(original, page.Pixels);
    }

    [Theory]
    [InlineData(0.25, 1)]
    [InlineData(1, 1)]
    [InlineData(6, 1.5)]
    public void RulerUsesLogicalPixels(double zoom, double scale)
    {
        var (metres, width) = AtlasLayout.Ruler(zoom, scale);
        Assert.Equal(metres * zoom, width * scale, 4);
        Assert.InRange(width, 60, 150);
    }

    [Fact]
    public void HidingDepositsKeepsIndividualSelections()
    {
        var filters = new DepositFilters { Clay = false, Opacity = 55 };
        filters.Visible = false;
        Assert.Equal(default, filters.Tint);
        filters.Visible = true;
        Assert.Equal(new Tint(false, true, 55), filters.Tint);
    }

    private readonly MapSearch search = new(100, 200, 500, 600);

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, true)]
    public void NavigationOnlyLoadsForAnOpenFullMap(bool open, bool full, bool expected) =>
        Assert.Equal(expected, MapNavigation.CanCompose(open, full));

    [Theory]
    [InlineData("-10, +40")]
    [InlineData(" -10 40 ")]
    [InlineData("-10, 123, 40")]
    public void UsesRelativeCoordinatesAndIgnoresHeight(string query) =>
        Assert.Equal(new Destination(90, 240), search.Find(query, []));

    [Theory]
    [InlineData("")]
    [InlineData("1,,2")]
    [InlineData("-101 0")]
    [InlineData("0 400")]
    [InlineData("2147483647,0")]
    [InlineData("1 abc 2")]
    public void InvalidInputDoesNotMoveMap(string query) => Assert.Null(search.Find(query, []));

    [Fact]
    public void ExactTitleWinsAndPartialMatchesCycle()
    {
        Place[] places = [new("Mina de cobre", 12.9, 34), new("Mina", 78, 90)];
        Assert.Equal(new Destination(78, 90), search.Find(" mina ", places));
        Assert.Equal(new Destination(12, 34), search.Find("MIN", places));
        Assert.Equal(new Destination(78, 90), search.Find("MIN", places));
        Assert.Equal(new Destination(12, 34), search.Find("MIN", places));
    }

    [Fact]
    public void IgnoresInvalidAndRemovedMarkers()
    {
        Assert.Equal(new Destination(1, 2), search.Find("a",
            [new("a", double.NaN, 1), new("a", -0.1, 1), new("a", 1, 2)]));
        Assert.Null(search.Find("a", []));
    }
}
