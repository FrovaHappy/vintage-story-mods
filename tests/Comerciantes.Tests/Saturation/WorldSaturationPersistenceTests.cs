using Vintagestory.API.MathTools;
using Xunit;

namespace Comerciantes.Tests;

public sealed class WorldSaturationPersistenceTests
{
    [Fact]
    public void ExportAndImportStateJson_PersistsLocalAndGlobalVolumes()
    {
        var original = new WorldSaturationRegistry();
        var localCfg = new ComerciantesConfig { SaturationScope = SaturationScope.LocalOnly };
        var globalCfg = new ComerciantesConfig { SaturationScope = SaturationScope.Global };
        var pos = new BlockPos(10, 100, 20);

        original.RecordSale(5, pos, 12.0, "game:ingot-copper", 15.0, localCfg);
        original.RecordSale(5, pos, 12.0, "game:fat", 22.5, globalCfg);

        string json = original.ExportStateJson();

        var restored = new WorldSaturationRegistry();
        restored.ImportStateJson(json);

        Assert.Equal(15.0, restored.GetCurrentVolume(5, pos, 12.0, "game:ingot-copper", localCfg), 4);
        Assert.Equal(22.5, restored.GetCurrentVolume(99, pos, 12.0, "game:fat", globalCfg), 4);
    }

    [Fact]
    public void ImportStateJson_SupportsLegacyTraderDictionaryFormat()
    {
        const string legacyJson = """
            {
              "7": {
                "LastPos": { "X": 1, "Y": 64, "Z": 2 },
                "LastUpdatedTotalDays": 4.0,
                "VolumesByGroup": { "game:charcoal": 18.0 }
              }
            }
            """;

        var restored = new WorldSaturationRegistry();
        restored.ImportStateJson(legacyJson);

        var cfg = new ComerciantesConfig { SaturationScope = SaturationScope.LocalOnly };
        Assert.Equal(18.0, restored.GetCurrentVolume(7, new BlockPos(1, 64, 2), 4.0, "game:charcoal", cfg), 4);
    }

    [Fact]
    public void ImportStateJson_ResetsOldSnapshotSchema()
    {
        const string oldSnapshotJson = """
            {
              "Traders": {
                "7": {
                  "LastPos": { "X": 1, "Y": 64, "Z": 2 },
                  "LastUpdatedTotalDays": 4.0,
                  "VolumesByGroup": { "game:charcoal": 18.0 }
                }
              },
              "GlobalVolumes": {}
            }
            """;

        var restored = new WorldSaturationRegistry();
        restored.ImportStateJson(oldSnapshotJson);

        var cfg = new ComerciantesConfig { SaturationScope = SaturationScope.LocalOnly };
        Assert.Equal(0.0, restored.GetCurrentVolume(7, new BlockPos(1, 64, 2), 4.0, "game:charcoal", cfg), 4);
    }

    [Fact]
    public void ImportStateJson_MalformedData_LeavesEmptyRegistry()
    {
        var registry = new WorldSaturationRegistry();
        var cfg = new ComerciantesConfig { SaturationScope = SaturationScope.LocalOnly };

        registry.ImportStateJson("{not-json");
        registry.ImportStateJson("""{"Traders": null, "GlobalVolumes": null}""");

        Assert.Equal(
            0.0,
            registry.GetCurrentVolume(1, new BlockPos(0, 0, 0), 10.0, "game:charcoal", cfg),
            4);
    }
}
