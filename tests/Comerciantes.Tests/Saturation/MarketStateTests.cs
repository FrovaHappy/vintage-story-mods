using Newtonsoft.Json;
using Vintagestory.API.MathTools;
using Xunit;

namespace Comerciantes.Tests;

public class MarketStateTests
{
    private readonly BlockPos _pos = new(1, 1, 1, 0);
    private readonly ComerciantesConfig _cfg = new();

    [Fact]
    public void OrdersAndRegionalConsumptionPersistWithoutRenewalOnRead()
    {
        var world = new WorldSaturationRegistry();
        world.Cash(1, _pos, 0, "artisan", 20, _cfg);
        var order = world.Request(1, "clay", 0, 7, 16, 6, false);
        order.Fill(12, 5);
        Assert.Equal(4, world.Request(1, "clay", 1, 7, 16, 6, false).Units);
        var regional = world.Request(1, "fuel", 1, 7, 10, 4, true);
        regional.Fill(10, 3);
        world.Cash(2, _pos, 1, "artisan", 20, _cfg);
        Assert.False(world.Request(2, "fuel", 1, 7, 10, 4, true).Active);
        var restored = new WorldSaturationRegistry();
        restored.ImportStateJson(world.ExportStateJson());
        Assert.False(restored.Request(2, "fuel", 2, 7, 10, 4, true).Active);
        Assert.Equal(1, restored.Request(1, "clay", 2, 7, 16, 6, false).Funds);
        Assert.False(restored.Request(1, "clay", 7, 7, 16, 6, false).Active);
        Assert.Equal(16, restored.Request(1, "clay", 7, 14, 16, 6, false).Units);
    }

    [Fact]
    public void ReviewChargesIntegratedPackTotalAndChecksFractionAndLevel()
    {
        var offer = new TradeProduct(0, "game:clay", "attrs", 3, 1, 8, 2, 1, Total: 7, Credit: 12);
        TradeReview Make(TradeProduct product) => TradeReview.Create(2, 1, new(1, true, true, true),
            _cfg, [], [product], [new(0, 2), new(0, 2)]);
        var review = Make(offer);
        Assert.Equal(7, review.TraderDelta);
        var book = new TradeReviewBook();
        Assert.False(book.Confirm("u", book.Issue("u", review), Make(offer with { Credit = 13 }), out _));
        Assert.False(book.Confirm("u", book.Issue("u", review), Make(offer with { Level = 1 }), out _));
    }

    [Fact]
    public void EveryArchetypeAcceptsTwoAffordableStaplesAndSeasonIsLocal()
    {
        var data = JsonConvert.DeserializeObject<MarketCatalog>(File.ReadAllText(
            Path.Combine(TestRepoPaths.ComerciantesAssetsDir, "config", "markets.json")))!;
        var matrix = new TraderAffinityMatrix();
        matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        Assert.Equal(9, data.Traders.Count);
        foreach (var job in data.Traders.Keys.Append("foreign"))
        {
            foreach (var category in new[] { "food", "fuel" })
            {
                var rule = data.Resolve(matrix, job, category);
                Assert.True(rule.Affinity > 0 && rule.Budget >= 2 && rule.Target >= 64);
            }
        }
        Assert.Equal(0, data.Resolve(matrix, "foreign", "weapons_mining").Affinity);
        Assert.Equal(1, data.Season("fuel", "", 1));
        Assert.True(data.Season("fuel", "Winter", 1) > data.Season("fuel", "Summer", 1));
    }

    [Fact]
    public void MarketCreditsAndShelvesSurviveReloadAndExpireOnce()
    {
        var world = new WorldSaturationRegistry();
        world.Cash(1, _pos, 0, "artisan", 20, _cfg);
        var state = world.Market(1);
        state.Credits["u:s:i"] = 555555;
        var lot = new ResaleLot(0, "game:clay", "clay", [3, 4], 1, .1, 7, 0);
        Assert.Equal(0, state.Display(lot, 3, 64));
        Assert.Equal(1, state.Display(lot, 1, 64));
        world.Move(1, _pos, 0, "artisan", "clay", new(100, .01, 1), 4, 1, 1, false, _cfg);
        var restored = new WorldSaturationRegistry();
        restored.ImportStateJson(world.ExportStateJson());
        Assert.Equal(555555, restored.Market(1).Credits["u:s:i"]);
        Assert.Equal(lot.Bytes, restored.Market(1).Shelf.Single().Bytes);
        restored.Progress(1, 7, _cfg);
        Assert.Empty(restored.Market(1).Shelf);
        Assert.Equal(1, restored.Market(1).Families["clay"].Pending);
        restored.Progress(1, 7, _cfg);
        Assert.Equal(1, restored.Market(1).Families["clay"].Pending);
    }

    [Fact]
    public void NonStackableFirstPieceAndFullShelvesDoNotBankFutureRights()
    {
        var state = new TraderSaturationState();
        var lot = new ResaleLot(0, "item", "tools", [1], 1, 5, 7, 0);
        Assert.Equal(1, state.Display(lot, 1, 1));
        Assert.Equal(3, state.Display(lot, 16, 1));
        Assert.Equal(0, state.Display(lot, 4, 1));
        state.Shelf.Clear();
        Assert.Equal(0, state.Display(lot, 3, 1));
        Assert.Equal(1, state.Display(lot, 1, 1));
    }

    [Fact]
    public void IndexFiltersDimensionRadiusAndDoesNotRelay()
    {
        var world = new WorldSaturationRegistry();
        _cfg.SaturationSpilloverRadius = 100;
        _cfg.SaturationSpilloverFactor = .5;
        world.Move(1, _pos, 0, "artisan", "clay", new(100, .01, 1), 100, 0, 0, false, _cfg);
        Assert.Equal(.75, world.Region(2, new(51, 1, 1, 0), 0, "clay", _cfg), 6);
        Assert.Equal(1, world.Region(3, new(101, 1, 1, 0), 0, "clay", _cfg));
        Assert.Equal(1, world.Region(3, new(51, 1, 1, 1), 0, "clay", _cfg));
        Assert.Equal(1, world.Region(2, new(51, 1, 1, 0), 100, "clay", _cfg));
    }
}
