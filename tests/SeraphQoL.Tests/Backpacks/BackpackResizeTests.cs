using SeraphQoL.Backpacks;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BackpackResizeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EquippedResizeDefersDropsAndRestoresBagOnFailure(bool commit)
    {
        var item = new Item { Code = new AssetLocation("game:stick") };
        var bag = new ItemStack(item, 1);
        var slots = new TreeAttribute();
        slots["slot-17"] = new ItemstackAttribute(new ItemStack(item, 7));
        var tree = new TreeAttribute();
        tree["slots"] = slots;
        bag.Attributes["backpack"] = tree;
        var resize = new BackpackResize();
        int dropped = 0;
        resize.Capture(bag);
        var overflow = BackpackAssetsService.ExtractOverflowAndSyncHeldBag(bag, 12, null);
        resize.Defer(() => dropped += Assert.Single(overflow).StackSize);
        Assert.Equal(0, dropped);
        if (!commit) resize.Restore();
        resize.Finish();
        resize.Finish();
        Assert.Equal(commit ? 7 : 0, dropped);
        Assert.Equal(!commit, bag.Attributes.GetTreeAttribute("backpack").GetTreeAttribute("slots").HasAttribute("slot-17"));
    }

    [Fact]
    public void ShrinkWithoutDestinationPreservesOverflowUntilPlayerIsReady()
    {
        var slots = new TreeAttribute();
        var item = new Item { Code = new AssetLocation("game:stick") };
        slots["slot-17"] = new ItemstackAttribute(new ItemStack(item, 7));
        Assert.Empty(BackpackAssetsService.ExtractOverflowAndSyncSlots(slots, 12, canDrop: false));
        Assert.True(slots.HasAttribute("slot-17"));
        Assert.Equal(7, Assert.Single(BackpackAssetsService.ExtractOverflowAndSyncSlots(slots, 12)).StackSize);
        Assert.Empty(BackpackAssetsService.ExtractOverflowAndSyncSlots(slots, 12));
    }

    [Fact]
    public void IntegratedReplicaCopiesAbsoluteCapacityOnlyOnce()
    {
        var item = new Item { Code = new AssetLocation("game:leatherbackpack"),
            Attributes = JsonObject.FromJson("{\"backpack\":{\"quantitySlots\":12}}") };
        var slots = new Dictionary<string, int> { ["game:leatherbackpack"] = 18 };
        Assert.True(BackpackAssetsService.MirrorCapacity(item, slots));
        Assert.Equal(18, item.Attributes["backpack"]["quantitySlots"].AsInt());
        Assert.False(BackpackAssetsService.MirrorCapacity(item, slots));
        Assert.False(BackpackAssetsService.MirrorCapacity(item, new Dictionary<string, int>()));
    }

    [Fact]
    public void FailedClientRefreshAllowsSamePolicyToBeRetried()
    {
        var registry = new SeraphQoL.Policy.SharedStateRegistry();
        var next = SeraphQoL.Policy.SharedPolicy.Vanilla with { Version = 5 };
        int attempts = 0;
        registry.PolicyChanged += _ => { if (++attempts == 1) throw new InvalidOperationException(); };
        Assert.Throws<InvalidOperationException>(() => registry.TryApplySnapshot(next));
        Assert.True(registry.TryApplySnapshot(next));
        Assert.False(registry.TryApplySnapshot(next));
    }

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
