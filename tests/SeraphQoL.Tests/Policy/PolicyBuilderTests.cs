using SeraphQoL.Config;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PolicyBuilderTests
{
    [Fact]
    public void PolicyBuilder_FromServerConfig_CopiesSettingsAndNormalizes()
    {
        var server = new SeraphQoLServerConfig
        {
            EnableFaunaRebalance = false,
            PredatorHealthMultiplier = 3.25,
            EnableStoreNearby = false,
            StoreNearbyRadius = 99,
            AllowHotbarRefill = false,
            AllowProjectileTracker = false,
            AllowSortingRuinedContainers = true
        };
        server.Normalize();

        SharedPolicy effective = PolicyBuilder.Build(server, 7);

        Assert.Equal(7u, effective.Version);
        Assert.False(effective.Fauna.Enabled);
        Assert.Equal(3.25, effective.Fauna.PredatorHealthMultiplier);
        Assert.False(effective.Inventory.StoreNearbyEnabled);
        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, effective.Inventory.StoreNearbyRadius);
        Assert.False(effective.Inventory.AllowHotbarRefill);
        Assert.False(effective.Inventory.AllowProjectileTracker);
        Assert.True(effective.Inventory.AllowSortingRuinedContainers);
    }
}
