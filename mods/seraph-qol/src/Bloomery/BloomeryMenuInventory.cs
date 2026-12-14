using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Bloomery;

/// <summary>
/// Clasificación de materiales del bajo horno, compartida por el servidor y el cliente para que
/// ambos apliquen exactamente las mismas reglas sobre las casillas.
/// </summary>
public static class BloomeryMaterialClassifier
{
    public const float MinOreTemperature = 1000f;
    public const float MaxOreTemperature = 1500f;
    public const int MinFuelBurnTemperature = 1200;
    public const int MinFuelBurnDuration = 30;

    public static BloomeryMaterial? DescribeOre(ItemStack? stack, IWorldAccessor world)
    {
        if (stack?.Collectible?.Code == null) return null;

        CombustibleProperties? comb = stack.Collectible.GetCombustibleProperties(world, stack, null);
        ItemStack? output = comb?.SmeltedStack?.ResolvedItemstack;
        if (comb == null || output?.Collectible?.Code == null) return null;
        if (comb.MeltingPoint < MinOreTemperature || comb.MeltingPoint >= MaxOreTemperature) return null;

        return new BloomeryMaterial(
            Code: stack.Collectible.Code.ToString(),
            DisplayName: stack.GetName(),
            Kind: BloomeryMaterialKind.Ore,
            OutputCode: output.Collectible.Code.ToString(),
            OutputStackSize: Math.Max(1, output.StackSize),
            EffectiveRatio: EffectiveRatio(stack, world),
            MergeUnits: stack.ItemAttributes?.IsTrue("mergeUnitsInBloomery") == true,
            AvailableCount: stack.StackSize);
    }

    public static BloomeryMaterial? DescribeFuel(ItemStack? stack, IWorldAccessor world)
    {
        if (stack?.Collectible?.Code == null) return null;

        CombustibleProperties? comb = stack.Collectible.GetCombustibleProperties(world, stack, null);
        if (comb == null
            || comb.BurnTemperature < MinFuelBurnTemperature
            || comb.BurnDuration <= MinFuelBurnDuration)
        {
            return null;
        }

        return new BloomeryMaterial(
            Code: stack.Collectible.Code.ToString(),
            DisplayName: stack.GetName(),
            Kind: BloomeryMaterialKind.Fuel,
            OutputCode: null,
            OutputStackSize: 0,
            EffectiveRatio: 1,
            MergeUnits: false,
            AvailableCount: stack.StackSize);
    }

    public static int EffectiveRatio(ItemStack stack, IWorldAccessor world)
    {
        CombustibleProperties? comb = stack.Collectible?.GetCombustibleProperties(world, stack, null);
        int ratio = Math.Max(1, comb?.SmeltedRatio ?? BloomeryCalculatorLogic.DefaultOreRatio);

        var overrideAttribute = stack.ItemAttributes?["bloomeryFuelRatio"];
        if (overrideAttribute != null)
        {
            ratio = Math.Max(1, overrideAttribute.AsInt(ratio));
        }

        return ratio;
    }

    /// <summary>
    /// Resultado previsto de la carga actual, con la misma regla que vanilla: unidades completas
    /// de <c>oreCount / ratio</c> por el tamaño de salida del mineral.
    /// </summary>
    public static ItemStack? DescribeResult(ItemStack? ore, IWorldAccessor world, int oreCount)
    {
        if (ore?.Collectible?.Code == null || oreCount <= 0) return null;

        CombustibleProperties? comb = ore.Collectible.GetCombustibleProperties(world, ore, null);
        ItemStack? output = comb?.SmeltedStack?.ResolvedItemstack;
        if (comb == null || output?.Collectible?.Code == null) return null;

        int units = oreCount / EffectiveRatio(ore, world);
        if (units <= 0) return null;

        ItemStack result = output.Clone();
        result.StackSize = units * Math.Max(1, output.StackSize);
        return result;
    }
}

/// <summary>
/// Inventario temporal del menú del bajo horno. Vive en el cliente y en el servidor con el mismo
/// identificador: los movimientos de ítems usan el protocolo de inventarios vanilla, así que el
/// servidor aplica cada arrastre sobre su propia copia y nada queda del lado del cliente.
/// </summary>
public sealed class BloomeryMenuInventory : InventoryGeneric
{
    public const int OrePrimarySlotIndex = 0;
    public const int OreEquivalentSlotIndex = 1;
    public const int OreEquivalent2SlotIndex = 2;
    public const int FuelSlotIndex = 3;
    public const int FuelSecondarySlotIndex = 4;
    public const int SlotCount = 5;

    private int _capacityMultiplier = 1;

    public BloomeryMenuInventory(string inventoryId, ICoreAPI api)
        : base(
            SlotCount,
            inventoryId,
            api,
            (slotId, inventory) => new BloomeryMenuSlot((BloomeryMenuInventory)inventory, slotId))
    {
    }

    public static bool IsOreSlot(int slotIndex) =>
        slotIndex >= OrePrimarySlotIndex && slotIndex <= OreEquivalent2SlotIndex;

    public static bool IsFuelSlot(int slotIndex) =>
        slotIndex == FuelSlotIndex || slotIndex == FuelSecondarySlotIndex;

    /// <summary>
    /// Identificador estable por jugador y bloque, para que ambos lados creen la misma instancia.
    /// </summary>
    public static string BuildInventoryId(BlockPos pos, string playerUid) =>
        $"bloomerymenu-{pos.X}-{pos.Y}-{pos.Z}-{playerUid}";

    public int CapacityMultiplier => _capacityMultiplier;

    public bool MixedFuelEnabled { get; private set; } = true;

    public bool IsReadOnly { get; private set; }

    public ItemStack? CanonicalOreStack =>
        this[OrePrimarySlotIndex].Itemstack
        ?? this[OreEquivalentSlotIndex].Itemstack
        ?? this[OreEquivalent2SlotIndex].Itemstack;

    public BloomeryMaterial? CanonicalOre =>
        BloomeryMaterialClassifier.DescribeOre(CanonicalOreStack, Api.World);

    public int EffectiveRatio => CanonicalOre?.EffectiveRatio ?? BloomeryCalculatorLogic.DefaultOreRatio;

    public int OreCapacity => BloomeryCalculatorLogic.OreCapacity(EffectiveRatio, _capacityMultiplier);

    public int FuelCapacity => BloomeryCalculatorLogic.FuelCapacity(_capacityMultiplier);

    public int TotalOreCount =>
        this[OrePrimarySlotIndex].StackSize
        + this[OreEquivalentSlotIndex].StackSize
        + this[OreEquivalent2SlotIndex].StackSize;

    public int TotalFuelCount =>
        this[FuelSlotIndex].StackSize + this[FuelSecondarySlotIndex].StackSize;

    public void Configure(int capacityMultiplier, bool mixedFuelEnabled = true, bool readOnly = false)
    {
        _capacityMultiplier = BloomeryInteractionGuard.ClampMultiplier(capacityMultiplier);
        MixedFuelEnabled = mixedFuelEnabled;
        IsReadOnly = readOnly;
        PutLocked = readOnly;
        TakeLocked = readOnly;
    }
}

/// <summary>
/// Casilla del menú: valida tipo, capacidad compartida entre las casillas de mineral y de
/// combustible. Al usarse en ambos lados, un movimiento inválido nunca llega a aplicarse.
/// </summary>
public sealed class BloomeryMenuSlot : ItemSlot
{
    private readonly BloomeryMenuInventory _menu;
    private readonly int _index;

    public BloomeryMenuSlot(BloomeryMenuInventory inventory, int index)
        : base(inventory)
    {
        _menu = inventory;
        _index = index;
    }

    public override int GetRemainingSlotSpace(ItemStack forItemstack)
    {
        if (_menu.IsReadOnly) return 0;

        if (BloomeryMenuInventory.IsFuelSlot(_index))
        {
            return Math.Max(0, _menu.FuelCapacity - _menu.TotalFuelCount);
        }

        return Math.Max(0, _menu.OreCapacity - _menu.TotalOreCount);
    }

    public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge)
    {
        if (_menu.IsReadOnly || _menu.TakeLocked) return false;
        if (!base.CanTakeFrom(sourceSlot, priority)) return false;
        return Accepts(sourceSlot?.Itemstack);
    }

    public override bool CanHold(ItemSlot sourceSlot)
    {
        if (_menu.IsReadOnly || _menu.PutLocked) return false;
        return Accepts(sourceSlot?.Itemstack);
    }

    private bool Accepts(ItemStack? stack)
    {
        if (stack?.Collectible == null) return false;
        if (_menu.IsReadOnly || _menu.PutLocked || _menu.TakeLocked) return false;

        IWorldAccessor world = _menu.Api.World;

        if (BloomeryMenuInventory.IsFuelSlot(_index))
        {
            if (_index == BloomeryMenuInventory.FuelSecondarySlotIndex && !_menu.MixedFuelEnabled) return false;
            if (BloomeryMaterialClassifier.DescribeFuel(stack, world) == null) return false;
            if (!Empty && !stack.Equals(world, Itemstack, GlobalConstants.IgnoredStackAttributes)) return false;
            return GetRemainingSlotSpace(stack) > 0;
        }

        BloomeryMaterial? incoming = BloomeryMaterialClassifier.DescribeOre(stack, world);
        if (incoming == null) return false;

        BloomeryMaterial? canonical = _menu.CanonicalOre;
        if (canonical != null && !BloomeryCalculatorLogic.AreEquivalent(canonical, incoming)) return false;

        return GetRemainingSlotSpace(stack) > 0;
    }
}
