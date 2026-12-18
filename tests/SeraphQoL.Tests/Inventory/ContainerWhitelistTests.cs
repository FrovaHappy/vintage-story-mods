using SeraphQoL.Config;
using SeraphQoL.Inventory;
using SeraphQoL.Policy;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ContainerWhitelistTests
{
    [Fact]
    public void ContainerWhitelistPolicy_RecognizesBuiltinsWildcardsAndBlacklist()
    {
        var cfg = new SeraphQoLServerConfig();
        cfg.AdditionalContainerWhitelist.Add("custommod:barrel-*");
        cfg.ContainerBlacklist.Add("game:crate");

        InventoryPolicy policy = PolicyBuilder.Build(cfg, 1).Inventory;

        Assert.True(ContainerWhitelistPolicy.IsAllowed("game:chest-east", policy));
        Assert.True(ContainerWhitelistPolicy.IsAllowed("game:labeledchest-north", policy));
        Assert.True(ContainerWhitelistPolicy.IsAllowed("game:storagevessel-ash", policy));
        Assert.True(ContainerWhitelistPolicy.IsAllowed("bettercrates:bettercrate-copper-center-north", policy));
        Assert.True(ContainerWhitelistPolicy.IsAllowed("custommod:barrel-oak", policy));

        Assert.False(ContainerWhitelistPolicy.IsAllowed("game:crate", policy));
        Assert.False(ContainerWhitelistPolicy.IsAllowed("game:firepit-lit", policy));
    }
}
