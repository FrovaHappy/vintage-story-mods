using System.Text;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Comerciantes.Tests;

public class MigrationTests
{
    private readonly Dictionary<string, byte[]> _data = new()
    {
        ["tradersoverhaul_world_saturation"] = Encoding.UTF8.GetBytes("""
        {"SchemaVersion":2,"Traders":{"7":{"LastUpdatedTotalDays":4,"VolumesByGroup":{"game:charcoal":18}}},"GlobalVolumes":{"game:fat":50}}
        """),
        ["tradersoverhaul_known_traders"] = Encoding.UTF8.GetBytes("""{"player":{"7":{"TraderMoney":4,"EntityId":7}}}"""),
        ["tradersoverhaul_saturation_caps"] = Encoding.UTF8.GetBytes("""
        {"SchemaVersion":1,"LocalUnits":{"7":{"game:charcoal":[{"TotalDays":5,"Units":3}],"game:grain-rye":[{"TotalDays":5,"Units":11}]}},"GlobalGev":{}}
        """)
    };

    private readonly ComerciantesConfig _cfg = new() { SaturationMaxUnits = 2 };
    private bool Run(WorldSaturationRegistry world, int interrupt = 0)
    {
        int writes = 0;
        return EconomySave.Open(k => _data.GetValueOrDefault(k), (k, bytes) =>
        {
            if (++writes == interrupt) throw new IOException();
            _data[k] = bytes;
        }, _cfg, 5, key => new(key.Contains("coal") ? "fuel" : "grain", 1, .5, 100, .15),
        world, new(), new(), () => { _cfg.SaturationMaxUnits = 0; return true; }, s => _error = s);
    }
    private string _error = "";

    [Theory]
    [InlineData("""{"AnchorsUntil":-1}""")]
    [InlineData("""{"Capital":0}""")]
    [InlineData("""{"Prosperity":{"Points":-1}}""")]
    [InlineData("""{"Cash":{"Balance":1,"BaseCapital":40,"Issued":-1}}""")]
    [InlineData("""{"Shelf":[{"Code":"a:b","Family":"fuel","Slot":1000,"Stock":1,"Bytes":"AQ==","Units":1,"Anchor":2,"ExcludedUnits":2}]}""")]
    public void InvalidAccountingCannotPartiallyReplaceLiveState(string bad)
    {
        var world = new WorldSaturationRegistry();
        Assert.True(Run(world));
        var data = JObject.Parse(Encoding.UTF8.GetString(_data[EconomySave.Current]));
        data["World"]!["Traders"]!["7"] = JObject.Parse(bad);
        _data[EconomySave.Current] = Encoding.UTF8.GetBytes(data.ToString());
        Assert.False(Run(world));
        Assert.Equal(20, world.Market(7).Families["fuel"].Deviation);
    }

    [Fact]
    public void ReinstallationAndRestartKeepBalancesRequestsAndUnresolvedResale()
    {
        var world = new WorldSaturationRegistry();
        Assert.True(Run(world));
        var state = world.Market(7);
        state.Credits["a:mod:old"] = 192;
        state.Credits["b:mod:old"] = 349;
        state.Display(new(0, "mod:old", "fuel", [2], 1, 2, 12, 0), 4, 64);
        world.Cash(7, state.LastPos, 5, "artisan", 15, _cfg);
        world.Request(7, "fuel", 5, 10, 3, 5, false).Fill(2, 1);
        _data[EconomySave.Current] = EconomySave.Encode(world, new(), new());
        var restored = new WorldSaturationRegistry();
        Assert.True(Run(restored), _error);
        var after = restored.Market(7);
        Assert.Equal(1, after.Orders["fuel"].Units);
        Assert.Equal(15, after.Cash!.Balance);
        Assert.Equal("mod:old", Assert.Single(after.Shelf).Code);
        Assert.Equal(state.Credits, after.Credits);
        restored.Prune(14, _cfg);
        Assert.Empty(after.Shelf);
        Assert.Empty(after.Orders);
        Assert.Equal(state.Credits, after.Credits);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void RestartKeepsOriginalAndConvertsOnce(int interrupt)
    {
        var original = _data.ToArray();
        Assert.True((interrupt == 0) == Run(new(), interrupt), _error);
        var world = new WorldSaturationRegistry();
        Assert.True(Run(world));
        var backup = _data[EconomySave.Backup];
        Assert.True(Run(world));
        Assert.Same(backup, _data[EconomySave.Backup]);
        Assert.Equal(2, (int)JObject.Parse(Encoding.UTF8.GetString(backup))["Config"]!["SaturationMaxUnits"]!);
        Assert.Equal(0, _cfg.SaturationMaxUnits);
        foreach (var pair in original) Assert.Same(pair.Value, _data[pair.Key]);
        Assert.Equal(20, world.Market(7).Families["fuel"].Deviation);
        Assert.Equal(11, world.Market(7).Families["grain"].Deviation);
        Assert.Equal(0, world.Market(7).Prosperity!.Points);
        Assert.Equal(2, world.Market(7).Families.Count);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("""{"SchemaVersion":34,"Traders":{}}""")]
    [InlineData("""{"SchemaVersion":2,"Traders":{"9":null}}""")]
    [InlineData("""{"SchemaVersion":2,"Traders":{"7":{"LastUpdatedTotalDays":-4}}}""")]
    [InlineData("""{"Traders":{},"Traders":{}}""")]
    public void CorruptionDoesNotReplaceOriginal(string json)
    {
        _data["tradersoverhaul_world_saturation"] = Encoding.UTF8.GetBytes(json);
        Assert.False(Run(new()));
        Assert.False(_data.ContainsKey(EconomySave.Current));
    }

    [Fact]
    public void DamagedCurrentNeverReplaysOldBalances()
    {
        Assert.True(Run(new()));
        _data[EconomySave.Current] = [0];
        Assert.False(Run(new()));
        _data.Clear();
        Assert.True(Run(new()));
    }
}
