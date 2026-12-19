using Xunit;

namespace Comerciantes.Tests;

public sealed class SaturationCapLedgerTests
{
    [Fact]
    public void LargeActiveMarketsKeepEveryUnexpiredSaleAfterRestart()
    {
        var original = new SaturationCapLedger();
        for (int i = 0; i < 10_001; i++) original.Record(1, "clay", 1, 2, .5, 3);
        var restored = new SaturationCapLedger();
        restored.ImportStateJson(original.ExportStateJson());
        Assert.Equal(20002, restored.GetUnits(1, "clay", 2, 3));
        Assert.Equal(5000.5, restored.GetGev("clay", 2, 3));
        Assert.Equal(0, restored.GetUnits(1, "clay", 5, 3));
    }

    [Fact]
    public void Record_UnitsAreLocalAndGevIsGlobal()
    {
        var ledger = new SaturationCapLedger();

        ledger.Record(1, "group:ingots", 10.0, units: 2, gev: 8.0, windowDays: 3.0);

        Assert.Equal(2, ledger.GetUnits(1, "group:ingots", 10.0, 3.0));
        Assert.Equal(0, ledger.GetUnits(2, "group:ingots", 10.0, 3.0));
        Assert.Equal(8.0, ledger.GetGev("group:ingots", 10.0, 3.0), 4);
    }

    [Fact]
    public void Record_ExpiresOutsideRollingWindow()
    {
        var ledger = new SaturationCapLedger();

        ledger.Record(1, "game:ingot-gold", 10.0, units: 2, gev: 8.0, windowDays: 3.0);

        Assert.Equal(2, ledger.GetUnits(1, "game:ingot-gold", 12.9, 3.0));
        Assert.Equal(8.0, ledger.GetGev("game:ingot-gold", 12.9, 3.0), 4);
        Assert.Equal(0, ledger.GetUnits(1, "game:ingot-gold", 13.1, 3.0));
        Assert.Equal(0.0, ledger.GetGev("game:ingot-gold", 13.1, 3.0), 4);
    }

    [Fact]
    public void Record_AccumulatesOnlyEventsInsideWindow()
    {
        var ledger = new SaturationCapLedger();

        ledger.Record(1, "game:ingot-gold", 10.0, units: 2, gev: 8.0, windowDays: 3.0);
        ledger.Record(1, "game:ingot-gold", 12.0, units: 1, gev: 4.0, windowDays: 3.0);

        Assert.Equal(3, ledger.GetUnits(1, "game:ingot-gold", 12.5, 3.0));
        Assert.Equal(12.0, ledger.GetGev("game:ingot-gold", 12.5, 3.0), 4);

        Assert.Equal(1, ledger.GetUnits(1, "game:ingot-gold", 13.5, 3.0));
        Assert.Equal(4.0, ledger.GetGev("game:ingot-gold", 13.5, 3.0), 4);
    }

    [Fact]
    public void PruneAll_RemovesExpiredEventsAndEmptyKeys()
    {
        var ledger = new SaturationCapLedger();
        ledger.Record(1, "game:ingot-gold", 10.0, units: 2, gev: 8.0, windowDays: 3.0);

        ledger.PruneAll(20.0, 3.0);

        Assert.Equal(0, ledger.GetUnits(1, "game:ingot-gold", 20.0, 3.0));
        Assert.Equal(0.0, ledger.GetGev("game:ingot-gold", 20.0, 3.0), 4);
    }

    [Fact]
    public void ExportAndImport_PersistsUnitsAndGev()
    {
        var original = new SaturationCapLedger();
        original.Record(7, "group:ingots", 5.0, units: 3, gev: 12.0, windowDays: 3.0);

        string json = original.ExportStateJson();
        var restored = new SaturationCapLedger();
        restored.ImportStateJson(json);

        Assert.Equal(3, restored.GetUnits(7, "group:ingots", 5.0, 3.0));
        Assert.Equal(12.0, restored.GetGev("group:ingots", 5.0, 3.0), 4);
    }

    [Fact]
    public void ImportStateJson_OldSchemaResetsState()
    {
        const string oldJson = """{"LocalUnits":{},"GlobalGev":{}}""";
        var ledger = new SaturationCapLedger();

        ledger.ImportStateJson(oldJson);

        Assert.Equal(0, ledger.GetUnits(1, "group:ingots", 1.0, 3.0));
        Assert.Equal(0.0, ledger.GetGev("group:ingots", 1.0, 3.0), 4);
    }
}
