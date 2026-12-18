using SeraphQoL.Handbook;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HandbookVariantTests
{
    [Theory]
    [InlineData(0, 5, 1, 1)]
    [InlineData(4, 5, 1, 0)]
    [InlineData(0, 5, -1, 4)]
    [InlineData(2, 5, -7, 0)]
    [InlineData(0, 0, 1, 0)]
    public void VariantIndexCalculator_ComputeNextIndex_WrapsCircularly(int current, int total, int delta, int expected)
    {
        int actual = HandbookVariantIndexCalculator.ComputeNextIndex(current, total, delta);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void VariantIndexCalculator_ComputeAdjustedSecondCounter_WrapsNegativeUsingLcm()
    {
        int wrapped = HandbookVariantIndexCalculator.ComputeAdjustedSecondCounter(
            currentSecondCounter: 0,
            indexDelta: -1,
            unnamedVariantLengths: [4, 6]);

        // LCM(4, 6) = 12 -> 0 - 1 wraps to 11 (non-negative and congruent mod 4 and mod 6)
        Assert.Equal(11, wrapped);
        Assert.Equal(3, wrapped % 4);
        Assert.Equal(5, wrapped % 6);
    }
}
