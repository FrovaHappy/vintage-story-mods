using SeraphQoL.Loot;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class LootProfileApplicationTests
{
    private static LootProfileDefinition Profile(params LootEntityRule[] entities)
    {
        return new LootProfileDefinition { Id = "test-profile", Entities = [.. entities] };
    }

    private static LootEntityRule Entity(string entityPattern, params LootTierRule[] tiers)
    {
        return new LootEntityRule { EntityPatterns = [entityPattern], Tiers = [.. tiers] };
    }

    private static LootTierRule Tier(string tierPattern, params LootDropDefinition[] drops)
    {
        return new LootTierRule { TierPatterns = [tierPattern], Drops = [.. drops] };
    }

    private static LootDropDefinition Drop(string code, double avg = 1.0, double var = 0.0, string type = "item")
    {
        return new LootDropDefinition { Code = code, Avg = avg, Var = var, Type = type };
    }

    [Fact]
    public void QualifyCode_AddsGameDomainWhenMissing()
    {
        Assert.Equal("game:gear-rusty", LootProfilePlanner.QualifyCode("gear-rusty"));
        Assert.Equal("betterloot:gearpart", LootProfilePlanner.QualifyCode("betterloot:gearpart"));
        Assert.Equal("game:clay-red", LootProfilePlanner.QualifyCode("  clay-red  "));
        Assert.Equal(string.Empty, LootProfilePlanner.QualifyCode("   "));
    }

    [Fact]
    public void BuildAdditions_MatchesEntityAndTierPatterns_AndSkipsMissingItems()
    {
        LootProfileDefinition profile = Profile(
            Entity("game:drifter", Tier("*-surface", Drop("flint", 0.5), Drop("missing-item", 1.0))),
            Entity("game:bowtorn", Tier("*-deep", Drop("game:stick", 2.0))));

        IReadOnlyList<PlannedLootDrop> additions = LootProfilePlanner.BuildAdditions(
            profile,
            entityCode: "game:drifter",
            availableTierKeys: ["*-surface", "*-deep"],
            existingCodes: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            itemExists: code => code != "game:missing-item");

        PlannedLootDrop drop = Assert.Single(additions);
        Assert.Equal("*-surface", drop.TierKey);
        Assert.Equal("game:flint", drop.Code);
        Assert.Equal(0.5, drop.Avg, 3);
    }

    [Fact]
    public void BuildAdditions_DoesNotDuplicateItemsAlreadyPresentInTier()
    {
        LootProfileDefinition profile = Profile(
            Entity("game:drifter", Tier("*", Drop("gear-rusty", 1.0), Drop("flaxfibers", 1.0))));

        IReadOnlyList<PlannedLootDrop> additions = LootProfilePlanner.BuildAdditions(
            profile,
            "game:drifter",
            ["*-surface"],
            new HashSet<string>(["game:gear-rusty"], StringComparer.OrdinalIgnoreCase),
            _ => true);

        Assert.Single(additions);
        Assert.Equal("game:flaxfibers", additions[0].Code);
        Assert.Equal("*-surface", additions[0].TierKey);
    }

    [Fact]
    public void BuildAdditions_IgnoresOtherEntities()
    {
        LootProfileDefinition profile = Profile(
            Entity("game:bowtorn", Tier("*", Drop("flint", 1.0))));

        IReadOnlyList<PlannedLootDrop> additions = LootProfilePlanner.BuildAdditions(
            profile,
            "game:drifter",
            ["*-surface"],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            _ => true);

        Assert.Empty(additions);
    }

    [Fact]
    public void BuildAdditions_KeepsDropModifierAndType()
    {
        LootProfileDefinition profile = Profile(
            Entity("*", Tier("*", new LootDropDefinition
            {
                Code = "metal-scraps",
                Type = "block",
                Avg = 0.2,
                Var = 0.1,
                DropModByStat = "rustyGearDropRate"
            })));

        PlannedLootDrop drop = Assert.Single(LootProfilePlanner.BuildAdditions(
            profile,
            "game:shiver",
            ["*-tainted"],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            _ => true));

        Assert.Equal("block", drop.Type);
        Assert.Equal("game:metal-scraps", drop.Code);
        Assert.Equal("rustyGearDropRate", drop.DropModByStat);
        Assert.Equal(0.1, drop.Var, 3);
    }
}
