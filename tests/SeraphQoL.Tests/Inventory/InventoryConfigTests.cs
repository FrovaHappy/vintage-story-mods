using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class InventoryConfigTests
{
    [Fact]
    public void ClientConfig_SortingAndOverlayDefaults()
    {
        var cfg = new SeraphQoLClientConfig();

        Assert.Equal(SortOrder.Category, cfg.SortOrder);
        Assert.False(cfg.SortHotbarWithBackpack);
        Assert.False(cfg.StackPerishables);
        Assert.False(cfg.SkipFavoritesWhenSorting);
        Assert.False(cfg.HideFavoritesOverlay);
        Assert.False(cfg.HideLockedSlotOverlay);
        Assert.False(cfg.HideSortButton);
        Assert.False(cfg.HideQuickStoreButton);
        Assert.False(cfg.HideStoreNearbyButton);
        Assert.False(cfg.HideStackPerishablesButton);
    }

    [Fact]
    public void ClientConfig_Normalize_SanitizesLegacyLockedSlots()
    {
        var cfg = new SeraphQoLClientConfig
        {
            LockedSlots = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal)
            {
                ["backpack"] = new HashSet<int> { 3, -1, 5 },
                ["hotbar"] = new HashSet<int>(),
                [""] = new HashSet<int> { 1 }
            }
        };

        cfg.Normalize();

        Assert.Equal(new[] { 3, 5 }, cfg.LockedSlots["backpack"].Order());
        Assert.False(cfg.LockedSlots.ContainsKey("hotbar"));
        Assert.False(cfg.LockedSlots.ContainsKey(""));
    }

    [Fact]
    public void ServerConfig_InventoryAndPermissionDefaults()
    {
        var cfg = new SeraphQoLServerConfig();

        Assert.True(cfg.EnableInventoryManagement);
        Assert.True(cfg.EnableStoreNearby);
        Assert.Equal(6, cfg.StoreNearbyRadius);
        Assert.True(cfg.RequireLandClaimPermission);
        Assert.True(cfg.AllowHotbarRefill);
        Assert.True(cfg.AllowProjectileTracker);
        Assert.True(cfg.AllowHandbookNearbyCrafting);
        Assert.False(cfg.AllowSortingRuinedContainers);
    }

    [Fact]
    public void ServerConfig_Normalize_ClampsStoreNearbyRadius()
    {
        var cfg = new SeraphQoLServerConfig
        {
            StoreNearbyRadius = 99
        };

        cfg.Normalize();

        Assert.Equal(SeraphQoLServerConfig.MaxStoreNearbyRadius, cfg.StoreNearbyRadius);
    }
}
