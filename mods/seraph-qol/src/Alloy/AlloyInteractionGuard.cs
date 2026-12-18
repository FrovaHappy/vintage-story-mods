namespace SeraphQoL.Alloy;

public enum AlloyDepositRejection
{
    None,
    FeatureDisabled,
    FirepitMissing,
    OutOfRange,
    InventoryNotOpen,
    TooManyMetals,
    InvalidMetalLists,
    InvalidFuelCode,
    InvalidFuelAmount
}

public readonly record struct AlloyDepositValidationState(
    bool FeatureEnabled,
    bool FirepitPresent,
    bool InventoryOpen,
    double DistanceToFirepit,
    int MetalCodeCount,
    int MetalItemsNeededCount,
    int MetalMaxItemsAllowedCount,
    bool DepositFuel,
    string? FuelItemCode,
    int FuelPiecesNeeded);

/// <summary>
/// Pure validation for alloy scan/deposit requests. Keeps untrusted packet values out of the
/// inventory mutation path until distance, session and list bounds are proven safe.
/// </summary>
public static class AlloyInteractionGuard
{
    public const double MaxInteractionDistance = 6.0;
    public const int MaxMetalEntries = 16;
    // Each piece yields at least one unit. A batch may span several crucible slots.
    public const int MaxMetalItemsPerEntry = AlloyCalculatorLogic.MaxTargetUnits;
    public const int MaxFuelPieces = 256;
    public const int MaxCodeLength = 128;

    public static bool IsWithinInteractionRange(double distance) =>
        !double.IsNaN(distance)
        && !double.IsInfinity(distance)
        && distance >= 0.0
        && distance <= MaxInteractionDistance;

    public static bool IsScanAllowed(bool featureEnabled, bool firepitPresent, double distance) =>
        featureEnabled && firepitPresent && IsWithinInteractionRange(distance);

    public static AlloyDepositRejection ValidateDeposit(in AlloyDepositValidationState state)
    {
        if (!state.FeatureEnabled) return AlloyDepositRejection.FeatureDisabled;
        if (!state.FirepitPresent) return AlloyDepositRejection.FirepitMissing;
        if (!IsWithinInteractionRange(state.DistanceToFirepit)) return AlloyDepositRejection.OutOfRange;
        if (!state.InventoryOpen) return AlloyDepositRejection.InventoryNotOpen;

        if (state.MetalCodeCount < 0
            || state.MetalItemsNeededCount < 0
            || state.MetalMaxItemsAllowedCount < 0)
        {
            return AlloyDepositRejection.InvalidMetalLists;
        }

        if (state.MetalCodeCount > MaxMetalEntries) return AlloyDepositRejection.TooManyMetals;

        if (state.MetalItemsNeededCount != state.MetalCodeCount) return AlloyDepositRejection.InvalidMetalLists;

        if (state.MetalMaxItemsAllowedCount != 0
            && state.MetalMaxItemsAllowedCount != state.MetalCodeCount)
        {
            return AlloyDepositRejection.InvalidMetalLists;
        }

        if (state.DepositFuel)
        {
            string? fuelCode = state.FuelItemCode;
            if (string.IsNullOrWhiteSpace(fuelCode) || fuelCode.Length > MaxCodeLength)
            {
                return AlloyDepositRejection.InvalidFuelCode;
            }

            if (state.FuelPiecesNeeded <= 0 || state.FuelPiecesNeeded > MaxFuelPieces)
            {
                return AlloyDepositRejection.InvalidFuelAmount;
            }
        }

        return AlloyDepositRejection.None;
    }

    public static int ClampMetalAmount(int value) => Math.Clamp(value, 0, MaxMetalItemsPerEntry);

    public static int ClampFuelPieces(int value) => Math.Clamp(value, 0, MaxFuelPieces);
}
