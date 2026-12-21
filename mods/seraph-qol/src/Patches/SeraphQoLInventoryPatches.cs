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

    [HarmonyTranspiler]
    [HarmonyPatch(typeof(EntityBehaviorHarvestable), nameof(EntityBehaviorHarvestable.OnInteract))]
    public static IEnumerable<CodeInstruction> TranspileHarvestable(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
    {
        var code = instructions.ToList();
        // Keep vanilla reach checks and inventory registration. Skip only the dialog block.
        var open = typeof(IPlayerInventoryManager).GetMethod(nameof(IPlayerInventoryManager.OpenInventory));
        int index = code.FindIndex(i => i.opcode == OpCodes.Callvirt && Equals(i.operand, open));
        if (index < 0 || index + 2 >= code.Count || code[index + 1].opcode != OpCodes.Pop ||
            code[^1].opcode != OpCodes.Ret || code.Count(i => Equals(i.operand, open)) != 1 ||
            !code.Skip(index + 2).Any(i => i.operand is ConstructorInfo c && c.DeclaringType == typeof(GuiDialogCreatureContents)))
            return code;

        var end = generator.DefineLabel();
        code[^1].labels.Add(end);
        code.InsertRange(index + 2, [
            new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_1),
            new CodeInstruction(OpCodes.Ldarg_2), new CodeInstruction(OpCodes.Ldarg_3),
            new CodeInstruction(OpCodes.Ldarg_S, (byte)4),
            new CodeInstruction(OpCodes.Call, typeof(SeraphQoLCommonPatches).GetMethod(nameof(OnHarvestOpened))),
            new CodeInstruction(OpCodes.Brtrue, end)
        ]);
        return code;
    }

    public static bool OnHarvestOpened(EntityBehaviorHarvestable behavior, EntityAgent actor, ItemSlot slot,
        Vec3d hit, EnumInteractMode mode)
    {
        if (mode != EnumInteractMode.Interact) return false;
        try
        {
            if (behavior.entity.World.Side == EnumAppSide.Client)
                return PatchBindings.Client?.ShouldSuppressCreatureContents(behavior, actor, slot, hit) == true;
            if (actor is EntityPlayer { Player: IServerPlayer player })
                PatchBindings.Server?.TryAutoLootHarvestable(behavior, player);
        }
        catch (Exception ex)
        {
            behavior.entity.World.Logger.Warning("[SeraphQoL] AutoLoot opening failed: {0}", ex.Message);
        }
        return false;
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
