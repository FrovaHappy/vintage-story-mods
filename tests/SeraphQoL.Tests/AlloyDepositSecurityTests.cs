using SeraphQoL.Alloy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AlloyDepositSecurityTests
{
    private static AlloyDepositValidationState ValidState(
        bool featureEnabled = true,
        bool firepitPresent = true,
        bool inventoryOpen = true,
        double distance = 2.0,
        int metalCodeCount = 0,
        int metalItemsNeededCount = 0,
        int metalMaxItemsAllowedCount = 0,
        bool depositFuel = false,
        string? fuelItemCode = "",
        int fuelPiecesNeeded = 0)
    {
        return new AlloyDepositValidationState(
            featureEnabled,
            firepitPresent,
            inventoryOpen,
            distance,
            metalCodeCount,
            metalItemsNeededCount,
            metalMaxItemsAllowedCount,
            depositFuel,
            fuelItemCode,
            fuelPiecesNeeded);
    }

    [Fact]
    public void ValidateDeposit_AcceptsValidInteraction()
    {
        Assert.Equal(AlloyDepositRejection.None, AlloyInteractionGuard.ValidateDeposit(ValidState()));
    }

    [Fact]
    public void ValidateDeposit_RejectsWhenFeatureDisabled()
    {
        Assert.Equal(
            AlloyDepositRejection.FeatureDisabled,
            AlloyInteractionGuard.ValidateDeposit(ValidState(featureEnabled: false)));
    }

    [Fact]
    public void ValidateDeposit_RejectsMissingFirepit()
    {
        Assert.Equal(
            AlloyDepositRejection.FirepitMissing,
            AlloyInteractionGuard.ValidateDeposit(ValidState(firepitPresent: false)));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(AlloyInteractionGuard.MaxInteractionDistance + 0.01)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ValidateDeposit_RejectsOutOfRangeDistance(double distance)
    {
        Assert.Equal(
            AlloyDepositRejection.OutOfRange,
            AlloyInteractionGuard.ValidateDeposit(ValidState(distance: distance)));
    }

    [Fact]
    public void ValidateDeposit_RejectsClosedInventory()
    {
        Assert.Equal(
            AlloyDepositRejection.InventoryNotOpen,
            AlloyInteractionGuard.ValidateDeposit(ValidState(inventoryOpen: false)));
    }

    [Fact]
    public void ValidateDeposit_RejectsTooManyMetalEntries()
    {
        Assert.Equal(
            AlloyDepositRejection.TooManyMetals,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                metalCodeCount: AlloyInteractionGuard.MaxMetalEntries + 1,
                metalItemsNeededCount: AlloyInteractionGuard.MaxMetalEntries + 1)));
    }

    [Fact]
    public void ValidateDeposit_RejectsMismatchedMetalLists()
    {
        Assert.Equal(
            AlloyDepositRejection.InvalidMetalLists,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                metalCodeCount: 2,
                metalItemsNeededCount: 1)));

        Assert.Equal(
            AlloyDepositRejection.InvalidMetalLists,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                metalCodeCount: 2,
                metalItemsNeededCount: 2,
                metalMaxItemsAllowedCount: 1)));
    }

    [Fact]
    public void ValidateDeposit_AllowsOptionalMaxItemsList()
    {
        Assert.Equal(
            AlloyDepositRejection.None,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                metalCodeCount: 2,
                metalItemsNeededCount: 2,
                metalMaxItemsAllowedCount: 0)));
    }

    [Fact]
    public void ValidateDeposit_RejectsInvalidFuelRequest()
    {
        Assert.Equal(
            AlloyDepositRejection.InvalidFuelCode,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                depositFuel: true,
                fuelItemCode: " ",
                fuelPiecesNeeded: 1)));

        Assert.Equal(
            AlloyDepositRejection.InvalidFuelCode,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                depositFuel: true,
                fuelItemCode: new string('x', AlloyInteractionGuard.MaxCodeLength + 1),
                fuelPiecesNeeded: 1)));

        Assert.Equal(
            AlloyDepositRejection.InvalidFuelAmount,
            AlloyInteractionGuard.ValidateDeposit(ValidState(
                depositFuel: true,
                fuelItemCode: "game:firewood",
                fuelPiecesNeeded: AlloyInteractionGuard.MaxFuelPieces + 1)));
    }

    [Fact]
    public void IsScanAllowed_RequiresFeatureFirepitAndRange()
    {
        Assert.True(AlloyInteractionGuard.IsScanAllowed(true, true, 1.0));
        Assert.False(AlloyInteractionGuard.IsScanAllowed(false, true, 1.0));
        Assert.False(AlloyInteractionGuard.IsScanAllowed(true, false, 1.0));
        Assert.False(AlloyInteractionGuard.IsScanAllowed(true, true, AlloyInteractionGuard.MaxInteractionDistance + 0.01));
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(AlloyInteractionGuard.MaxMetalItemsPerEntry + 10, AlloyInteractionGuard.MaxMetalItemsPerEntry)]
    public void ClampMetalAmount_AppliesBounds(int raw, int expected)
    {
        Assert.Equal(expected, AlloyInteractionGuard.ClampMetalAmount(raw));
    }
}
