using SeraphQoL.Common;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AssetPolicyApplyGateTests
{
    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void ShouldSkip_OnlySkipsClientSinglePlayer(bool isClient, bool isSinglePlayer, bool expected)
    {
        Assert.Equal(expected, AssetPolicyApplyGate.ShouldSkip(isClient, isSinglePlayer));
    }
}
