using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using SeraphQoL.Backpacks;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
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
    [HarmonyPostfix]
    [HarmonyPatch(typeof(ItemKnife), nameof(ItemKnife.OnHeldInteractStart))]
    public static void TraceOnHeldInteractStart(EntityAgent byEntity, EntitySelection? entitySel, EnumHandHandling handling)
    {
        if (entitySel?.Entity != null) TraceKnife(byEntity, entitySel, "start", 0, handling);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ItemKnife), nameof(ItemKnife.OnHeldInteractCancel))]
    public static void TraceOnHeldInteractCancel(EntityAgent byEntity, EntitySelection? entitySel, float secondsUsed,
        EnumItemUseCancelReason cancelReason) => TraceKnife(byEntity, entitySel, "cancel", secondsUsed, cancelReason);

    [HarmonyPostfix]
    [HarmonyPatch(typeof(ItemKnife), nameof(ItemKnife.OnHeldInteractStop))]
    public static void TraceOnHeldInteractStop(EntityAgent byEntity, EntitySelection? entitySel, float secondsUsed) =>
        TraceKnife(byEntity, entitySel, "stop", secondsUsed, "-");

    private static void TraceKnife(EntityAgent actor, EntitySelection? selection, string phase, float seconds, object detail)
    {
        if (PatchBindings.ForSide(actor.World.Side) is not SeraphQoLModSystem mod || !mod.Diagnostics.Enabled) return;
        var target = selection?.Entity;
        var harvest = target?.GetBehavior<EntityBehaviorHarvestable>();
        mod.Diagnostics.Log("AutoLoot", "knife={0} side={1} actor={2} entity={3} code={4} seconds={5:F3} detail={6} shift={7} alive={8} harvested={9} enabled={10}",
            phase, actor.World.Side, actor.EntityId, target?.EntityId ?? 0, target?.Code?.ToString() ?? "-",
            seconds, detail, actor.Controls.ShiftKey, target?.Alive.ToString() ?? "-", harvest?.IsHarvested.ToString() ?? "-",
            mod.SharedState.Policy.AutoLoot.Enabled);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.SetHarvested))]
    public static void TraceSetHarvested(EntityBehaviorHarvestable __instance)
    {
        var target = __instance.entity;
        if (PatchBindings.ForSide(target.World.Side) is not SeraphQoLModSystem mod || !mod.Diagnostics.Enabled) return;
        mod.Diagnostics.Log("AutoLoot", "cut side={0} entity={1} harvested={2} generated={3} empty={4}",
            target.World.Side, target.EntityId, __instance.IsHarvested, __instance.DropsGenerated,
            __instance.Inventory?.Empty.ToString() ?? "-");
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(InventoryBase), nameof(InventoryBase.GetSuitability))]
    public static void PostfixGetSuitability(ItemSlot targetSlot, ref float __result)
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

        var mod = PatchBindings.ForSide(world.Side);
        if (mod == null) return;

        int targetSlots = __instance.GetQuantitySlots(bagstack);
        mod.OnHeldBagGetOrCreateSlots(bagstack, targetSlots, parentinv, world);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.OnInteract))]
    public static bool PrefixHarvestableInteract(EntityBehaviorHarvestable __instance, EntityAgent byEntity,
        ItemSlot itemslot, Vec3d hitPosition, EnumInteractMode mode)
    {
        if (__instance.entity?.World?.Side != EnumAppSide.Client) return true;
        return mode != EnumInteractMode.Interact ||
            PatchBindings.Client?.ShouldSuppressCreatureContents(__instance, byEntity, itemslot, hitPosition) != true;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.OnInteract))]
    public static void PostfixHarvestableInteract(EntityBehaviorHarvestable __instance, EntityAgent byEntity, EnumInteractMode mode)
    {
        if (mode != EnumInteractMode.Interact || __instance.entity?.World?.Side != EnumAppSide.Server) return;
        if (byEntity is not EntityPlayer playerEntity) return;
        if (playerEntity.Player is not IServerPlayer serverPlayer) return;

        PatchBindings.Server?.TryAutoLootHarvestable(__instance, serverPlayer);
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

        var mod = PatchBindings.ForSide(world.Side);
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
            PatchBindings.Client?.OnBloomeryInteract(blockSel.Position);
        }

        return false;
    }
}

/// <summary>
/// Parches Harmony de interfaz cliente.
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
        var mod = PatchBindings.Client;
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
        PatchBindings.Client?.OnRenderSlotItemBefore(renderer, slot, posX, posY, size);
        renderer.RenderItemstackToGui(slot, posX, posY, posZ, size, color, dt, shading, rotate, showStackSize);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogInventory), "ComposeSurvivalInvDialog")]
    public static void PostfixComposeSurvivalInvDialog(GuiDialogInventory __instance)
    {
        if (PatchBindings.Client is not { } client) return;
        if (SurvivalInvComposerField?.GetValue(__instance) is not GuiComposer composer) return;
        client.OnSurvivalInventoryComposed(composer);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogInventory), "CloseIconPressed")]
    public static void PostfixInventoryClosed()
    {
        PatchBindings.Client?.OnInventoryDialogClosed();
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityInventory), nameof(GuiDialogBlockEntityInventory.OnGuiOpened))]
    public static void PostfixContainerOpened(GuiDialogBlockEntityInventory __instance)
    {
        if (PatchBindings.Client is not { } client || __instance.SingleComposer == null) return;
        if (DialogCapiField?.GetValue(__instance) is not ICoreClientAPI) return;
        client.OnContainerOpened(__instance.SingleComposer, __instance.Inventory);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiElementItemSlotGridBase), nameof(GuiElementItemSlotGridBase.RenderInteractiveElements))]
    public static void PostfixRenderSlotGrid(GuiElementItemSlotGridBase __instance)
    {
        if (PatchBindings.Client is not { } client) return;
        if (SlotGridInventoryField?.GetValue(__instance) is not IInventory inventory) return;
        client.OnRenderSlotGrid(__instance, inventory);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiElementItemSlotGridBase), "SlotClick")]
    public static bool PrefixSlotClick(GuiElementItemSlotGridBase __instance, int slotId)
    {
        if (PatchBindings.Client is not { } client) return true;
        if (SlotGridApiField?.GetValue(__instance) is not ICoreClientAPI capi) return true;
        if (SlotGridInventoryField?.GetValue(__instance) is not IInventory inventory) return true;

        return !client.TryHandleSpecialSlotClick(capi, inventory, slotId);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(GuiDialogToolMode), "OnKeyCombinationToggle")]
    public static bool PrefixToolModeToggle(ref bool __result)
    {
        if (PatchBindings.Client is not { } client) return true;
        if (!client.TryToggleRadialToolModeMenu(out bool handledResult))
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
        PatchBindings.Client?.OnWaypointLayerRebuilt(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityFirepit), nameof(GuiDialogBlockEntityFirepit.OnGuiOpened))]
    public static void PostfixFirepitOpened(GuiDialogBlockEntityFirepit __instance)
    {
        PatchBindings.Client?.OnFirepitGuiOpened(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityFirepit), nameof(GuiDialogBlockEntityFirepit.OnGuiClosed))]
    public static void PostfixFirepitClosed(GuiDialogBlockEntityFirepit __instance)
    {
        PatchBindings.Client?.OnFirepitGuiClosed(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(GuiDialogBlockEntityFirepit), "OnInventorySlotModified")]
    public static void PostfixFirepitSlotModified(GuiDialogBlockEntityFirepit __instance)
    {
        PatchBindings.Client?.OnFirepitSlotModified(__instance);
    }
}
