namespace SeraphQoL.Bloomery;

public enum BloomeryMaterialKind
{
    Ore,
    Fuel
}

/// <summary>
/// Material aceptado por el bajo horno, con los datos necesarios para clasificar,
/// comparar equivalencia y calcular capacidad.
/// </summary>
public sealed record BloomeryMaterial(
    string Code,
    string DisplayName,
    BloomeryMaterialKind Kind,
    string? OutputCode,
    int OutputStackSize,
    int EffectiveRatio,
    bool MergeUnits,
    int AvailableCount);

public enum BloomeryHeatStatus
{
    NotPrepared,
    Empty,
    NotEnoughFuel,
    MissingChimney,
    Ready
}

/// <summary>
/// Reglas puras del bajo horno vanilla, extendidas con el multiplicador de capacidad.
/// Sin dependencias de <c>ICoreAPI</c>: todo es verificable con pruebas unitarias.
/// </summary>
public static class BloomeryCalculatorLogic
{
    public const int BaseFuelCapacity = 6;
    public const int DefaultOreRatio = 1;

    public static int FuelCapacity(int capacityMultiplier) =>
        BaseFuelCapacity * BloomeryInteractionGuard.ClampMultiplier(capacityMultiplier);

    public static int OreCapacity(int effectiveRatio, int capacityMultiplier) =>
        Math.Max(1, effectiveRatio) * FuelCapacity(capacityMultiplier);

    /// <summary>
    /// Dos minerales son equivalentes cuando producen el mismo resultado con la misma ratio efectiva
    /// (por ejemplo cuarzo y cuarzo limpio: ambos dan vidrio con ratio 4).
    /// </summary>
    public static bool AreEquivalent(BloomeryMaterial a, BloomeryMaterial b)
    {
        if (a.Kind != BloomeryMaterialKind.Ore || b.Kind != BloomeryMaterialKind.Ore) return false;
        if (a.MergeUnits != b.MergeUnits) return false;
        if (a.OutputCode == null || !string.Equals(a.OutputCode, b.OutputCode, StringComparison.Ordinal)) return false;
        if (a.OutputStackSize <= 0 || b.OutputStackSize <= 0) return false;
        if (a.EffectiveRatio <= 0 || b.EffectiveRatio <= 0) return false;

        return (long)a.OutputStackSize * b.EffectiveRatio == (long)b.OutputStackSize * a.EffectiveRatio;
    }

    /// <summary>
    /// Solo se opera antes del encendido y sin producto terminado dentro del horno.
    /// </summary>
    public static bool IsPreparationStage(bool isBurning, bool hasOutput) => !isBurning && !hasOutput;

    /// <summary>
    /// Mismas condiciones que <c>CanIgnite</c> vanilla: mineral y combustible presentes, relación
    /// mineral/combustible dentro de la ratio y chimenea encima. El exceso de combustible se admite.
    /// </summary>
    public static BloomeryHeatStatus EvaluateHeatStatus(
        bool isBurning,
        bool hasOutput,
        int oreCount,
        int fuelCount,
        int effectiveRatio,
        bool hasChimney)
    {
        if (!IsPreparationStage(isBurning, hasOutput)) return BloomeryHeatStatus.NotPrepared;
        if (oreCount <= 0 || fuelCount <= 0) return BloomeryHeatStatus.Empty;
        if ((long)oreCount > (long)fuelCount * Math.Max(1, effectiveRatio)) return BloomeryHeatStatus.NotEnoughFuel;
        if (!hasChimney) return BloomeryHeatStatus.MissingChimney;
        return BloomeryHeatStatus.Ready;
    }
}
