using System.Linq;
using System.Text;
using HarmonyLib;
using SeraphQoL.Bloomery;
using SeraphQoL.Policy;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphQoL.Patches;

/// <summary>
/// Parches acotados del bajo horno vanilla. Con el menú activo el inventario del bloque tiene
/// tres casillas de mineral (1, 4 y 5) y una cuarta de combustible (3) que se suma a la vanilla (0).
/// Las reglas de combustible mixto solo aplican con su opción activa y el encendido acelerado con
/// la suya; con las opciones apagadas se conserva el comportamiento vanilla.
/// </summary>
[HarmonyPatch]
public static class BloomeryVanillaPatches
{
    private const string BloomeryInventoryId = "bloomery-1";

    private static readonly int[] BlockOreSlotIndexes =
    {
        BloomeryBlockAccess.OreSlotIndex,
        BloomeryBlockAccess.OreSecondarySlotIndex,
        BloomeryBlockAccess.OreTertiarySlotIndex
    };

    private static InventoryPolicy? GetPolicy()
    {
        SeraphQoLModSystem? mod = SeraphQoLCommonPatches.ServerInstance ?? SeraphQoLCommonPatches.ClientInstance;
        return mod?.SharedState.Policy.Inventory;
    }

    private static bool CalculatorEnabled => GetPolicy() is { BloomeryCalculatorEnabled: true };

    private static bool MixedFuelActive => GetPolicy() is
    {
        BloomeryCalculatorEnabled: true,
        BloomeryMixedFuelEnabled: true
    };

    private static bool FastIgnitionActive => GetPolicy() is
    {
        BloomeryCalculatorEnabled: true,
        BloomeryFastIgnition: true
    };

    private static ItemSlot? GetSlot(InventoryGeneric? inventory, int index) =>
        inventory != null && index >= 0 && index < inventory.Count ? inventory[index] : null;

    private static int TotalFuel(InventoryGeneric inventory)
    {
        int total = GetSlot(inventory, BloomeryBlockAccess.FuelSlotIndex)?.StackSize ?? 0;
        if (MixedFuelActive)
        {
            total += GetSlot(inventory, BloomeryBlockAccess.FuelSecondarySlotIndex)?.StackSize ?? 0;
        }
        return total;
    }

    private static int TotalOre(InventoryGeneric inventory)
    {
        int total = 0;
        foreach (int index in BlockOreSlotIndexes)
        {
            total += GetSlot(inventory, index)?.StackSize ?? 0;
        }
        return total;
    }

    private static ItemStack? FirstOreStack(InventoryGeneric inventory)
    {
        foreach (int index in BlockOreSlotIndexes)
        {
            ItemStack? stack = GetSlot(inventory, index)?.Itemstack;
            if (stack != null && stack.StackSize > 0) return stack;
        }
        return null;
    }

    private static bool StackMatches(IWorldAccessor world, ItemSlot? slot, ItemStack? stack) =>
        stack != null && slot != null && !slot.Empty
        && slot.Itemstack.Equals(world, stack, GlobalConstants.IgnoredStackAttributes);

    private static bool IsEquivalentOre(InventoryGeneric inventory, IWorldAccessor world, ItemStack stack)
    {
        BloomeryMaterial? incoming = BloomeryMaterialClassifier.DescribeOre(stack, world);
        if (incoming == null) return false;

        ItemStack? canonicalStack = FirstOreStack(inventory);
        if (canonicalStack == null) return true;

        BloomeryMaterial? canonical = BloomeryMaterialClassifier.DescribeOre(canonicalStack, world);
        return canonical != null && BloomeryCalculatorLogic.AreEquivalent(canonical, incoming);
    }

    private static int OreRatio(InventoryGeneric inventory, IWorldAccessor world, ItemStack? fallbackStack = null)
    {
        ItemStack? oreStack = FirstOreStack(inventory) ?? fallbackStack;
        return oreStack != null
            ? BloomeryMaterialClassifier.EffectiveRatio(oreStack, world)
            : BloomeryCalculatorLogic.DefaultOreRatio;
    }

    private static ItemSlot? FindOreTarget(InventoryGeneric inventory, IWorldAccessor world, ItemStack stack)
    {
        ItemSlot? firstEmpty = null;
        foreach (int index in BlockOreSlotIndexes)
        {
            ItemSlot? slot = GetSlot(inventory, index);
            if (slot == null) continue;

            if (StackMatches(world, slot, stack)) return slot;
            if (slot.Empty && firstEmpty == null) firstEmpty = slot;
        }
        return firstEmpty;
    }

    private static bool IsOre(CombustibleProperties comb) =>
        comb.SmeltedStack != null && comb.MeltingPoint < 1500 && comb.MeltingPoint >= 1000;

    private static bool IsFuel(CombustibleProperties comb) =>
        comb.BurnTemperature >= 1200 && comb.BurnDuration > 30f;

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlockEntityBloomery), MethodType.Constructor)]
    public static void PostfixConstructor(BlockEntityBloomery __instance)
    {
        if (!CalculatorEnabled) return;

        InventoryGeneric? current = BloomeryBlockAccess.GetInventory(__instance);
        if (current != null && current.Count >= BloomeryBlockAccess.BlockSlotCount) return;

        var expanded = new InventoryGeneric(
            BloomeryBlockAccess.BlockSlotCount,
            BloomeryInventoryId,
            null,
            null);

        if (current != null)
        {
            for (int i = 0; i < Math.Min(current.Count, expanded.Count); i++)
            {
                ItemStack? stack = current[i].Itemstack;
                if (stack != null) expanded[i].Itemstack = stack;
            }
        }

        BloomeryBlockAccess.SetInventory(__instance, expanded);
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.CanAdd))]
    public static bool PrefixCanAdd(
        BlockEntityBloomery __instance,
        ItemStack stack,
        int quantity,
        ref bool __result)
    {
        if (!CalculatorEnabled) return true;

        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(__instance);
        if (inventory == null || __instance.Api?.World is not { } world) return true;

        ItemSlot? outputSlot = GetSlot(inventory, BloomeryBlockAccess.OutputSlotIndex);
        if (outputSlot == null) return true;

        if (__instance.IsBurning || outputSlot.StackSize > 0)
        {
            __result = false;
            return false;
        }

        CombustibleProperties? comb = stack?.Collectible?.GetCombustibleProperties(world, stack, null);
        if (comb == null)
        {
            __result = false;
            return false;
        }

        int multiplier = BloomeryInteractionGuard.ClampMultiplier(GetPolicy()!.BloomeryCapacityMultiplier);
        int fuelCapacity = BloomeryCalculatorLogic.FuelCapacity(multiplier);

        if (IsOre(comb))
        {
            int oreCapacity = BloomeryCalculatorLogic.OreCapacity(
                OreRatio(inventory, world, stack),
                multiplier);
            if (TotalOre(inventory) + quantity > oreCapacity)
            {
                __result = false;
                return false;
            }

            if (!IsEquivalentOre(inventory, world, stack!))
            {
                __result = false;
                return false;
            }

            __result = FindOreTarget(inventory, world, stack!) != null;
            return false;
        }

        if (IsFuel(comb))
        {
            if (TotalFuel(inventory) + quantity > fuelCapacity)
            {
                __result = false;
                return false;
            }

            ItemSlot? fuelPrimary = GetSlot(inventory, BloomeryBlockAccess.FuelSlotIndex);
            ItemSlot? fuelSecondary = MixedFuelActive
                ? GetSlot(inventory, BloomeryBlockAccess.FuelSecondarySlotIndex)
                : null;
            bool canPlace = (fuelPrimary != null
                    && (fuelPrimary.Empty || StackMatches(world, fuelPrimary, stack)))
                || (fuelSecondary != null
                    && (fuelSecondary.Empty || StackMatches(world, fuelSecondary, stack)));
            __result = canPlace;
            return false;
        }

        __result = false;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.TryAdd))]
    public static bool PrefixTryAdd(
        BlockEntityBloomery __instance,
        IPlayer byPlayer,
        int quantity,
        ref bool __result)
    {
        if (!CalculatorEnabled) return true;

        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(__instance);
        if (inventory == null || __instance.Api?.World is not { } world) return true;

        ItemSlot? outputSlot = GetSlot(inventory, BloomeryBlockAccess.OutputSlotIndex);
        if (outputSlot == null) return true;

        ItemSlot active = byPlayer.InventoryManager.ActiveHotbarSlot;
        if (__instance.IsBurning || outputSlot.StackSize > 0 || active.Itemstack == null)
        {
            __result = false;
            return false;
        }

        ItemStack heldStack = active.Itemstack;
        CombustibleProperties? comb = heldStack.Collectible.GetCombustibleProperties(world, heldStack, null);
        if (comb == null)
        {
            __result = true;
            return false;
        }

        int multiplier = BloomeryInteractionGuard.ClampMultiplier(GetPolicy()!.BloomeryCapacityMultiplier);

        if (IsOre(comb))
        {
            if (!IsEquivalentOre(inventory, world, heldStack))
            {
                __result = false;
                return false;
            }

            int oreCapacity = BloomeryCalculatorLogic.OreCapacity(
                OreRatio(inventory, world, heldStack),
                multiplier);
            int space = Math.Min(oreCapacity - TotalOre(inventory), quantity);
            ItemSlot? target = FindOreTarget(inventory, world, heldStack);
            if (space > 0 && target != null && active.TryPutInto(world, target, space) > 0)
            {
                __instance.MarkDirty(false, null);
                world.PlaySoundAt(__instance.OreSoundLocation, __instance.Pos, 0.0, byPlayer, true, 32f, 1f);
                __result = true;
                return false;
            }

            __result = false;
            return false;
        }

        if (IsFuel(comb))
        {
            int ratio = OreRatio(inventory, world);
            int required = (int)Math.Ceiling(TotalOre(inventory) / (float)ratio);
            int already = TotalFuel(inventory);
            int toAdd = Math.Min(required - already, quantity);
            if (toAdd <= 0)
            {
                __result = false;
                return false;
            }

            ItemSlot? fuelPrimary = GetSlot(inventory, BloomeryBlockAccess.FuelSlotIndex);
            ItemSlot? fuelSecondary = MixedFuelActive
                ? GetSlot(inventory, BloomeryBlockAccess.FuelSecondarySlotIndex)
                : null;
            ItemSlot? target = null;

            if (StackMatches(world, fuelPrimary, heldStack))
            {
                target = fuelPrimary;
            }
            else if (StackMatches(world, fuelSecondary, heldStack))
            {
                target = fuelSecondary;
            }
            else if (fuelPrimary is { Empty: true })
            {
                target = fuelPrimary;
            }
            else if (fuelSecondary is { Empty: true })
            {
                target = fuelSecondary;
            }

            if (target != null && active.TryPutInto(world, target, toAdd) > 0)
            {
                __instance.MarkDirty(false, null);
                world.PlaySoundAt(__instance.FuelSoundLocation, __instance.Pos, 0.0, byPlayer, true, 32f, 1f);
                __result = true;
                return false;
            }

            __result = false;
            return false;
        }

        __result = false;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.CanIgnite))]
    public static bool PrefixCanIgnite(BlockEntityBloomery __instance, ref bool __result)
    {
        if (!CalculatorEnabled) return true;

        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(__instance);
        if (inventory == null || __instance.Api?.World is not { } world) return true;

        int totalOre = TotalOre(inventory);
        int totalFuel = TotalFuel(inventory);
        ItemStack? oreStack = FirstOreStack(inventory);
        int ratio = OreRatio(inventory, world);
        __result = !__instance.IsBurning
            && totalFuel > 0
            && totalOre > 0
            && oreStack != null
            && (float)totalOre / totalFuel <= ratio;
        return false;
    }

    /// <summary>
    /// Reemplaza el smelt vanilla para combinar todas las casillas de mineral equivalentes en una
    /// sola salida recién al completar la combustion, sin fusionar los tipos almacenados antes.
    /// </summary>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockEntityBloomery), "DoSmelt")]
    public static bool PrefixDoSmelt(BlockEntityBloomery __instance)
    {
        if (!CalculatorEnabled) return true;

        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(__instance);
        IWorldAccessor? world = __instance.Api?.World;
        if (inventory == null || world == null) return true;

        ItemSlot? outputSlot = GetSlot(inventory, BloomeryBlockAccess.OutputSlotIndex);
        if (outputSlot == null || inventory.Count < BloomeryBlockAccess.BlockSlotCount) return true;

        var oreSlots = new ItemSlot[BlockOreSlotIndexes.Length];
        for (int i = 0; i < BlockOreSlotIndexes.Length; i++)
        {
            ItemSlot? slot = GetSlot(inventory, BlockOreSlotIndexes[i]);
            if (slot == null) return true;
            oreSlots[i] = slot;
        }

        ItemSlot? primarySlot = oreSlots.FirstOrDefault(slot => !slot.Empty && slot.StackSize > 0);
        if (primarySlot?.Itemstack == null) return false;

        ItemStack primary = primarySlot.Itemstack;
        CombustibleProperties? comb = primary.Collectible.GetCombustibleProperties(world, primary, null);
        if (comb?.SmeltedStack?.ResolvedItemstack == null) return false;

        int ratio = Math.Max(1, comb.SmeltedRatio);
        BloomeryMaterial? canonical = BloomeryMaterialClassifier.DescribeOre(primary, world);

        var included = new List<ItemSlot>();
        int totalOre = 0;
        foreach (ItemSlot slot in oreSlots)
        {
            if (slot.Empty || slot.Itemstack == null) continue;
            if (!ReferenceEquals(slot, primarySlot) && canonical != null)
            {
                BloomeryMaterial? material = BloomeryMaterialClassifier.DescribeOre(slot.Itemstack, world);
                if (material == null || !BloomeryCalculatorLogic.AreEquivalent(canonical, material)) continue;
            }
            included.Add(slot);
            totalOre += slot.StackSize;
        }

        int smeltedUnits = totalOre / ratio;
        ItemStack output = comb.SmeltedStack.ResolvedItemstack.Clone();
        if (primary.ItemAttributes?.IsTrue("mergeUnitsInBloomery") == true)
        {
            output.StackSize = 1;
            output.Attributes.SetFloat("units", (float)totalOre / (float)ratio * 100f);
        }
        else
        {
            output.StackSize *= smeltedUnits;
        }

        outputSlot.Itemstack = output;
        output.Collectible.SetTemperature(world, outputSlot.Itemstack, 900f, true);
        outputSlot.MarkDirty();

        int toConsume = smeltedUnits * ratio;
        foreach (ItemSlot slot in included)
        {
            if (toConsume <= 0) break;
            if (slot.Itemstack == null) continue;
            int consumed = Math.Min(slot.Itemstack.StackSize, toConsume);
            slot.Itemstack.StackSize -= consumed;
            toConsume -= consumed;
            if (slot.Itemstack.StackSize <= 0) slot.Itemstack = null;
            slot.MarkDirty();
        }

        ItemSlot? fuelPrimary = GetSlot(inventory, BloomeryBlockAccess.FuelSlotIndex);
        if (fuelPrimary != null && fuelPrimary.Itemstack != null)
        {
            fuelPrimary.Itemstack = null;
            fuelPrimary.MarkDirty();
        }
        if (MixedFuelActive)
        {
            ItemSlot? fuelSecondary = GetSlot(inventory, BloomeryBlockAccess.FuelSecondarySlotIndex);
            if (fuelSecondary != null && fuelSecondary.Itemstack != null)
            {
                fuelSecondary.Itemstack = null;
                fuelSecondary.MarkDirty();
            }
        }

        BloomeryBlockAccess.CompleteSmelt(__instance);
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.OnBlockBroken))]
    public static void PostfixOnBlockBroken(BlockEntityBloomery __instance, IPlayer byPlayer)
    {
        if (!MixedFuelActive || !__instance.IsBurning) return;

        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(__instance);
        if (inventory == null || inventory.Count <= BloomeryBlockAccess.FuelSecondarySlotIndex) return;
        if (inventory[BloomeryBlockAccess.FuelSecondarySlotIndex].Itemstack == null) return;

        Vec3d center = __instance.Pos.ToVec3d().Add(0.5, 0.5, 0.5);
        inventory.DropSlots(center, BloomeryBlockAccess.FuelSecondarySlotIndex);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(BlockEntityBloomery), nameof(BlockEntityBloomery.GetBlockInfo))]
    public static void PostfixGetBlockInfo(BlockEntityBloomery __instance, IPlayer forPlayer, StringBuilder dsc)
    {
        if (!CalculatorEnabled || dsc == null) return;

        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(__instance);
        if (inventory == null) return;

        for (int index = BloomeryBlockAccess.FuelSecondarySlotIndex;
             index < BloomeryBlockAccess.BlockSlotCount;
             index++)
        {
            ItemStack? stack = GetSlot(inventory, index)?.Itemstack;
            if (stack == null || stack.StackSize <= 0) continue;

            if (dsc.Length == 0)
            {
                dsc.AppendLine(Lang.Get("Contents:"));
            }
            dsc.AppendLine("  " + stack.StackSize + "x " + stack.GetName());
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(BlockBloomery), nameof(BlockBloomery.OnTryIgniteBlock))]
    public static bool PrefixOnTryIgniteBlock(
        EntityAgent byEntity,
        BlockPos pos,
        float secondsIgniting,
        ref EnumIgniteState __result)
    {
        if (!FastIgnitionActive) return true;
        if (byEntity?.World?.BlockAccessor.GetBlockEntity(pos) is not BlockEntityBloomery bloomery) return true;

        if (!bloomery.CanIgnite())
        {
            __result = EnumIgniteState.NotIgnitablePreventDefault;
            return false;
        }

        __result = secondsIgniting > BloomeryCalculatorLogic.IgnitionThresholdSeconds(fastIgnition: true)
            ? EnumIgniteState.IgniteNow
            : EnumIgniteState.Ignitable;
        return false;
    }
}
