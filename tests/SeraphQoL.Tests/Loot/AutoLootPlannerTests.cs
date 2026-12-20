using SeraphQoL.Config;
using SeraphQoL.Loot;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AutoLootPlannerTests
{
    private static AutoLootOptions Options(
        bool enabled = true,
        bool requireSneak = false,
        bool skipPlayerCorpses = true,
        double maxDistance = 6.0,
        params string[] blacklist)
    {
        return new AutoLootOptions(
            enabled,
            requireSneak,
            skipPlayerCorpses,
            maxDistance,
            new HashSet<string>(blacklist, StringComparer.OrdinalIgnoreCase));
    }

    private static AutoLootSourceSlot Slot(int index, string? code, int size)
    {
        return new AutoLootSourceSlot(index, code, size);
    }

    [Fact]
    public void FilteredContentsAreNotAnEmptyCorpse()
    {
        var plan = AutoLootPlanner.BuildPlan([Slot(0, "game:gear-rusty", 1)],
            Options(blacklist: ["game:gear-*"]), false, 1, false);
        Assert.False(plan.ShouldLoot);
        Assert.Equal(AutoLootReason.Filtered, plan.Reason);
    }

    [Fact]
    public void BuildPlan_Disabled_ReturnsEmptyPlan()
    {
        AutoLootPlan plan = AutoLootPlanner.BuildPlan(
            [Slot(0, "game:gear-rusty", 1)],
            Options(enabled: false),
            playerSneaking: true,
            distance: 1.0,
            isPlayerCorpse: false);

        Assert.False(plan.ShouldLoot);
        Assert.Empty(plan.SlotIndices);
        Assert.Equal(AutoLootReason.Disabled, plan.Reason);
    }

    [Fact]
    public void BuildPlan_MovesEveryNonEmptyAllowedSlot_PreservingSourceIndices()
    {
        AutoLootSourceSlot[] slots =
        [
            Slot(2, "game:gear-rusty", 1),
            Slot(4, null, 0),
            Slot(5, "game:flaxfibers", 3),
            Slot(7, "game:stick", 0)
        ];

        AutoLootPlan plan = AutoLootPlanner.BuildPlan(
            slots,
            Options(),
            playerSneaking: false,
            distance: 2.0,
            isPlayerCorpse: false);

        Assert.True(plan.ShouldLoot);
        Assert.Equal([2, 5], plan.SlotIndices);
        Assert.Equal(AutoLootReason.Ready, plan.Reason);
    }

    [Fact]
    public void BuildPlan_AppliesBlacklistWithWildcards()
    {
        AutoLootSourceSlot[] slots =
        [
            Slot(0, "game:gear-rusty", 1),
            Slot(1, "game:metalbit-copper", 4),
            Slot(2, "game:flaxfibers", 2)
        ];

        AutoLootPlan plan = AutoLootPlanner.BuildPlan(
            slots,
            Options(blacklist: "game:metalbit-*"),
            playerSneaking: false,
            distance: 1.0,
            isPlayerCorpse: false);

        Assert.True(plan.ShouldLoot);
        Assert.Equal([0, 2], plan.SlotIndices);
    }

    [Fact]
    public void BuildPlan_RequireSneak_BlocksWhenPlayerIsNotSneaking()
    {
        AutoLootSourceSlot[] slots = [Slot(0, "game:gear-rusty", 1)];

        AutoLootPlan standing = AutoLootPlanner.BuildPlan(
            slots,
            Options(requireSneak: true),
            playerSneaking: false,
            distance: 1.0,
            isPlayerCorpse: false);

        Assert.False(standing.ShouldLoot);
        Assert.Equal(AutoLootReason.SneakRequired, standing.Reason);

        AutoLootPlan sneaking = AutoLootPlanner.BuildPlan(
            slots,
            Options(requireSneak: true),
            playerSneaking: true,
            distance: 1.0,
            isPlayerCorpse: false);

        Assert.True(sneaking.ShouldLoot);
    }

    [Fact]
    public void BuildPlan_SkipsPlayerCorpsesOnlyWhenConfigured()
    {
        AutoLootSourceSlot[] slots = [Slot(0, "game:gear-rusty", 1)];

        AutoLootPlan skipped = AutoLootPlanner.BuildPlan(
            slots,
            Options(skipPlayerCorpses: true),
            playerSneaking: false,
            distance: 1.0,
            isPlayerCorpse: true);

        Assert.False(skipped.ShouldLoot);
        Assert.Equal(AutoLootReason.PlayerCorpse, skipped.Reason);

        AutoLootPlan allowed = AutoLootPlanner.BuildPlan(
            slots,
            Options(skipPlayerCorpses: false),
            playerSneaking: false,
            distance: 1.0,
            isPlayerCorpse: true);

        Assert.True(allowed.ShouldLoot);
    }

    [Fact]
    public void BuildPlan_OutOfRange_DoesNotLoot()
    {
        AutoLootSourceSlot[] slots = [Slot(0, "game:gear-rusty", 1)];

        AutoLootPlan plan = AutoLootPlanner.BuildPlan(
            slots,
            Options(maxDistance: 6.0),
            playerSneaking: true,
            distance: 6.1,
            isPlayerCorpse: false);

        Assert.False(plan.ShouldLoot);
        Assert.Equal(AutoLootReason.OutOfRange, plan.Reason);
    }

    [Fact]
    public void BuildPlan_EmptySource_DoesNotLoot()
    {
        AutoLootPlan plan = AutoLootPlanner.BuildPlan(
            [Slot(0, null, 0), Slot(1, "game:gear-rusty", 0)],
            Options(),
            playerSneaking: true,
            distance: 1.0,
            isPlayerCorpse: false);

        Assert.False(plan.ShouldLoot);
        Assert.Equal(AutoLootReason.Empty, plan.Reason);
    }

    [Fact]
    public void FromPolicy_CopiesAutoLootSettingsAndBlacklist()
    {
        var policy = new AutoLootPolicy
        {
            Enabled = true,
            RequireSneak = true,
            SkipPlayerCorpses = false,
            MaxDistance = 9,
            Blacklist = new HashSet<string>(["Game:gear-*"], StringComparer.OrdinalIgnoreCase)
        };

        AutoLootOptions options = AutoLootPlanner.FromPolicy(policy);

        Assert.True(options.Enabled);
        Assert.True(options.RequireSneak);
        Assert.False(options.SkipPlayerCorpses);
        Assert.Equal(9.0, options.MaxDistance);
        Assert.True(options.Blacklist.Contains("game:gear-*"));
    }
}
