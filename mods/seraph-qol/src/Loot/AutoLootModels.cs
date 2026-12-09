using SeraphQoL.Inventory;

namespace SeraphQoL.Loot;

public enum AutoLootReason
{
    Ready,
    Disabled,
    OutOfRange,
    SneakRequired,
    PlayerCorpse,
    Empty
}

/// <summary>
/// Snapshot of a harvestable inventory slot used by the pure auto-loot planner.
/// </summary>
public sealed record AutoLootSourceSlot(int SlotIndex, string? ItemCode, int StackSize);

public sealed record AutoLootOptions(
    bool Enabled,
    bool RequireSneak,
    bool SkipPlayerCorpses,
    double MaxDistance,
    IReadOnlySet<string> Blacklist);

public sealed record AutoLootPlan(bool ShouldLoot, IReadOnlyList<int> SlotIndices, AutoLootReason Reason)
{
    public static AutoLootPlan None(AutoLootReason reason) => new(false, Array.Empty<int>(), reason);
}

/// <summary>
/// Outcome of one auto-loot attempt. <see cref="Applied"/> is true when the planner
/// allowed looting, so the client may have suppressed the carcass dialog.
/// </summary>
public readonly record struct AutoLootAttempt(bool Applied, IReadOnlyList<AutoLootedStack> Looted);

/// <summary>
/// One stack that was actually moved from a harvestable inventory into the player.
/// </summary>
public readonly record struct AutoLootedStack(ItemIdentity Item, int Quantity);
