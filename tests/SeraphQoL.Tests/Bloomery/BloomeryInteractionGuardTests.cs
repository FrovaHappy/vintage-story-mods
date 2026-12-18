using SeraphQoL.Bloomery;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BloomeryInteractionGuardTests
{
    private static BloomeryOpenState ValidState => new(
        FeatureEnabled: true,
        BlockFound: true,
        InventorySupported: true,
        Distance: 2.0,
        IsBurning: false,
        HasOutput: false);

    [Fact]
    public void ValidateOpen_AcceptsValidRequest()
    {
        Assert.Equal(BloomeryRejection.None, BloomeryInteractionGuard.ValidateOpen(ValidState));
    }

    [Fact]
    public void ValidateOpen_RejectsWhenFeatureDisabled()
    {
        Assert.Equal(BloomeryRejection.FeatureDisabled,
            BloomeryInteractionGuard.ValidateOpen(ValidState with { FeatureEnabled = false }));
    }

    [Fact]
    public void ValidateOpen_RejectsMissingBlock()
    {
        Assert.Equal(BloomeryRejection.BlockMissing,
            BloomeryInteractionGuard.ValidateOpen(ValidState with { BlockFound = false }));
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(6.01)]
    [InlineData(40.0)]
    public void ValidateOpen_RejectsOutOfRange(double distance)
    {
        Assert.Equal(BloomeryRejection.OutOfRange,
            BloomeryInteractionGuard.ValidateOpen(ValidState with { Distance = distance }));
    }

    [Fact]
    public void ValidateOpen_RejectsBurningOrWithOutput()
    {
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateOpen(ValidState with { IsBurning = true }));
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateOpen(ValidState with { HasOutput = true }));
    }

    [Fact]
    public void ValidateOpen_RejectsUnsupportedInventory()
    {
        Assert.Equal(BloomeryRejection.Unsupported,
            BloomeryInteractionGuard.ValidateOpen(ValidState with { InventorySupported = false }));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    [InlineData(0, 1)]
    [InlineData(9, 4)]
    public void ClampMultiplier_ClosesTheRange(int input, int expected)
    {
        Assert.Equal(expected, BloomeryInteractionGuard.ClampMultiplier(input));
    }

    [Fact]
    public void MessageKey_MapsEveryRejection()
    {
        Assert.Equal("bloomery-error-disabled", BloomeryInteractionGuard.MessageKey(BloomeryRejection.FeatureDisabled));
        Assert.Equal("bloomery-error-block-missing", BloomeryInteractionGuard.MessageKey(BloomeryRejection.BlockMissing));
        Assert.Equal("bloomery-error-out-of-range", BloomeryInteractionGuard.MessageKey(BloomeryRejection.OutOfRange));
        Assert.Equal("bloomery-error-not-prepared", BloomeryInteractionGuard.MessageKey(BloomeryRejection.NotPrepared));
        Assert.Equal("bloomery-error-unsupported", BloomeryInteractionGuard.MessageKey(BloomeryRejection.Unsupported));
        Assert.Equal("bloomery-error-extinguish-disabled", BloomeryInteractionGuard.MessageKey(BloomeryRejection.ExtinguishDisabled));
        Assert.Equal(string.Empty, BloomeryInteractionGuard.MessageKey(BloomeryRejection.None));
    }

    [Fact]
    public void ValidateOpen_AllowsBurningWithPolicyOptions()
    {
        var burning = new BloomeryOpenState(true, true, true, 3, true, false);
        Assert.Equal(BloomeryRejection.NotPrepared, BloomeryInteractionGuard.ValidateOpen(burning));
        Assert.Equal(BloomeryRejection.None,
            BloomeryInteractionGuard.ValidateOpen(burning with { AllowMenuWhileBurning = true }));
        Assert.Equal(BloomeryRejection.None,
            BloomeryInteractionGuard.ValidateOpen(burning with { AllowEarlyExtinguish = true }));

        var withOutput = burning with { HasOutput = true, AllowMenuWhileBurning = true, AllowEarlyExtinguish = true };
        Assert.Equal(BloomeryRejection.NotPrepared, BloomeryInteractionGuard.ValidateOpen(withOutput));
    }

    [Fact]
    public void ValidateExtinguish_ChecksEveryCondition()
    {
        var valid = new BloomeryExtinguishState(true, true, true, true, 3, true, false);
        Assert.Equal(BloomeryRejection.None, BloomeryInteractionGuard.ValidateExtinguish(valid));
        Assert.Equal(BloomeryRejection.FeatureDisabled,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { FeatureEnabled = false }));
        Assert.Equal(BloomeryRejection.ExtinguishDisabled,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { AllowEarlyExtinguish = false }));
        Assert.Equal(BloomeryRejection.BlockMissing,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { BlockFound = false }));
        Assert.Equal(BloomeryRejection.OutOfRange,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { Distance = 7.0 }));
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { IsBurning = false }));
        Assert.Equal(BloomeryRejection.NotPrepared,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { HasOutput = true }));
        Assert.Equal(BloomeryRejection.Unsupported,
            BloomeryInteractionGuard.ValidateExtinguish(valid with { InventorySupported = false }));
    }
}
