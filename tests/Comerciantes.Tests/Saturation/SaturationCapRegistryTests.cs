using Xunit;

namespace Comerciantes.Tests;

public sealed class SaturationCapRegistryTests
{
    [Fact]
    public void Resolve_WithoutOverride_UsesGlobalUnitsAndAutoGev()
    {
        var registry = new SaturationCapRegistry();
        var config = new ComerciantesConfig { SaturationMaxUnits = 8 };

        SaturationCapLimits limits = registry.Resolve("game:ingot-gold", config);

        Assert.Equal(8, limits.MaxUnits);
        Assert.False(limits.HasExplicitVolumeCap);
        Assert.Equal(0.0, limits.MaxVolumeGev, 4);
    }

    [Fact]
    public void Resolve_ExactOverrideWinsOverWildcard()
    {
        var registry = new SaturationCapRegistry();
        registry.ApplyConfigCaps(new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:ingot-*"] = new SaturationCapOverride { MaxUnits = 8, MaxVolumeGev = 50 },
            ["game:ingot-gold"] = new SaturationCapOverride { MaxUnits = 2, MaxVolumeGev = 40 }
        });
        var config = new ComerciantesConfig();

        SaturationCapLimits gold = registry.Resolve("game:ingot-gold", config);
        SaturationCapLimits silver = registry.Resolve("game:ingot-silver", config);

        Assert.Equal(2, gold.MaxUnits);
        Assert.Equal(40.0, gold.MaxVolumeGev, 4);
        Assert.True(gold.HasExplicitVolumeCap);
        Assert.Equal(8, silver.MaxUnits);
        Assert.Equal(50.0, silver.MaxVolumeGev, 4);
    }

    [Fact]
    public void Resolve_ExplicitZeroDisablesLimits()
    {
        var registry = new SaturationCapRegistry();
        registry.ApplyConfigCaps(new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:ingot-gold"] = new SaturationCapOverride { MaxUnits = 0, MaxVolumeGev = 0 }
        });
        var config = new ComerciantesConfig { SaturationMaxUnits = 8 };

        SaturationCapLimits limits = registry.Resolve("game:ingot-gold", config);

        Assert.Equal(0, limits.MaxUnits);
        Assert.True(limits.HasExplicitVolumeCap);
        Assert.Equal(0.0, limits.MaxVolumeGev, 4);
    }

    [Fact]
    public void Resolve_OmittedVolumeInheritsAuto()
    {
        var registry = new SaturationCapRegistry();
        registry.ApplyConfigCaps(new Dictionary<string, SaturationCapOverride>(StringComparer.OrdinalIgnoreCase)
        {
            ["game:clay-vessel-*"] = new SaturationCapOverride { MaxUnits = 2 }
        });
        var config = new ComerciantesConfig { SaturationMaxUnits = 8 };

        SaturationCapLimits limits = registry.Resolve("game:clay-vessel-blue", config);

        Assert.Equal(2, limits.MaxUnits);
        Assert.False(limits.HasExplicitVolumeCap);
    }
}
