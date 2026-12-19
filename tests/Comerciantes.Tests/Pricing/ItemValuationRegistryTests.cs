using Vintagestory.API.Common;
using Xunit;

namespace Comerciantes.Tests;

public sealed class ItemValuationRegistryTests
{
    private static ItemValuationRegistry CreateLoadedRegistry()
    {
        var registry = new ItemValuationRegistry();
        registry.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        return registry;
    }

    [Fact]
    public void ResolveRejectsRustyGearAndConfiguredPrefixes()
    {
        ItemValuationRegistry registry = CreateLoadedRegistry();

        Assert.Equal("excluded", registry.Resolve("").Source);
        Assert.Equal("excluded", registry.Resolve("game:gear-rusty").Source);
        Assert.Equal("excluded", registry.Resolve("game:soil-medium-none").Source);
        Assert.Equal("excluded", registry.Resolve("game:sand-quartz").Source);
        Assert.Equal("table", registry.Resolve("game:ingot-copper").Source);
    }

    [Fact]
    public void GetBaseValueRequiresEvidenceForEachDomain()
    {
        ItemValuationRegistry registry = CreateLoadedRegistry();

        Assert.Equal(1.0, registry.GetBaseValue(new ItemStack(new TestItem("game:ingot-copper"), 1)), 4);

        Assert.Equal(4, registry.GetBaseValue(new ItemStack(new TestItem("game:ingot-iron"), 1)), 4);

        // Stone tools have 0.0 value
        var flintAxe = new TestItem("game:axe-felling-flint", maxStackSize: 1, variants: new() { ["metal"] = "flint" });
        Assert.Equal(0.0, registry.GetBaseValue(new ItemStack(flintAxe, 1)), 4);

        Assert.Equal(0, registry.GetBaseValue(new ItemStack(new TestItem("custom:mystery-item"), 1)));
        Assert.Equal(0, registry.GetBaseValue(new ItemStack(new TestBlock("custom:mystery-block"), 1)));
        Assert.Equal(0, registry.GetBaseValue(new ItemStack(new TestItem("custom:ingot-gold"), 1)));

        // Blacklisted -> 0
        Assert.Equal(0.0, registry.GetBaseValue(new ItemStack(new TestItem("game:gear-rusty"), 1)), 4);
    }

    [Fact]
    public void GetConditionMultiplier_RespectsMinDurabilityThreshold()
    {
        ItemValuationRegistry registry = CreateLoadedRegistry();
        var config = new ComerciantesConfig();

        var nonDamageable = new TestItem("game:ingot-copper", maxDurability: 0);
        Assert.Equal(1.0, registry.GetConditionMultiplier(new ItemStack(nonDamageable, 1), config), 4);

        var fullTool = new TestItem("game:pickaxe-iron", maxStackSize: 1, maxDurability: 100, remainingDurability: 100);
        Assert.Equal(1.0, registry.GetConditionMultiplier(new ItemStack(fullTool, 1), config), 4);

        var wornAcceptedTool = new TestItem("game:pickaxe-iron", maxStackSize: 1, maxDurability: 100, remainingDurability: 85);
        Assert.Equal(0.85, registry.GetConditionMultiplier(new ItemStack(wornAcceptedTool, 1), config), 4);

        var halfTool = new TestItem("game:pickaxe-iron", maxStackSize: 1, maxDurability: 100, remainingDurability: 50);
        Assert.Equal(0.5, registry.GetConditionMultiplier(new ItemStack(halfTool, 1), config), 4);
        config.EconomyMode = EconomyMode.Extreme;
        Assert.Equal(0.0, registry.GetConditionMultiplier(new ItemStack(halfTool, 1), config), 4);
    }

    [Fact]
    public void GetBaseValue_EstimatesSpecialFamiliesAndMetalTiers()
    {
        ItemValuationRegistry registry = CreateLoadedRegistry();

        // Lantern with steel material attribute: 5.0 * 2.2 = 11.0
        var steelLantern = new ItemStack(new TestBlock("game:lantern-up"), 1);
        steelLantern.Attributes.SetString("material", "steel");
        Assert.Equal(11.0, registry.GetBaseValue(steelLantern), 4);

        Assert.Equal(10, registry.GetBaseValue(new ItemStack(new TestBlock("game:anvil-copper"), 1)), 4);

        // Clothes & gem fallback paths
        Assert.Equal(2.5, registry.GetBaseValue(new ItemStack(new TestItem("game:clothes-upperbody-linen"), 1)), 4);
        Assert.Equal(10.0, registry.GetBaseValue(new ItemStack(new TestItem("game:gem-peridot-rough"), 1)), 4);
    }

    [Fact]
    public void GetInventoryValuationHint_ComputesLotOrSingleValue()
    {
        ItemValuationRegistry registry = CreateLoadedRegistry();

        InventoryValuationHint? nullHint = registry.GetInventoryValuationHint(null);
        Assert.False(nullHint.IsValuable);

        InventoryValuationHint? blacklisted = registry.GetInventoryValuationHint(new ItemStack(new TestItem("game:gear-rusty"), 1));
        Assert.False(blacklisted.IsValuable);

        Assert.Equal(0.125, registry.GetBaseValue(new ItemStack(new TestItem("game:feather", maxStackSize: 64), 1)), 4);

        InventoryValuationHint lotHint = registry.GetInventoryValuationHint(new ItemStack(new TestItem("game:fat"), 1));
        Assert.True(lotHint.IsValuable);
        Assert.Equal(3, lotHint.LotSize);
        Assert.Equal(1, lotHint.LotGearPayout);

        // The hint is the first payable quantity at base value, across slots.
        InventoryValuationHint leatherHint = registry.GetInventoryValuationHint(new ItemStack(new TestItem("game:leather-normal-plain"), 1));
        Assert.True(leatherHint.IsValuable);
        Assert.Equal(1, leatherHint.LotSize);
        Assert.Equal(2, leatherHint.LotGearPayout);

        // copper ingot = 1.0 -> single value 1.0
        InventoryValuationHint singleHint = registry.GetInventoryValuationHint(new ItemStack(new TestItem("game:ingot-copper"), 1));
        Assert.True(singleHint.IsValuable);
        Assert.Equal(1, singleHint.LotSize);
        Assert.Equal(1, singleHint.LotGearPayout);
        Assert.Equal(1.0, singleHint.BaseValue, 4);

        // A lot may span multiple stacks.
        registry.ApplyConfigOverrides(new Dictionary<string, double> { ["game:torch-basic-extinct"] = .04 });
        InventoryValuationHint blockedHint = registry.GetInventoryValuationHint(new ItemStack(new TestItem("game:torch-basic-extinct", maxStackSize: 16), 1));
        Assert.Equal(25, blockedHint.LotSize);
    }

    [Theory]
    [InlineData("chest-east", 1, 2)]
    [InlineData("fat", 3, 2)]
    [InlineData("charcoal", 8, 2)]
    [InlineData("gear-temporal", 1, 5)]
    [InlineData("pickaxe-tinbronze", 1, 11)]
    [InlineData("pickaxe-blackbronze", 1, 13)]
    [InlineData("blade-falx-iron", 1, 18)]
    [InlineData("axe-felling-iron", 1, 16)]
    public void ReferenceMatchesHalfTheLowestVanillaPackAverage(string code, int size, int price)
    {
        Assert.Equal(price / 2d, CreateLoadedRegistry().Resolve("game:" + code).Value * size, 8);
    }

    [Theory]
    [InlineData("malachite", "copper")]
    [InlineData("nativecopper", "copper")]
    [InlineData("limonite", "iron")]
    [InlineData("hematite", "iron")]
    [InlineData("magnetite", "iron")]
    [InlineData("cassiterite", "tin")]
    public void NuggetsTrackMetalContentAndLeaveRoomForProcessing(string ore, string metal)
    {
        var registry = CreateLoadedRegistry();
        var nugget = registry.Resolve("game:nugget-" + ore);
        Assert.Equal(.05, nugget.Definition?.EquivalentUnits);
        Assert.InRange(nugget.Value * 20 / registry.Resolve("game:ingot-" + metal).Value, .5, .85);
        Assert.Equal(0, registry.Resolve("other:nugget-" + ore).Value);
    }

    [Theory]
    [InlineData("ingot")]
    [InlineData("pickaxe")]
    [InlineData("blade-falx")]
    [InlineData("axe-felling")]
    public void MetalTiersIncreaseInValue(string kind)
    {
        var registry = CreateLoadedRegistry();
        double previous = 0;
        foreach (string metal in new[] { "copper", "tinbronze", "bismuthbronze", "blackbronze", "iron", "steel" })
        {
            double value = registry.Resolve($"game:{kind}-{metal}").Value;
            Assert.True(value > previous, metal);
            previous = value;
        }
    }
}
