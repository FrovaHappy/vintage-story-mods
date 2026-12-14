using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace SeraphQoL.Bloomery;

/// <summary>
/// Accesores cacheados a los campos privados vanilla de <see cref="BlockEntityBloomery"/>.
/// Evita reemplazar métodos completos de combustión: el apagado solo detiene el estado privado.
/// </summary>
internal static class BloomeryBlockAccess
{
    public const int FuelSlotIndex = 0;
    public const int OreSlotIndex = 1;
    public const int OutputSlotIndex = 2;
    public const int FuelSecondarySlotIndex = 3;
    public const int OreSecondarySlotIndex = 4;
    public const int OreTertiarySlotIndex = 5;
    public const int BlockSlotCount = 6;

    private static readonly Lazy<FieldInfo?> InventoryField = new(
        () => AccessTools.Field(typeof(BlockEntityBloomery), "bloomeryInv"));

    private static readonly Lazy<FieldInfo?> BurningField = new(
        () => AccessTools.Field(typeof(BlockEntityBloomery), "burning"));

    private static readonly Lazy<FieldInfo?> BurningUntilField = new(
        () => AccessTools.Field(typeof(BlockEntityBloomery), "burningUntilTotalDays"));

    private static readonly Lazy<FieldInfo?> BurningStartField = new(
        () => AccessTools.Field(typeof(BlockEntityBloomery), "burningStartTotalDays"));

    public static InventoryGeneric? GetInventory(BlockEntityBloomery? bloomery)
    {
        if (bloomery == null) return null;
        return InventoryField.Value?.GetValue(bloomery) as InventoryGeneric;
    }

    public static void SetInventory(BlockEntityBloomery bloomery, InventoryGeneric inventory)
    {
        InventoryField.Value?.SetValue(bloomery, inventory);
    }

    public static double GetBurningStartTotalDays(BlockEntityBloomery bloomery) =>
        BurningStartField.Value?.GetValue(bloomery) is double value ? value : 0;

    public static double GetBurningUntilTotalDays(BlockEntityBloomery bloomery) =>
        BurningUntilField.Value?.GetValue(bloomery) is double value ? value : 0;

    public static void StopBurning(BlockEntityBloomery bloomery)
    {
        BurningField.Value?.SetValue(bloomery, false);
        BurningUntilField.Value?.SetValue(bloomery, 0d);
        BurningStartField.Value?.SetValue(bloomery, 0d);
        bloomery.updateSoundState();
        bloomery.MarkDirty(true);
    }

    public static void CompleteSmelt(BlockEntityBloomery bloomery)
    {
        BurningField.Value?.SetValue(bloomery, false);
        BurningUntilField.Value?.SetValue(bloomery, 0d);
        bloomery.MarkDirty(false, null);
    }
}
