namespace SeraphQoL.Bloomery;

public enum BloomeryRejection
{
    None,
    FeatureDisabled,
    BlockMissing,
    OutOfRange,
    NotPrepared,
    Unsupported
}

public readonly record struct BloomeryOpenState(
    bool FeatureEnabled,
    bool BlockFound,
    bool InventorySupported,
    double Distance,
    bool IsBurning,
    bool HasOutput);

/// <summary>
/// Validación pura de apertura del menú del bajo horno. El servidor la aplica antes de
/// mover nada, aunque el cliente ya haya descartado el caso por su cuenta.
/// </summary>
public static class BloomeryInteractionGuard
{
    public const double MaxInteractionDistance = 6.0;
    public const int MinCapacityMultiplier = 1;
    public const int MaxCapacityMultiplier = 4;

    public static int ClampMultiplier(int value) => Math.Clamp(value, MinCapacityMultiplier, MaxCapacityMultiplier);

    public static bool IsWithinRange(double distance) =>
        distance >= 0 && distance <= MaxInteractionDistance;

    public static BloomeryRejection ValidateOpen(in BloomeryOpenState state)
    {
        if (!state.FeatureEnabled) return BloomeryRejection.FeatureDisabled;
        if (!state.BlockFound) return BloomeryRejection.BlockMissing;
        if (!IsWithinRange(state.Distance)) return BloomeryRejection.OutOfRange;
        if (!BloomeryCalculatorLogic.IsPreparationStage(state.IsBurning, state.HasOutput)) return BloomeryRejection.NotPrepared;
        if (!state.InventorySupported) return BloomeryRejection.Unsupported;
        return BloomeryRejection.None;
    }

    public static string MessageKey(BloomeryRejection rejection) => rejection switch
    {
        BloomeryRejection.FeatureDisabled => "bloomery-error-disabled",
        BloomeryRejection.BlockMissing => "bloomery-error-block-missing",
        BloomeryRejection.OutOfRange => "bloomery-error-out-of-range",
        BloomeryRejection.NotPrepared => "bloomery-error-not-prepared",
        BloomeryRejection.Unsupported => "bloomery-error-unsupported",
        _ => string.Empty
    };
}
