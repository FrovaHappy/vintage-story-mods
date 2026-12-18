using SeraphQoL.Inventory;
using SeraphQoL.Network;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.GameContent;

namespace SeraphQoL.Alloy;

internal readonly record struct CrucibleTransfer(int Source, int Target, int Count);

internal sealed record CrucibleDepositPlan(
    IReadOnlyList<(int SlotIndex, int ExtractCount)> Extractions,
    IReadOnlyList<CrucibleTransfer> Transfers,
    int SlotsUsed);

/// <summary>Simulates cleanup and loading against the current slots without changing any live stacks.</summary>
internal sealed class CrucibleDepositPlanner
{
    private readonly Dictionary<string, Item> _nuggets = new(StringComparer.OrdinalIgnoreCase);

    internal static ItemSlot[] GetCrucibleSlots(InventorySmelting? smelting) =>
        smelting is { HaveCookingContainer: true } && smelting[1]?.Itemstack?.Block is BlockSmeltingContainer
            ? smelting.CookingSlots : [];

    internal CrucibleDepositPlanner(IEnumerable<CollectibleObject> collectibles)
    {
        // Cache the item, not its limit: stack settings can change while the world is open.
        foreach (CollectibleObject collectible in collectibles)
        {
            if (collectible is not Item item || item.Code?.PathStartsWith("nugget-") != true) continue;
            string? metal = item.CombustibleProps?.SmeltedStack?.ResolvedItemstack?.Collectible?.Code?.ToString();
            if (!string.IsNullOrWhiteSpace(metal)) _nuggets.TryAdd(metal, item);
        }
    }

    internal CrucibleDepositPlan? Plan(IWorldAccessor world, AlloyDepositPacket packet,
        ItemSlot[] slots, IReadOnlyList<ItemSlot> sources)
    {
        if (slots.Length == 0 || packet.MetalCodes.Count == 0) return null;
        var limits = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        bool hasTotals = packet.MetalMaxItemsAllowed.Count > 0;
        for (int i = 0; i < packet.MetalCodes.Count; i++)
        {
            string code = packet.MetalCodes[i];
            // Older clients only send a deficit, never an absolute limit.
            int limit = hasTotals ? packet.MetalMaxItemsAllowed[i] : int.MaxValue;
            if (string.IsNullOrWhiteSpace(code) || code.Length > AlloyInteractionGuard.MaxCodeLength
                || limit < 0 || packet.MetalItemsNeeded[i] < 0
                || !limits.TryAdd(code, hasTotals ? AlloyInteractionGuard.ClampMetalAmount(limit) : limit))
            {
                return null;
            }
        }

        var contents = new List<CrucibleSlotItemSnapshot>(slots.Length);
        var layout = new (ItemStack? Stack, int Count)[slots.Length];
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i]?.Itemstack is not { } stack) continue;
            contents.Add(new CrucibleSlotItemSnapshot(i, SmeltedCode(stack), stack.StackSize));
            layout[i] = (stack, stack.StackSize);
        }

        CrucibleCleanupPlan cleanup = CrucibleCleanupPlanner.PlanExtractions(contents, limits);
        foreach ((int index, int count) in cleanup.Extractions)
        {
            if (!slots[index].CanTake()) return null;
            layout[index].Count -= count;
        }

        var transfers = new List<CrucibleTransfer>();
        int unknownMetals = 0;
        for (int i = 0; i < packet.MetalCodes.Count; i++)
        {
            string code = packet.MetalCodes[i];
            int needed = AlloyInteractionGuard.ClampMetalAmount(packet.MetalItemsNeeded[i]);
            int remaining = hasTotals ? limits[code] - cleanup.KeptItemsByMetal.GetValueOrDefault(code) : needed;
            int toMove = Math.Min(needed, remaining);
            ItemSlot? sample = null;
            for (int j = 0; j < sources.Count && toMove > 0; j++)
            {
                ItemSlot source = sources[j];
                if (source.Itemstack is not { Collectible: not null } stack || !source.CanTake()
                    || !string.Equals(SmeltedCode(stack), code, StringComparison.OrdinalIgnoreCase)) continue;

                int count = Math.Min(toMove, source.StackSize);
                if (!Place(source, j, count)) return null;
                sample = source;
                toMove -= count;
                remaining -= count;
            }

            // Reserve room for the full target even when only part of the metal is available.
            if (remaining <= 0) continue;
            sample ??= slots.FirstOrDefault(slot => slot?.Itemstack is { } stack
                && string.Equals(SmeltedCode(stack), code, StringComparison.OrdinalIgnoreCase));
            if (sample == null && _nuggets.TryGetValue(code, out Item? nugget))
                sample = new DummySlot(new ItemStack(nugget));

            // Even a modded metal with no known nugget needs a separate slot.
            if (sample == null) unknownMetals++;
            else if (!Place(sample, -1, remaining)) return null;
        }

        int slotsUsed = layout.Count(slot => slot.Count > 0) + unknownMetals;
        return slotsUsed > slots.Length ? null : new CrucibleDepositPlan(cleanup.Extractions, transfers, slotsUsed);

        string? SmeltedCode(ItemStack stack) =>
            stack.Collectible.GetCombustibleProperties(world, stack, null)?.SmeltedStack?.ResolvedItemstack?.Collectible?.Code?.ToString();

        bool Place(ItemSlot source, int sourceIndex, int count)
        {
            ItemStack stack = source.Itemstack!;
            // Top up compatible stacks first, including stacks planned in a previous pass.
            for (int pass = 0; pass < 2 && count > 0; pass++)
            {
                for (int i = 0; i < slots.Length && count > 0; i++)
                {
                    ref var target = ref layout[i];
                    bool empty = target.Count == 0;
                    if (empty != (pass == 1) || slots[i] == null || !slots[i].CanHold(source)) continue;
                    if (!empty && !target.Stack!.Equals(world, stack, GlobalConstants.IgnoredStackAttributes)) continue;

                    int amount = TransferCapacity.Into(slots[i], stack, target.Count, count);
                    if (amount <= 0) continue;
                    if (empty) target.Stack = stack;
                    target.Count += amount;
                    count -= amount;
                    if (sourceIndex >= 0) transfers.Add(new CrucibleTransfer(sourceIndex, i, amount));
                }
            }
            return count == 0;
        }
    }
}
