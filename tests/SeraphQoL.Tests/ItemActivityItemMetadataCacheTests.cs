using SeraphQoL.Inventory;
using Vintagestory.API.Common;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemActivityItemMetadataCacheTests
{
    [Fact]
    public void CacheIdentity_IsKeyedByItemClassAndCode()
    {
        var cache = new ItemActivityItemMetadataCache();
        var flintCode = new AssetLocation("game", "flint");
        var flint = new ItemIdentity(101, "item", flintCode.ToShortString());
        cache.CacheIdentity(flint, flintCode);

        Assert.True(cache.TryGetIdentity(101, "item", flintCode, out ItemIdentity cached));
        Assert.Equal(flint, cached);
        Assert.False(cache.TryGetIdentity(101, "block", flintCode, out _));
        Assert.False(cache.TryGetIdentity(101, "item", new AssetLocation("game", "stick"), out _));
    }

    [Fact]
    public void DisplayNames_AreNotCachedUntilExplicitlyResolved()
    {
        var cache = new ItemActivityItemMetadataCache();
        var code = new AssetLocation("game", "flint");
        var flint = new ItemIdentity(101, "item", code.ToShortString());
        cache.CacheIdentity(flint, code);

        Assert.Equal(0, cache.DisplayNameCount);
        Assert.False(cache.TryGetDisplayName(flint, out _));

        cache.CacheDisplayName(flint, "Flint");
        Assert.True(cache.TryGetDisplayName(flint, out string displayName));
        Assert.Equal("Flint", displayName);
    }

    [Fact]
    public void Cache_EvictsLeastRecentlyUsedEntries()
    {
        var cache = new ItemActivityItemMetadataCache(capacity: 2);
        var flintCode = new AssetLocation("game", "flint");
        var flint = new ItemIdentity(101, "item", flintCode.ToShortString());
        var stick = new ItemIdentity(102, "item", "game:stick");
        var stone = new ItemIdentity(103, "block", "game:stone");

        cache.CacheIdentity(flint, flintCode);
        cache.CacheIdentity(stick, null);
        Assert.True(cache.TryGetIdentity(101, "item", flintCode, out _));

        cache.CacheIdentity(stone, null);

        Assert.True(cache.TryGetIdentity(101, "item", flintCode, out _));
        Assert.False(cache.TryGetIdentity(102, "item", null, out _));
        Assert.True(cache.TryGetIdentity(103, "block", null, out _));
        Assert.Equal(2, cache.IdentityCount);
    }

    [Fact]
    public void Clear_DropsAllCachedMetadata()
    {
        var cache = new ItemActivityItemMetadataCache();
        var code = new AssetLocation("game", "flint");
        var flint = new ItemIdentity(101, "item", code.ToShortString());
        cache.CacheIdentity(flint, code);
        cache.CacheDisplayName(flint, "Flint");

        cache.Clear();

        Assert.Equal(0, cache.IdentityCount);
        Assert.Equal(0, cache.DisplayNameCount);
    }

    [Fact]
    public void CacheIdentity_DistinguishesDifferentAttributesForSameCode()
    {
        var cache = new ItemActivityItemMetadataCache();
        var lanternCode = new AssetLocation("game", "lantern-large-up");
        var tinBronze = new ItemIdentity(501, "block", lanternCode.ToShortString(), AttributesBase64: "attr-tinbronze");
        var copper = new ItemIdentity(501, "block", lanternCode.ToShortString(), AttributesBase64: "attr-copper");

        cache.CacheIdentity(tinBronze, lanternCode);
        cache.CacheIdentity(copper, lanternCode);

        Assert.True(cache.TryGetIdentity(501, "block", lanternCode, out ItemIdentity cachedTinBronze, "attr-tinbronze"));
        Assert.True(cache.TryGetIdentity(501, "block", lanternCode, out ItemIdentity cachedCopper, "attr-copper"));
        Assert.Equal(tinBronze, cachedTinBronze);
        Assert.Equal(copper, cachedCopper);
        Assert.NotEqual(cachedTinBronze, cachedCopper);
        Assert.False(cache.TryGetIdentity(501, "block", lanternCode, out _, null));
    }
}
