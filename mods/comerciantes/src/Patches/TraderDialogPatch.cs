using System.Text;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace Comerciantes;

/// <summary>
/// Parches Harmony sobre EntityTradingHumanoid.TryOpenTradeDialog y tooltip opcional en inventario.
/// Delegan inmediatamente en TraderEntityInterop y ComerciantesModSystem.
/// </summary>
[HarmonyPatch]
public static class TraderDialogPatch
{
    [HarmonyPrefix]
    [HarmonyPatch(typeof(EntityTradingHumanoid), "TryOpenTradeDialog")]
    public static bool PrefixTryOpenTradeDialog(EntityTradingHumanoid __instance)
    {
        if (__instance.Api.Side == EnumAppSide.Client)
        {
            var client = __instance.Api.ModLoader.GetModSystem<ComerciantesModSystem>();
            if (client?.CanUseCustomTraderDialog == true)
            {
                TraderEntityInterop.ClearInteractingPlayer(__instance, null);
                client.RequestOpenTrader(__instance.EntityId);
                return false;
            }

            // No custom channel handshake: keep the native trader dialog usable.
            return true;
        }

        TraderEntityInterop.ClearInteractingPlayer(__instance, null);
        // Anula la apertura del GuiDialogTrader nativo en servidor cuando el mod esta activo.
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(CollectibleObject), nameof(CollectibleObject.GetHeldItemInfo))]
    public static void PostfixGetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world)
    {
        if (world.Side != EnumAppSide.Client) return;
        world.Api.ModLoader.GetModSystem<ComerciantesModSystem>()?.AppendInventoryValuationTooltip(inSlot, dsc, world);
    }
}
