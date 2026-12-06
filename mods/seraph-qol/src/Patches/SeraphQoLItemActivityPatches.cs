using HarmonyLib;
using SeraphQoL.Inventory;
using Vintagestory.API.Common;
using Vintagestory.Client.NoObf;

namespace SeraphQoL.Patches;

/// <summary>
/// Records real player drops (Q, drop stack, drop from GUI, etc.) at the exact moment the
/// vanilla inventory manager performs them. This covers the drop half of a quick Q-drop +
/// pickup round trip, which net possession deltas cannot represent because they cancel out.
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
        __state = new DropCapture(true, ItemIdentityResolver.FromItemStack(stack), quantity);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ClientPlayerInventoryManager), nameof(ClientPlayerInventoryManager.DropItem))]
    public static void PostfixDropItem(bool __result, DropCapture __state)
    {
        if (!__result || !__state.Valid) return;

        SeraphQoLClientPatches.ClientInstance?.RecordPlayerDrop(__state.Item, __state.Quantity);
    }

    public readonly struct DropCapture
    {
        public DropCapture(bool valid, ItemIdentity item, int quantity)
        {
            Valid = valid;
            Item = item;
            Quantity = quantity;
        }

        public bool Valid { get; }
        public ItemIdentity Item { get; }
        public int Quantity { get; }
    }
}
