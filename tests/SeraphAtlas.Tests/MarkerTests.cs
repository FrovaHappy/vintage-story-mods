using Xunit;

namespace SeraphAtlas.Tests;

public class MarkerTests
{
    [Theory]
    [InlineData(1,0,0)]
    [InlineData(0.5,72,-15)]
    [InlineData(2,-20,101)]
    public void HitsUseSameProjectionAsIcons(double zoom, int panX, int panY)
    {
        var view = new MarkerView(0, 0, 512, 512, 512 * zoom, 512 * zoom, panX, panY, 1.25);
        Marker[] markers = [new(1,255,256,true), new(2,256,256,true), new(3,255,256,false)];
        var center = view.Project(markers[0]);
        Assert.Equal([1,2], view.Hits(markers, center.X + 9, center.Y - 9));
        Assert.Empty(view.Hits(markers, center.X, center.Y + 11));
    }

    [Theory]
    [InlineData(0.25, 1)]
    [InlineData(1, 1.5)]
    [InlineData(3, 2)]
    public void WorldAnchorStaysOnItsBlockAcrossMotionAndZoom(double zoom, double scale)
    {
        Marker[] markers = [new(8, 5120255.5, 5120256.5, true)];
        var view = new MarkerView(5120000, 5120000, 512, 400, 512 * zoom, 400 * zoom, 42, 17, scale);
        double x = 42 + 255.5 * zoom, y = 17 + 256.5 * zoom;
        Assert.Equal([8], view.Hits(markers, x, y));
        Assert.Equal([8], view.Hits(markers, x + 8 * scale - .01, y - 8 * scale + .01));
        Assert.Empty(view.Hits(markers, x + 8 * scale, y));
        var moved = new MarkerView(5120100, 5120050, 256, 240, 512 * zoom, 480 * zoom, 42, 17, scale);
        Assert.Empty(moved.Hits(markers, x, y));
        Assert.Equal([8], moved.Hits(markers, 42 + 155.5 * zoom * 2, 17 + 206.5 * zoom * 2));
    }

    [Fact]
    public void PinnedSelectionFollowsVisibleEdgeAndHiddenMarkersLeaveNoHit()
    {
        var view = new MarkerView(-32, -32, 64, 64, 200, 100, 30, 10, 1);
        Marker[] markers = [new(5, 1000, 0, true, true), new(4, 1000, 0, true),
            new(7, 31.5, 0, true), new(3, 31.5, 0, false)];
        Assert.Equal([5, 7], view.Hits(markers, 228, 60));
        Assert.Empty(view.Hits(markers, 231, 60));
        Assert.Empty(view.Hits(markers, 228, 60, layerVisible: false));
        Assert.Equal(1000, markers[0].X);
    }

    [Fact]
    public void OnlyConfirmedRememberedCombinationsMoveToFront()
    {
        var recent = new RecentMarkers();
        var copper = new Preset("Copper","mine",123);
        recent.Confirm(copper, true);
        for (int i = 0; i < 6; i++) recent.Confirm(copper with { Color = i }, true);
        recent.Confirm(copper, false);
        Assert.Equal(5, recent.Window(0).Count);
        Assert.Equal(copper, recent.Window(2)[4]);
        recent.Confirm(copper, true);
        Assert.Equal(copper, recent.Window(0)[0]);
        Assert.Equal(2, recent.Window(5).Count);
    }
}
