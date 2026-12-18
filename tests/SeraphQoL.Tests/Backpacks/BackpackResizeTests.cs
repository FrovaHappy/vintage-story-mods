using SeraphQoL.Backpacks;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BackpackResizeTests
{
    [Theory]
    [InlineData("slot-0", true, 0)]
    [InlineData("slot-15", true, 15)]
    [InlineData("slot-", false, -1)]
    [InlineData("other-3", false, -1)]
    [InlineData(null, false, -1)]
    public void TryParseSlotKeyIndex_ParsesBagSlotKeysSafely(string? key, bool expectedOk, int expectedIndex)
    {
        bool ok = BackpackCapacityCalculator.TryParseSlotKeyIndex(key, out int idx);
        Assert.Equal(expectedOk, ok);
        if (expectedOk)
        {
            Assert.Equal(expectedIndex, idx);
        }
    }

    [Fact]
    public void ExtractOverflowAndSyncSlots_ExpandsExistingBagWithoutTouchingExistingItems()
    {
        var slotsTree = new TreeAttribute();
        var item = new Item { Code = new AssetLocation("game:stick") };
        for (int i = 0; i < 6; i++)
        {
            slotsTree[$"slot-{i}"] = new ItemstackAttribute(i == 2 ? new ItemStack(item, 5) : null);
        }

        List<ItemStack> overflow = BackpackAssetsService.ExtractOverflowAndSyncSlots(slotsTree, 12);

        Assert.Empty(overflow);
        for (int i = 0; i < 12; i++)
        {
            Assert.True(slotsTree.HasAttribute($"slot-{i}"));
        }

        var preserved = slotsTree["slot-2"]?.GetValue() as ItemStack;
        Assert.NotNull(preserved);
        Assert.Equal(5, preserved!.StackSize);
        Assert.Null(slotsTree["slot-11"]?.GetValue());
    }

    [Fact]
    public void ExtractOverflowAndSyncSlots_ExtractsOverflowItemsAndRemovesAllTrailingKeysOnShrink()
    {
        var slotsTree = new TreeAttribute();
        var item = new Item { Code = new AssetLocation("game:stick") };
        for (int i = 0; i < 12; i++)
        {
            ItemStack? stack = i switch
            {
                1 => new ItemStack(item, 4),
                7 => new ItemStack(item, 3),
                10 => new ItemStack(item, 9),
                _ => null
            };
            slotsTree[$"slot-{i}"] = new ItemstackAttribute(stack);
        }

        List<ItemStack> overflow = BackpackAssetsService.ExtractOverflowAndSyncSlots(slotsTree, 6);

        Assert.Equal(2, overflow.Count);
        Assert.Contains(overflow, s => s.StackSize == 3);
        Assert.Contains(overflow, s => s.StackSize == 9);

        var kept = slotsTree["slot-1"]?.GetValue() as ItemStack;
        Assert.NotNull(kept);
        Assert.Equal(4, kept!.StackSize);

        for (int i = 0; i < 6; i++)
        {
            Assert.True(slotsTree.HasAttribute($"slot-{i}"));
        }
        for (int i = 6; i < 12; i++)
        {
            Assert.False(slotsTree.HasAttribute($"slot-{i}"));
        }
    }
}
