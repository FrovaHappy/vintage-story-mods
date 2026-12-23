using Xunit;

namespace SeraphAtlas.Tests;

public class MapStyleTests
{
    [Fact]
    public void GridUsesOneRowWithAnInactiveOuterMargin()
    {
        for (int i = 0; i < 3; i++)
            Assert.Equal((MapMode)(i + 1), AtlasLayout.GridHit(50 + i * 93, 28));
        Assert.Equal(MapMode.None, AtlasLayout.GridHit(50, 96));
        Assert.Equal(MapMode.None, AtlasLayout.GridHit(2, 75));
        Assert.Equal(MapMode.None, AtlasLayout.GridHit(81, 140));
    }

    [Fact]
    public void LivePaletteClampsWind()
    {
        Assert.Equal(MapStyle.Overlay(MapMode.Wind, 1), MapStyle.Overlay(MapMode.Wind, 1.5));
        Assert.NotEqual(MapStyle.Overlay(MapMode.Temperature, -5), MapStyle.Overlay(MapMode.Temperature, 25));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void SepiaWorksWithoutDepositsAndLeavesSourceIntact(int scale)
    {
        var image = ChunkImage.Import(Enumerable.Repeat(unchecked((int)0xff808080), 1024).ToArray());
        var page = new AtlasPage(256, scale);
        var filters = new DepositFilters { Visible = false, Sepia = true };
        page.Apply(default, image, filters.Tint);
        int color = page.Pixels[0];
        Assert.True((color & 255) > (color >> 8 & 255) && (color >> 8 & 255) > (color >> 16 & 255));
        Assert.Equal(255, color >>> 24);
        page.Apply(default, image);
        Assert.Equal(unchecked((int)0xff808080), page.Pixels[0]);
    }

    [Fact]
    public void SepiaKeepsMissingAndDepositColors()
    {
        var surface = new Surface();
        surface.Skip(0);
        surface.Materials[1] = Deposit.Peat;
        var page = new AtlasPage(256);
        page.Apply(default, surface.Draw(), new(true, true, 100, true));
        Assert.Equal(AtlasPage.MissingColor, page.Pixels[0]);
        Assert.Equal(0x392546, page.Pixels[1] & 0xffffff);
    }

    [Fact]
    public void SoilAndCanopyCorrectionsOnlyAffectIntendedBlocks()
    {
        Assert.Equal("soil-medium-normal", MapStyle.Soil("soil-high-normal"));
        Assert.Equal("soil-medium-normal", MapStyle.Soil("peat-none"));
        Assert.Null(MapStyle.Soil("peatbrick"));
        Assert.Null(MapStyle.Soil("farmland-dry-high"));
        Assert.Equal(0xffffff, MapStyle.Leaves("fruittree-branch", 0xffffff));
        int fruit = MapStyle.Leaves("fruittree-foliage", 0xffffff);
        Assert.True((fruit >> 8 & 255) > (fruit & 255));
        Assert.True((fruit & 255) < (MapStyle.Leaves("leaves-grown-oak", 0xffffff) & 255));
    }

    [Fact]
    public void RecentSectionsServeOnlyRequestedBitsWithLatestCommittedPixels()
    {
        var cache = new RecentTerrain(1);
        var old = new Surface().Draw();
        var latest = new Surface().Draw();
        cache.Remember(new(-1, 7), old);
        cache.Remember(new(-8, 0), old);
        cache.Remember(new(-1, 7), latest);
        var hits = new Queue<(ChunkAddress Address, ChunkImage Image)>();
        Assert.Equal(2UL, cache.TakeHits(-8, 0, (1UL << 63) | 2, hits));
        Assert.Equal((new ChunkAddress(-1, 7), latest), Assert.Single(hits));
        hits.Clear();
        cache.Remember(new(0, 0), old);
        Assert.Equal(ulong.MaxValue, cache.TakeHits(-8, 0, ulong.MaxValue, hits));
        Assert.Empty(hits);
    }

    [Fact]
    public void GridSeparatesSepiaFromExclusiveOverlays()
    {
        var filters = new DepositFilters();
        filters.Toggle(MapMode.Sepia);
        filters.Toggle(MapMode.Wind);
        filters.Toggle(MapMode.Temperature);
        Assert.True(filters.Sepia);
        Assert.Equal(MapMode.Temperature, filters.Mode);
        filters.Toggle(MapMode.Temperature);
        Assert.Equal(MapMode.None, filters.Mode);
    }
}
