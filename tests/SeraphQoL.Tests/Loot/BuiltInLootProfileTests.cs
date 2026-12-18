using SeraphQoL.Loot;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BuiltInLootProfileTests
{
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
