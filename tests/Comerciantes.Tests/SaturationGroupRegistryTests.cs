using Xunit;

namespace Comerciantes.Tests;

public sealed class SaturationGroupRegistryTests
{
    [Fact]
    public void Resolve_ExistingGroupPattern_ReturnsGroupKey()
    {
        var groups = new SaturationGroupRegistry();
        groups.ApplyConfigGroups(new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["planks"] = ["game:planks-*"]
        });

        Assert.Equal("group:planks", groups.Resolve("game:planks-oak"));
        Assert.Equal("game:axe-iron", groups.Resolve("game:axe-iron"));
    }

    [Fact]
    public void Resolve_LongestWildcardWins()
    {
        var groups = new SaturationGroupRegistry();
        groups.ApplyConfigGroups(new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["wood"] = ["game:wood-*"],
            ["planks"] = ["game:wood-planks-*"]
        });

        Assert.Equal("group:planks", groups.Resolve("game:wood-planks-oak"));
        Assert.Equal("group:wood", groups.Resolve("game:wood-log-oak"));
    }

    [Fact]
    public void Resolve_ExactPatternBeatsWildcard()
    {
        var groups = new SaturationGroupRegistry();
        groups.ApplyConfigGroups(new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["axes"] = ["game:axe-*"],
            ["iron-axe"] = ["game:axe-iron"]
        });

        Assert.Equal("group:iron-axe", groups.Resolve("game:axe-iron"));
        Assert.Equal("group:axes", groups.Resolve("game:axe-copper"));
    }

    [Fact]
    public void ApplyConfigGroups_MergesByIdAndConfigWins()
    {
        var groups = new SaturationGroupRegistry();
        groups.ApplyAssetGroups(new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["planks"] = ["game:planks-*"],
            ["logs"] = ["game:log-*"]
        });
        groups.ApplyConfigGroups(new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase)
        {
            ["planks"] = ["game:planks-oak"],
            ["new-group"] = ["game:new-*"]
        });

        Assert.Equal("group:planks", groups.Resolve("game:planks-oak"));
        Assert.Equal("game:planks-birch", groups.Resolve("game:planks-birch"));
        Assert.Equal("group:logs", groups.Resolve("game:log-oak"));
        Assert.Equal("group:new-group", groups.Resolve("game:new-item"));
    }
}
