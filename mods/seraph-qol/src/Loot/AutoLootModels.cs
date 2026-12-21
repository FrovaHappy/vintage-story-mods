using SeraphQoL.Inventory;

namespace SeraphQoL.Loot;

public enum AutoLootReason
{
    Ready,
    Disabled,
    OutOfRange,
    SneakRequired,
    PlayerCorpse,
    Empty,
    Filtered,
    Failed,
    Completed,
    Partial,
    NoDestination,
    NotOpened,
    NotHarvested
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
/// Planner decision and actual transfers, including partial moves.
/// </summary>
internal sealed class AutoLootAttempt
{
    public AutoLootReason Reason { get; set; } = AutoLootReason.Failed;
    public List<AutoLootedStack> Looted { get; } = [];

    public void Finish(bool leftovers)
    {
        Reason = !leftovers ? AutoLootReason.Completed
            : Looted.Count > 0 ? AutoLootReason.Partial : AutoLootReason.NoDestination;
    }
}

/// <summary>
/// One stack that was actually moved from a harvestable inventory into the player.
/// </summary>
public readonly record struct AutoLootedStack(ItemIdentity Item, int Quantity);
