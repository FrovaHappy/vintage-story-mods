using HarmonyLib;
using SeraphQoL.Client;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Common;
using Vintagestory.Client.NoObf;

namespace SeraphQoL.Patches;

/// <summary>
/// Records real player drops (Q, drop stack, drop from GUI, etc.) at the exact moment the
/// vanilla inventory manager performs them. This direct observation is the one authoritative
/// single-leg source: it may emit a Drop event without a counterpart observation.
/// </summary>
[HarmonyPatch]
public static class SeraphQoLItemActivityPatches
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(ClientPlayerInventoryManager), nameof(ClientPlayerInventoryManager.DropItem))]
    public static void PrefixDropItem(ItemSlot slot, bool fullStack, out DropCapture __state)
    {
        ItemStack? stack = slot?.Itemstack;
        if (stack == null || stack.StackSize <= 0)
        {
            __state = default;
            return;
        }

        int quantity = fullStack ? stack.StackSize : 1;
        ItemKey item = ItemIdentityResolver.ToItemKey(stack);
        var inventory = slot?.Inventory;
        ItemEndpoint source = ItemTrackingMonitor.EndpointFor(
            inventory?.ClassName,
            inventory?.InventoryID ?? inventory?.ClassName,
            slotId: null,
            ownerId: null);
        __state = new DropCapture(true, item, quantity, source);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ClientPlayerInventoryManager), nameof(ClientPlayerInventoryManager.DropItem))]
    public static void PostfixDropItem(bool __result, DropCapture __state)
    {
        if (!__result || !__state.Valid) return;

        SeraphQoLClientPatches.ClientInstance?.RecordPlayerDrop(__state.Item, __state.Quantity, __state.Source);
    }

    public readonly struct DropCapture
    {
        public DropCapture(bool valid, ItemKey item, int quantity, ItemEndpoint source)
        {
            Valid = valid;
            Item = item;
            Quantity = quantity;
            Source = source;
        }

        public bool Valid { get; }
        public ItemKey Item { get; }
        public int Quantity { get; }
        public ItemEndpoint Source { get; }
    }
}
