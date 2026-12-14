namespace SeraphQoL.Bloomery;

public enum BloomeryRejection
{
    None,
    FeatureDisabled,
    ExtinguishDisabled,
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
    bool HasOutput,
    bool AllowMenuWhileBurning = false,
    bool AllowEarlyExtinguish = false);

public readonly record struct BloomeryExtinguishState(
    bool FeatureEnabled,
    bool AllowEarlyExtinguish,
    bool BlockFound,
    bool InventorySupported,
    double Distance,
    bool IsBurning,
    bool HasOutput);

/// <summary>
/// Validación pura de apertura y apagado del menú del bajo horno. El servidor la aplica antes de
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

    public static bool AllowsBurningMenu(bool allowMenuWhileBurning, bool allowEarlyExtinguish) =>
        allowMenuWhileBurning || allowEarlyExtinguish;

    public static BloomeryRejection ValidateOpen(in BloomeryOpenState state)
    {
        if (!state.FeatureEnabled) return BloomeryRejection.FeatureDisabled;
        if (!state.BlockFound) return BloomeryRejection.BlockMissing;
        if (!IsWithinRange(state.Distance)) return BloomeryRejection.OutOfRange;
        if (state.HasOutput) return BloomeryRejection.NotPrepared;
        if (state.IsBurning && !AllowsBurningMenu(state.AllowMenuWhileBurning, state.AllowEarlyExtinguish))
        {
            return BloomeryRejection.NotPrepared;
        }
        if (!state.InventorySupported) return BloomeryRejection.Unsupported;
        return BloomeryRejection.None;
    }

    public static BloomeryRejection ValidateExtinguish(in BloomeryExtinguishState state)
    {
        if (!state.FeatureEnabled) return BloomeryRejection.FeatureDisabled;
        if (!state.AllowEarlyExtinguish) return BloomeryRejection.ExtinguishDisabled;
        if (!state.BlockFound) return BloomeryRejection.BlockMissing;
        if (!IsWithinRange(state.Distance)) return BloomeryRejection.OutOfRange;
        if (!state.IsBurning || state.HasOutput) return BloomeryRejection.NotPrepared;
        if (!state.InventorySupported) return BloomeryRejection.Unsupported;
        return BloomeryRejection.None;
    }

    public static string MessageKey(BloomeryRejection rejection) => rejection switch
    {
        BloomeryRejection.FeatureDisabled => "bloomery-error-disabled",
        BloomeryRejection.ExtinguishDisabled => "bloomery-error-extinguish-disabled",
        BloomeryRejection.BlockMissing => "bloomery-error-block-missing",
        BloomeryRejection.OutOfRange => "bloomery-error-out-of-range",
        BloomeryRejection.NotPrepared => "bloomery-error-not-prepared",
        BloomeryRejection.Unsupported => "bloomery-error-unsupported",
        _ => string.Empty
    };
}
