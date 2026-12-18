using SeraphQoL.Inventory;
using Vintagestory.API.Common;
using Xunit;

namespace SeraphQoL.Tests;

public class SlotProtectionPolicyTests
{
    private sealed class ItemSlotBagContentWithWildcardMatch(object? config) : ItemSlot(null!)
    {
        public object? Config { get; } = config;
    }

    private sealed class ItemSlotToolBagContent : ItemSlot
    {
        public ItemSlotToolBagContent() : base(null!) { }
        public object Config => throw new InvalidOperationException("Config not yet loaded");
    }

    private sealed class BagConfig(bool allowed)
    {
        public readonly bool CanHoldWildcards = allowed;
    }

    [Fact]
    public void OnlyRecognizedBagSlotsRequireWildcardPermission()
    {
        Assert.False(SlotProtectionPolicy.IsRestrictedWildcardSlot(new ItemSlot(null!)));
        Assert.False(SlotProtectionPolicy.IsRestrictedWildcardSlot(
            new ItemSlotBagContentWithWildcardMatch(new BagConfig(true))));
        Assert.True(SlotProtectionPolicy.IsRestrictedWildcardSlot(
            new ItemSlotBagContentWithWildcardMatch(new { CanHoldWildcards = false })));
    }

    [Fact]
    public void UnreadableBagPermissionsProtectContentsFromAutomaticMoves()
    {
        Assert.True(SlotProtectionPolicy.IsRestrictedWildcardSlot(new ItemSlotToolBagContent()));
        Assert.True(SlotProtectionPolicy.IsRestrictedWildcardSlot(new ItemSlotBagContentWithWildcardMatch(null)));
        Assert.True(SlotProtectionPolicy.IsRestrictedWildcardSlot(new ItemSlotBagContentWithWildcardMatch(new object())));
        Assert.True(SlotProtectionPolicy.IsRestrictedWildcardSlot(
            new ItemSlotBagContentWithWildcardMatch(new { CanHoldWildcards = "true" })));
    }
}
