using SeraphQoL.Common;
using SeraphQoL.Config;

namespace SeraphQoL.Loot;

/// <summary>
/// Decides which harvestable slots may be auto-looted. Pure domain, no game API.
/// </summary>
public static class AutoLootPlanner
{
    public static AutoLootOptions FromPolicy(EffectiveServerPolicy policy)
    {
        return new AutoLootOptions(
            policy.EnableAutoLoot,
            policy.AutoLootRequireSneak,
            policy.AutoLootSkipPlayerCorpses,
            policy.AutoLootMaxDistance,
            policy.AutoLootBlacklist);
    }

    public static AutoLootPlan BuildPlan(
        IReadOnlyList<AutoLootSourceSlot> slots,
        AutoLootOptions options,
        bool playerSneaking,
        double distance,
        bool isPlayerCorpse)
    {
        if (!options.Enabled) return AutoLootPlan.None(AutoLootReason.Disabled);
        if (isPlayerCorpse && options.SkipPlayerCorpses) return AutoLootPlan.None(AutoLootReason.PlayerCorpse);
        if (options.RequireSneak && !playerSneaking) return AutoLootPlan.None(AutoLootReason.SneakRequired);
        if (distance > options.MaxDistance) return AutoLootPlan.None(AutoLootReason.OutOfRange);

        var indices = new List<int>(slots.Count);
        foreach (AutoLootSourceSlot slot in slots)
        {
            if (slot.StackSize <= 0 || string.IsNullOrWhiteSpace(slot.ItemCode)) continue;
            if (CodePatternMatcher.MatchesAny(slot.ItemCode, options.Blacklist)) continue;
            indices.Add(slot.SlotIndex);
        }

        return indices.Count == 0
            ? AutoLootPlan.None(AutoLootReason.Empty)
            : new AutoLootPlan(true, indices, AutoLootReason.Ready);
    }
}
