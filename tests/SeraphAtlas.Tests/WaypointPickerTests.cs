using Xunit;

namespace SeraphAtlas.Tests;

public class WaypointPickerTests
{
    [Fact]
    public void BlackPickGetsLightEdgeWithoutFillingEmptySpace()
    {
        var tint = new Vintagestory.API.MathTools.Vec4f();
        MarkerShade.SetTint(tint, 0);
        Assert.True(tint.X >= .8f && tint.Y >= .8f && tint.Z >= .8f);
        var alpha = new byte[32 * 32];
        alpha[16 * 32 + 16] = 255;
        var pixels = MarkerShade.Outline(alpha, 32, 2);
        Assert.Equal(0, pixels[16 * 32 + 19]);
        Assert.Equal(0, pixels[16 * 32 + 16]);
    }

    [Fact]
    public void BrightIconsGetBlackAndDarkIconsGetWhite()
    {
        var tint = new Vintagestory.API.MathTools.Vec4f();
        MarkerShade.SetTint(tint, 0x00ff00);
        Assert.Equal(0, tint.X + tint.Y + tint.Z);
        MarkerShade.SetTint(tint, 0x003300);
        Assert.Equal(3, tint.X + tint.Y + tint.Z);
    }

    [Fact]
    public void PickerHidesRepeatedSymbolsAndBrokenResinWithoutRenumbering()
    {
        string[] icons = ["circle", "skull_and_crossbones", "spiral", "star1", "star2", "x",
            "wng_circle", "wng_skull_and_crossbones", "wng_spiral", "wng_star1", "wng_star2", "wng_x",
            "atlasresin", "resin", "atlasvein", "external"];
        var shown = IconPage.Build(icons).SelectMany(p => p.Sheets).SelectMany(s => s).Order();
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 13, 14, 15 }, shown);
        Assert.Equal(3, IconPage.VisibleIndex(icons, 9));
        Assert.Equal(13, IconPage.VisibleIndex(icons, 12));
        Assert.Equal(0, IconPage.VisibleIndex(["wng_circle"], 0));
    }

    [Fact]
    public void BorderAndGlyphShareTheNativeZoomAndHoverScale()
    {
        Assert.Equal(18.5f * .85f, MarkerShade.Diameter(20, 1, .85f, false), 4);
        Assert.Equal(33f * .85f, MarkerShade.Diameter(30, .5f, .85f, true), 4);
        Assert.Equal(30f, MarkerShade.PaddedSize(20f));
        Assert.Equal(60f, MarkerShade.PaddedSize(40f));
    }

    [Fact]
    public void BuildIncludesAllWaypointIconsWithoutDuplicateIds()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "assets", "seraphatlas", "textures", "icons", "worldmap");
        var pack = Path.Combine(root, "waypointsnextgen");
        Assert.True(Directory.Exists(pack));
        var files = Directory.GetFiles(pack, "*.svg");
        Assert.Equal(204, files.Length);
        Assert.Equal(25, files.Count(file => Path.GetFileName(file).StartsWith("wng_", StringComparison.Ordinal)));
        var ids = Directory.GetFiles(root, "*.svg", SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension);
        Assert.Equal(212, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(212, ids.Count());
    }

    [Fact]
    public void DiscardedEditLeavesLiveIconAndColorUntouched()
    {
        var original = new Vintagestory.GameContent.Waypoint { Icon = "home", Color = 123, Pinned = true, Title = "Casa" };
        var draft = WaypointPickerPatch.Draft(original);
        draft.Icon = "star1";
        draft.Color = 456;
        var reopened = WaypointPickerPatch.Draft(original);
        Assert.Equal("home", reopened.Icon);
        Assert.Equal(123, reopened.Color);
        Assert.True(reopened.Pinned);
        Assert.Equal("Casa", reopened.Title);
    }

    [Fact]
    public void PagerIsCenteredBelowGroupsAndAboveIcons()
    {
        foreach (int width in new[] { 300, 320 })
        {
            int mid = width / 2;
            Assert.Equal(-1, IconPage.PagerHit(mid - 28, 42, width));
            Assert.Equal(1, IconPage.PagerHit(mid + 28, 42, width));
            Assert.Equal(0, IconPage.PagerHit(mid, 42, width));
            Assert.Equal(0, IconPage.PagerHit(mid + 28, 31, width));
            Assert.Equal(0, IconPage.PagerHit(mid + 28, IconPage.GridTop, width));
            Assert.Equal(0, IconPage.PagerHit(12, 42, width));
        }
    }

    [Fact]
    public void GroupGridJumpsDirectlyAndCyclesOnlyWithinThatGroup()
    {
        var pages = IconPage.Build(["circle", "home", "apple", "atlaspeat", .. Enumerable.Repeat("external", 49)]);
        Assert.Equal(new[] { "other", "places", "food", "resources" }, pages.Select(p => p.Group));
        Assert.Equal(3, pages[0].Sheets.Length);
        Assert.Single(pages[1].Sheets);
        Assert.Equal(0, IconPage.GridHit(0, 0, 320, 4));
        Assert.Equal(1, IconPage.GridHit(80, 5, 320, 4));
        Assert.Equal(2, IconPage.GridHit(150, 5, 300, 4));
        Assert.Equal(3, IconPage.GridHit(299, 29, 300, 4));
        Assert.Equal(-1, IconPage.GridHit(100, 32, 320, 4));
        Assert.Equal(7, IconPage.GridHit(299, 29, 300, 8));
    }

    [Theory]
    [InlineData(0x000000, true)]
    [InlineData(0x0000ff, true)]
    [InlineData(0x00ff00, false)]
    [InlineData(0xffffff, false)]
    [InlineData(0x757575, true)]
    [InlineData(0x767676, false)]
    public void BackgroundUsesHigherContrast(int color, bool white) =>
        Assert.Equal(white, MarkerShade.WhiteBehind(color | -16777216));

    [Fact]
    public void ExpandedGroupsHaveDistinctShortcuts()
    {
        var pages = IconPage.Build(["star1", "bear", "sunflower", "trader_treasure", "oak", "home", "zinc", "chest"]);
        Assert.Equal(8, pages.Select(p => p.Symbol).Distinct().Count());
    }

    [Fact]
    public void SubpixelStrokesRetainCoverageWithoutDarkeningTransparentPixels()
    {
        byte[] alpha = [255, 0, 0, 0, 0, 0, 0, 0, 0, 0, 255, 255, 0, 0, 255, 255];
        var pixels = MarkerShade.Reduce(alpha, 4, 2);
        Assert.Equal(new[] { 0x40ffffff, 0xffffff, 0xffffff, -1 }, pixels);
    }

    [Fact]
    public void MarkerRenderPatchCanBeReinstalledAfterLeavingWorld()
    {
        for (int i = 0; i < 2; i++)
        {
            using var patch = MarkerShade.Install(null!, null!, new(), Assert.Fail);
            Assert.NotNull(patch);
        }
    }

    [Fact]
    public void PickerCanAttachAndDetachAcrossWorlds()
    {
        for (int i = 0; i < 2; i++)
        {
            using var patch = WaypointPickerPatch.Install(Assert.Fail);
            Assert.NotNull(patch);
        }
    }

    [Fact]
    public void PagesKeepEveryNativeIndexIncludingUnrecognizedIcons()
    {
        string[] icons = ["home", "atlaspeat", "apple", .. Enumerable.Range(0, 55).Select(i => $"external{i}")];
        var pages = IconPage.Build(icons);
        Assert.All(pages.SelectMany(p => p.Sheets), sheet => Assert.InRange(sheet.Length, 1, 24));
        Assert.Equal(Enumerable.Range(0, icons.Length), pages.SelectMany(p => p.Sheets).SelectMany(s => s).Order());
        Assert.Contains(pages, p => p.Group == "resources" && p.Sheets[0].Contains(1));
        Assert.Contains(pages, p => p.Group == "food" && p.Sheets[0].Contains(2));
    }

    [Theory]
    [InlineData(0xff0000)]
    [InlineData(0x00ff00)]
    [InlineData(0x0000ff)]
    [InlineData(0x345678)]
    [InlineData(0x777777)]
    [InlineData(0)]
    public void ColorRoundTripsNativeArgb(int rgb)
    {
        int color = rgb | -16777216;
        Assert.Equal(color, PickerColor.From(color).Argb);
    }

    [Fact]
    public void MaskFollowsSilhouetteWithoutWrappingToNeighborRows()
    {
        var alpha = new byte[32 * 32];
        alpha[16 * 32 + 31] = 255;
        var mask = MarkerShade.Outline(alpha, 32, 2);
        Assert.Equal(255, mask[16 * 32 + 30]);
        Assert.Equal(0, mask[17 * 32]);
        Assert.Equal(0, mask[0]);
    }
}
