using Xunit;

namespace SeraphAtlas.Tests;

public class MarkerDialogLayoutTests
{
    [Theory]
    [InlineData(200, 200, 214, 168)]
    [InlineData(980, 690, 606, 292)]
    [InlineData(0, 0, 14, 8)]
    public void NativeWindowStaysBesideCursorAndInsideScreen(int x, int y, int left, int top)
    {
        var position = AtlasLayout.MarkerDialog(x, y, 360, 400, 1000, 700);
        Assert.Equal(((double)left, (double)top), position);
    }

    [Theory]
    [InlineData(0, 400)]
    [InlineData(360, 900)]
    [InlineData(990, 400)]
    public void LeaveNativeLayoutAloneWhenUnmeasuredOrTooLarge(int width, int height) =>
        Assert.Null(AtlasLayout.MarkerDialog(100, 100, width, height, 1000, 700));
}
