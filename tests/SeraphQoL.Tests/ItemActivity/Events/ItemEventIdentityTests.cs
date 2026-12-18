using SeraphQoL.Inventory.ItemEvents;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemEventIdentityTests
{
    [Fact]
    public void ItemKey_WithSameFields_AreEqualAndHashEqual()
    {
        var a = new ItemKey("101", "item", "game:flint", "");
        var b = new ItemKey("101", "item", "game:flint", "");

        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void ItemKey_CanBeUsedAsDictionaryKey()
    {
        var totals = new Dictionary<ItemKey, int> { [ItemEventFixtures.Flint] = 7 };

        Assert.True(totals.TryGetValue(new ItemKey("101", "item", "game:flint", ""), out var total));
        Assert.Equal(7, total);
    }

    [Theory]
    [InlineData("999", "item", "game:flint", "")]
    [InlineData("101", "block", "game:flint", "")]
    [InlineData("101", "item", "game:other", "")]
    [InlineData("101", "item", "game:flint", "variant")]
    public void ItemKey_WhenAnyIdentityFieldDiffers_IsNotEqual(string itemId, string itemClass, string code, string variants)
    {
        var different = new ItemKey(itemId, itemClass, code, variants);

        Assert.NotEqual(ItemEventFixtures.Flint, different);
    }

    [Theory]
    [InlineData("", "item", "game:flint")]
    [InlineData("101", "", "game:flint")]
    [InlineData("101", "item", "")]
    [InlineData("101", "item", "   ")]
    [InlineData(null, "item", "game:flint")]
    public void ItemKey_IsValid_RequiresIdClassAndCode(string? itemId, string? itemClass, string? code)
    {
        var key = new ItemKey(itemId!, itemClass!, code!, "");

        Assert.False(key.IsValid);
    }

    [Fact]
    public void ItemKey_IsValid_AllowsEmptyVariantAttributes()
    {
        Assert.True(ItemEventFixtures.Flint.IsValid);
        Assert.True(new ItemKey("101", "item", "game:flint", "").IsValid);
    }

    [Fact]
    public void ItemStackState_IsSeparateFromIdentity()
    {
        // Same stable key, different mutable state (durability, temperature,
        // backpack contents, placed addons): identity must not change.
        var keyA = new ItemKey("201", "item", "game:backpack-wood", "");
        var keyB = new ItemKey("201", "item", "game:backpack-wood", "");
        var stateA = new ItemStackState(100, 300f, "{\"slot\":1}", null);
        var stateB = new ItemStackState(42, 250f, "{\"slot\":2}", "{\"shield\":true}");

        Assert.Equal(keyA, keyB);
        Assert.NotEqual(stateA, stateB);
    }

    [Fact]
    public void ItemEvent_HasNoTotalAfter_TotalsBelongToProjections()
    {
        Assert.Null(typeof(ItemEvent).GetProperty("TotalAfter"));
        Assert.Null(typeof(ItemObservation).GetProperty("TotalAfter"));
        Assert.NotNull(typeof(ItemHistoryEntry).GetProperty("TotalAfter"));
    }
}
