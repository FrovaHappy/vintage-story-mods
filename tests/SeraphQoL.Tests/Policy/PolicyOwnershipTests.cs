using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PolicyOwnershipTests
{
    [Theory]
    [InlineData(false, false, PolicyOwnership.Server)]
    [InlineData(false, true, PolicyOwnership.Server)]
    [InlineData(true, true, PolicyOwnership.SinglePlayerClient)]
    [InlineData(true, false, PolicyOwnership.DedicatedClient)]
    public void Resolve_UsesProcessAndSinglePlayerFlags(
        bool isClient,
        bool isSinglePlayer,
        PolicyOwnership expected)
    {
        Assert.Equal(expected, PolicyOwnershipResolver.Resolve(isClient, isSinglePlayer));
    }

    [Theory]
    [InlineData(PolicyOwnership.Server, true)]
    [InlineData(PolicyOwnership.DedicatedClient, true)]
    [InlineData(PolicyOwnership.SinglePlayerClient, false)]
    public void ShouldApplyAssetPolicy_OnlySkipsSinglePlayerClient(
        PolicyOwnership ownership,
        bool expected)
    {
        Assert.Equal(expected, PolicyOwnershipResolver.ShouldApplyAssetPolicy(ownership));
    }
}
