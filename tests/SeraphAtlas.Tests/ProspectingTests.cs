using Vintagestory.GameContent;
using Xunit;

namespace SeraphAtlas.Tests;

public class ProspectingTests
{
    [Fact]
    public void ClickingCheckedOreRestoresAllAndAnotherRowReplacesIt()
    {
        Assert.Equal("alum", Survey.Toggle(null, "alum"));
        Assert.Equal("gold", Survey.Toggle("alum", "gold"));
        Assert.Null(Survey.Toggle("alum", "alum"));
    }

    [Fact]
    public void ChunkUsesExactNativeGradientForHighestOrSelectedOre()
    {
        var map = new Survey();
        var sample = Sample(0, "iron", .8);
        sample.OreReadings["gold"] = new() { TotalFactor = .11 };
        map.Add(sample);
        var values = map.Cells[(0, 1)];
        Assert.Equal(99, Survey.Gradient(values, null));
        Assert.Equal(16, Survey.Gradient(values, "gold"));
        Assert.Equal(-1, Survey.Gradient(values, "tin"));
        var tint = new Vintagestory.API.MathTools.Vec4f();
        MapNavigation.SetChunkTint(tint, 0x18ec39, 30);
        Assert.Equal(.30f, tint.W, 5);
        Assert.Equal(0xec / 255f, tint.Y);
    }

    private static PropickReading Sample(double x, string code, double factor) => new()
    {
        Position = new(x, 10, 32),
        OreReadings = { [code] = new() { TotalFactor = factor, PartsPerThousand = 4.75 } }
    };

    [Fact]
    public void LatestLocalChunkWinsButBothPointsRemainSearchable()
    {
        var map = new Survey();
        map.Add(Sample(31, "iron", .3));
        map.Add(Sample(30, "copper", .02));
        map.Add(Sample(32, "tin", .002));
        Assert.Equal(2, map.Cells.Count);
        Assert.Equal("copper", Assert.Single(map.Cells[(0, 1)]).Code);
        Assert.Empty(map.Cells[(1, 1)]);
        Assert.Equal(["copper", "iron"], map.Codes.Order());
        Assert.Equal(1, map.Cells[(0, 1)][0].Level);
    }

    public class Info(int x, bool hide)
    {
        public Chunk Chunk = new() { X = x };
        public bool hidden = hide;
        public List<Ore> Values = [new()];
    }
    public class Chunk { public int X; public int Z = 1; }
    public class Ore { public string Name = "game:ore-gold"; public int RelativeDensity = 6; public double AbsoluteDensity = .43; }

    [Fact]
    public void UnknownVisibilityAndInvalidValuesAreNotDisplayed()
    {
        var map = new Survey();
        var entry = new Info(1, false);
        entry.Values.Add(new() { Name = "game:ore-silver", AbsoluteDensity = double.NaN });
        entry.Values.Add(new() { Name = "game:ore-iron", RelativeDensity = 8 });
        map.Include([new { Chunk = new Chunk(), Values = entry.Values }, entry]);
        Assert.Equal((1, 1), Assert.Single(map.Together));
        Assert.Equal("gold", Assert.Single(map.Codes));
    }

    [Fact]
    public void NativeSelectionHandlerMatchesInstalledGame()
    {
        var method = typeof(OreMapLayer).GetMethod("onSelectionChanged",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            [typeof(string), typeof(bool)]);
        Assert.NotNull(method);
        Assert.Equal(typeof(void), method.ReturnType);
    }

    [Fact]
    public void TogetherSkipsHiddenAndLocalAndPreservesUnits()
    {
        var map = new Survey();
        map.Add(Sample(0, "iron", .3));
        map.Include([new Info(0, false), new Info(1, true), new Info(2, false)]);
        Assert.Equal(2, map.Cells.Count);
        Assert.Equal("iron", map.Cells[(0, 1)][0].Code);
        Assert.Equal(new Mineral("gold", 6, .43), Assert.Single(map.Cells[(2, 1)]));
    }

    [Theory]
    [InlineData(.025, 1)]
    [InlineData(.026, 2)]
    [InlineData(.4, 5)]
    [InlineData(1, 7)]
    public void UsesGameDensityBands(double factor, int level)
    {
        var map = new Survey();
        map.Add(Sample(0, "iron", factor));
        Assert.Equal(level, map.Cells[(0, 1)][0].Level);
    }
}
