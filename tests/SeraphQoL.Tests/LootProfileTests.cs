using SeraphQoL.Loot;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class LootProfileTests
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

    [Fact]
    public void Loader_ParsesValidJson()
    {
        const string json = """
        {
          "id": "sample",
          "entities": [
            {
              "entityPatterns": ["game:drifter"],
              "tiers": [
                {
                  "tierPatterns": ["*-surface"],
                  "drops": [
                    { "code": "flint", "avg": 0.5, "var": 0.0 }
                  ]
                }
              ]
            }
          ]
        }
        """;

        LootProfileDefinition? profile = LootProfileLoader.Parse(json);

        Assert.NotNull(profile);
        Assert.Equal("sample", profile!.Id);
        LootEntityRule rule = Assert.Single(profile.Entities);
        Assert.Equal("game:drifter", Assert.Single(rule.EntityPatterns));
        Assert.Equal("flint", Assert.Single(rule.Tiers[0].Drops).Code);
    }

    [Fact]
    public void Loader_ReturnsNullForInvalidOrEmptyJson()
    {
        Assert.Null(LootProfileLoader.Parse("not-json"));
        Assert.Null(LootProfileLoader.Parse("{}"));
        Assert.Null(LootProfileLoader.Parse(string.Empty));
        Assert.Null(LootProfileLoader.Parse("""{"id":"x","entities":null}"""));
    }

    [Theory]
    [InlineData("betterloot-inspired")]
    [InlineData("low-tier-resources")]
    [InlineData("high-tier-resources")]
    public void BuiltInProfileAssets_ParseAndUseOnlyQualifiedGameCodes(string profileId)
    {
        LootProfileDefinition profile = LoadBuiltIn(profileId);

        Assert.Equal(profileId, profile.Id);
        Assert.NotEmpty(profile.Entities);

        foreach (LootEntityRule entity in profile.Entities)
        {
            Assert.NotEmpty(entity.EntityPatterns);
            Assert.NotEmpty(entity.Tiers);

            foreach (LootTierRule tier in entity.Tiers)
            {
                Assert.NotEmpty(tier.TierPatterns);
                Assert.NotEmpty(tier.Drops);
            }
        }

        foreach (LootDropDefinition drop in profile.Entities.SelectMany(e => e.Tiers).SelectMany(t => t.Drops))
        {
            Assert.StartsWith("game:", LootProfilePlanner.QualifyCode(drop.Code));
        }
    }

    [Fact]
    public void LowTierProfile_OnlyTargetsLowTierKeys()
    {
        LootProfileDefinition profile = LoadBuiltIn("low-tier-resources");
        string[] allowed = ["*-normal", "*-surface"];

        foreach (string pattern in profile.Entities.SelectMany(e => e.Tiers).SelectMany(t => t.TierPatterns))
        {
            Assert.Contains(pattern, allowed);
        }
    }

    [Fact]
    public void HighTierProfile_OnlyTargetsHighTierKeys()
    {
        LootProfileDefinition profile = LoadBuiltIn("high-tier-resources");
        string[] lowTierPatterns = ["*-normal", "*-surface", "*-bronze"];

        foreach (string pattern in profile.Entities.SelectMany(e => e.Tiers).SelectMany(t => t.TierPatterns))
        {
            Assert.DoesNotContain(pattern, lowTierPatterns);
        }
    }

    [Fact]
    public void LowTierProfile_AddsDropsForLowTierButNotHighTier()
    {
        LootProfileDefinition profile = LoadBuiltIn("low-tier-resources");

        IReadOnlyList<PlannedLootDrop> low = LootProfilePlanner.BuildAdditions(
            profile,
            "game:drifter",
            ["*-normal"],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            _ => true);

        IReadOnlyList<PlannedLootDrop> high = LootProfilePlanner.BuildAdditions(
            profile,
            "game:drifter",
            ["*-nightmare"],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            _ => true);

        Assert.NotEmpty(low);
        Assert.Empty(high);
    }

    [Fact]
    public void HighTierProfile_AddsDropsForHighTierButNotLowTier()
    {
        LootProfileDefinition profile = LoadBuiltIn("high-tier-resources");

        IReadOnlyList<PlannedLootDrop> high = LootProfilePlanner.BuildAdditions(
            profile,
            "game:drifter",
            ["*-nightmare"],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            _ => true);

        IReadOnlyList<PlannedLootDrop> low = LootProfilePlanner.BuildAdditions(
            profile,
            "game:drifter",
            ["*-normal"],
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            _ => true);

        Assert.Contains(high, drop => drop.Code == "game:metalbit-iron");
        Assert.Empty(low);
    }

    [Fact]
    public void Parse_ToleratesNullEntriesAndInvalidJson()
    {
        const string json = """
            {
              "id": "robust-profile",
              "entities": [
                null,
                {
                  "entityPatterns": ["game:drifter"],
                  "tiers": [
                    null,
                    {
                      "tierPatterns": ["*"],
                      "drops": [
                        null,
                        { "code": "game:flint", "avg": 1.0 },
                        { "code": "  ", "avg": 99.0 }
                      ]
                    }
                  ]
                }
              ]
            }
            """;

        LootProfileDefinition? profile = LootProfileLoader.Parse(json);

        Assert.NotNull(profile);
        LootEntityRule entity = Assert.Single(profile!.Entities);
        LootTierRule tier = Assert.Single(entity.Tiers);
        LootDropDefinition drop = Assert.Single(tier.Drops);
        Assert.Equal("game:flint", drop.Code);
        Assert.Null(LootProfileLoader.Parse("{not-json"));
        Assert.Null(LootProfileLoader.Parse("""{"id": "", "entities": []}"""));
    }

    private static LootProfileDefinition LoadBuiltIn(string profileId)
    {
        string profilePath = Path.Combine(GetAssetsDir(), "config", "loot-profiles", $"{profileId}.json");
        Assert.True(File.Exists(profilePath), $"Missing built-in loot profile: {profilePath}");

        LootProfileDefinition? profile = LootProfileLoader.Parse(File.ReadAllText(profilePath));
        Assert.NotNull(profile);
        return profile!;
    }

    private static string GetAssetsDir()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "VintageStoryMods.sln")))
            {
                return Path.Combine(dir.FullName, "mods", "seraph-qol", "assets", "seraphqol");
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate VintageStoryMods.sln from test output directory.");
    }
}
