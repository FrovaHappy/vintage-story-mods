using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using SeraphQoL.Backpacks;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.Client.NoObf;
using Vintagestory.GameContent;

namespace SeraphQoL.Patches;

/// <summary>
/// Parches Harmony ligeros compartidos en ambos lados (servidor y cliente).
/// </summary>
[HarmonyPatch]
public static class SeraphQoLCommonPatches
{
    public static SeraphQoLModSystem? ServerInstance { get; set; }
    public static SeraphQoLModSystem? ClientInstance { get; set; }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(InventoryBase), nameof(InventoryBase.GetSuitability))]
    public static void PostfixGetSuitability(ItemSlot sourceSlot, ItemSlot targetSlot, ref float __result)
    {
        if (__result <= 0f) return;
        if (SlotProtectionPolicy.IsRestrictedWildcardSlot(targetSlot))
        {
            __result = 0f;
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(CollectibleBehaviorHeldBag), nameof(CollectibleBehaviorHeldBag.GetOrCreateSlots))]
    public static void PrefixGetOrCreateSlots(
        CollectibleBehaviorHeldBag __instance,
        ItemStack bagstack,
        InventoryBase parentinv,
        IWorldAccessor world)
    {
        if (bagstack == null || world == null) return;

        SeraphQoLModSystem? mod = world.Side == EnumAppSide.Server
            ? ServerInstance
            : (ClientInstance ?? ServerInstance);
        if (mod == null) return;

        int targetSlots = __instance.GetQuantitySlots(bagstack);
        mod.OnHeldBagGetOrCreateSlots(bagstack, targetSlots, parentinv, world);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.OnInteract))]
    public static bool PrefixHarvestableInteract(EntityBehaviorHarvestable __instance, EntityAgent byEntity)
    {
        if (__instance.entity?.World?.Side != EnumAppSide.Client) return true;
        return ClientInstance?.ShouldSuppressCreatureContents(__instance, byEntity) != true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.OnInteract))]
    public static void PostfixHarvestableInteract(EntityBehaviorHarvestable __instance, EntityAgent byEntity)
    {
        if (__instance.entity?.World?.Side != EnumAppSide.Server) return;
        if (byEntity is not EntityPlayer playerEntity) return;
        if (playerEntity.Player is not IServerPlayer serverPlayer) return;

        ServerInstance?.TryAutoLootHarvestable(__instance, serverPlayer);
    }

    /// <summary>
    /// Abre el diálogo del bajo horno con clic derecho. La colocación de chimenea, el gesto de
    /// encendido (Shift) y la carga rápida vanilla (Ctrl) siguen pasando por el bloque original.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockBloomery), nameof(BlockBloomery.OnBlockInteractStart))]
    public static bool PrefixBloomeryInteract(
        IWorldAccessor world,
        IPlayer byPlayer,
        BlockSelection blockSel,
        ref bool __result)
    {
        if (world == null || byPlayer == null || blockSel == null) return true;

        SeraphQoLModSystem? mod = world.Side == EnumAppSide.Server
            ? ServerInstance
            : (ClientInstance ?? ServerInstance);
        if (mod == null || !mod.SharedState.Policy.Inventory.BloomeryCalculatorEnabled) return true;

        ItemStack? held = byPlayer.InventoryManager?.ActiveHotbarSlot?.Itemstack;
        if (held?.Class == EnumItemClass.Block
            && held.Collectible?.Code?.PathStartsWith("bloomerychimney") == true)
        {
            return true;
        }

        if (byPlayer.Entity?.Controls is not { } controls) return true;
        if (controls.ShiftKey || controls.CtrlKey) return true;

        __result = true;
        if (world.Side == EnumAppSide.Client)
        {
            ClientInstance?.OnBloomeryInteract(blockSel.Position);
        }

        return false;
    }
}

/// <summary>
/// Parches Harmony ligeros de interfaz cliente que delegan inmediatamente en SeraphQoLModSystem.
/// </summary>
[HarmonyPatch]
public static class SeraphQoLClientPatches
{
    private static readonly FieldInfo? SlotGridInventoryField =
        AccessTools.Field(typeof(GuiElementItemSlotGridBase), "inventory");

    private static readonly FieldInfo? SlotGridApiField =
        AccessTools.Field(typeof(GuiElement), "api");

    private static readonly FieldInfo? SurvivalInvComposerField =
        AccessTools.Field(typeof(GuiDialogInventory), "survivalInvDialog");

    private static readonly FieldInfo? DialogCapiField =
        AccessTools.Field(typeof(GuiDialog), "capi");

    private static readonly MethodInfo? TargetRenderItemstackMethod = AccessTools.Method(
        typeof(IRenderAPI),
        nameof(IRenderAPI.RenderItemstackToGui),
        [typeof(ItemSlot), typeof(double), typeof(double), typeof(double), typeof(float), typeof(int), typeof(float), typeof(bool), typeof(bool), typeof(bool)]);

    private static readonly MethodInfo? HookRenderItemstackMethod = AccessTools.Method(
        typeof(SeraphQoLClientPatches),
        nameof(RenderItemstackWithIndicator));

    public static SeraphQoLModSystem? ClientInstance { get; set; }

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(GuiElementItemSlotGridBase), nameof(GuiElementItemSlotGridBase.RenderInteractiveElements))]
    public static IEnumerable<CodeInstruction> TranspileRenderSlotGrid(IEnumerable<CodeInstruction> instructions)
    {
        foreach (CodeInstruction inst in instructions)
        {
            if (inst.opcode == OpCodes.Callvirt && TargetRenderItemstackMethod != null && inst.Calls(TargetRenderItemstackMethod) && HookRenderItemstackMethod != null)
            {
                yield return new CodeInstruction(OpCodes.Call, HookRenderItemstackMethod)
                {
                    labels = inst.labels,
                    blocks = inst.blocks
                };
                continue;
            }

            yield return inst;
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiElementItemSlotGridBase), "ComposeSlotOverlays")]
    public static bool PrefixComposeSlotOverlays(GuiElementItemSlotGridBase __instance, ItemSlot slot, int slotIndex, ref bool __result)
    {
        SeraphQoLModSystem? mod = ClientInstance;
        if (mod == null || slot?.Itemstack?.Collectible == null) return true;

        SeraphQoLClientConfig cfg = mod.ClientConfig;
        if (!cfg.EnableSlotIndicators || !cfg.ShowSlotDurabilityIndicator) return true;
        if (!slot.Itemstack.Collectible.ShouldDisplayItemDamage(slot.Itemstack)) return true;

        // El relleno de fondo reemplaza la barra de durabilidad nativa
        LoadedTexture[]? textures = __instance.slotQuantityTextures;
        if (textures != null && slotIndex >= 0 && slotIndex < textures.Length)
        {
            textures[slotIndex]?.Dispose();
        }

        __result = true;
        return false;
    }

    public static void RenderItemstackWithIndicator(
        IRenderAPI renderer,
        ItemSlot slot,
        double posX,
        double posY,
        double posZ,
        float size,
        int color,
        float dt,
        bool shading,
        bool rotate,
        bool showStackSize)
    {
        ClientInstance?.OnRenderSlotItemBefore(renderer, slot, posX, posY, size);
        renderer.RenderItemstackToGui(slot, posX, posY, posZ, size, color, dt, shading, rotate, showStackSize);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogInventory), "ComposeSurvivalInvDialog")]
    public static void PostfixComposeSurvivalInvDialog(GuiDialogInventory __instance)
    {
        if (ClientInstance == null) return;
        if (SurvivalInvComposerField?.GetValue(__instance) is not GuiComposer composer) return;
        ClientInstance.OnSurvivalInventoryComposed(composer);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogInventory), "CloseIconPressed")]
    public static void PostfixInventoryClosed()
    {
        ClientInstance?.OnInventoryDialogClosed();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityInventory), nameof(GuiDialogBlockEntityInventory.OnGuiOpened))]
    public static void PostfixContainerOpened(GuiDialogBlockEntityInventory __instance)
    {
        if (ClientInstance == null || __instance.SingleComposer == null) return;
        if (DialogCapiField?.GetValue(__instance) is not ICoreClientAPI) return;
        ClientInstance.OnContainerOpened(__instance.SingleComposer, __instance.Inventory);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiElementItemSlotGridBase), nameof(GuiElementItemSlotGridBase.RenderInteractiveElements))]
    public static void PostfixRenderSlotGrid(GuiElementItemSlotGridBase __instance)
    {
        if (ClientInstance == null) return;
        if (SlotGridInventoryField?.GetValue(__instance) is not IInventory inventory) return;
        ClientInstance.OnRenderSlotGrid(__instance, inventory);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiElementItemSlotGridBase), "SlotClick")]
    public static bool PrefixSlotClick(GuiElementItemSlotGridBase __instance, int slotId)
    {
        if (ClientInstance == null) return true;
        if (SlotGridApiField?.GetValue(__instance) is not ICoreClientAPI capi) return true;
        if (SlotGridInventoryField?.GetValue(__instance) is not IInventory inventory) return true;

        return !ClientInstance.TryHandleSpecialSlotClick(capi, inventory, slotId);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiDialogToolMode), "OnKeyCombinationToggle")]
    public static bool PrefixToolModeToggle(GuiDialogToolMode __instance, ref bool __result)
    {
        if (ClientInstance == null) return true;
        if (!ClientInstance.TryToggleRadialToolModeMenu(out bool handledResult))
        {
            return true;
        }

        __result = handledResult;
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(WaypointMapLayer), "RebuildMapComponents")]
    public static void PostfixRebuildMapComponents(WaypointMapLayer __instance)
    {
        ClientInstance?.OnWaypointLayerRebuilt(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityFirepit), nameof(GuiDialogBlockEntityFirepit.OnGuiOpened))]
    public static void PostfixFirepitOpened(GuiDialogBlockEntityFirepit __instance)
    {
        ClientInstance?.OnFirepitGuiOpened(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityFirepit), nameof(GuiDialogBlockEntityFirepit.OnGuiClosed))]
    public static void PostfixFirepitClosed(GuiDialogBlockEntityFirepit __instance)
    {
        ClientInstance?.OnFirepitGuiClosed(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityFirepit), "OnInventorySlotModified")]
    public static void PostfixFirepitSlotModified(GuiDialogBlockEntityFirepit __instance)
    {
        ClientInstance?.OnFirepitSlotModified(__instance);
    }
}
