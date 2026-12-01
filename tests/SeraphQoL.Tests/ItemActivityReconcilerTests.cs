using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemActivityReconcilerTests
{
    private static readonly ItemIdentity Flint = new(101, "item", "game:flint");
    private static readonly ItemIdentity Stick = new(102, "item", "game:stick");
    private static readonly ItemIdentity Pickaxe = new(201, "item", "game:pickaxe-copper");

    [Fact]
    public void Reconcile_WhenItemsMoveFromSlotToCursor_ProducesZeroDeltas()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        // Initial snapshot: 32 Flint in backpack slot 0, cursor empty
        var previous = new Dictionary<string, int>
        {
            ["backpack:0"] = 32
        };
        var previousItems = new Dictionary<string, ItemIdentity>
        {
            ["backpack:0"] = Flint
        };

        // Player clicks slot 0: backpack slot 0 becomes 0, cursor slot becomes 32
        var current = new Dictionary<string, int>
        {
            ["backpack:0"] = 0,
            ["mouse:0"] = 32
        };
        var currentItems = new Dictionary<string, ItemIdentity>
        {
            ["backpack:0"] = default,
            ["mouse:0"] = Flint
        };

        // Act
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        // Assert: lifting item to cursor is NOT a drop and NOT a pickup!
        Assert.Empty(deltas);
    }

    [Fact]
    public void Reconcile_WhenStackIsSplitWithRightClick_ProducesZeroDeltas()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        // Initial: 32 Flint in backpack:0
        var previous = new Dictionary<string, int> { ["backpack:0"] = 32 };
        var previousItems = new Dictionary<string, ItemIdentity> { ["backpack:0"] = Flint };

        // Player right clicks: 16 stays in backpack:0, 16 goes to cursor
        var current = new Dictionary<string, int>
        {
            ["backpack:0"] = 16,
            ["mouse:0"] = 16
        };
        var currentItems = new Dictionary<string, ItemIdentity>
        {
            ["backpack:0"] = Flint,
            ["mouse:0"] = Flint
        };

        // Act
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        // Assert: total possession is still 32 -> 0 deltas
        Assert.Empty(deltas);
    }

    [Fact]
    public void Reconcile_WhenPlacingOneByOneFromCursor_ProducesZeroDeltas()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        // Cursor holds 16 Flint
        var previous = new Dictionary<string, int> { ["mouse:0"] = 16 };
        var previousItems = new Dictionary<string, ItemIdentity> { ["mouse:0"] = Flint };

        // Player right clicks on backpack:1 to drop 1 item
        var current = new Dictionary<string, int>
        {
            ["mouse:0"] = 15,
            ["backpack:1"] = 1
        };
        var currentItems = new Dictionary<string, ItemIdentity>
        {
            ["mouse:0"] = Flint,
            ["backpack:1"] = Flint
        };

        // Act
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        // Assert
        Assert.Empty(deltas);
    }

    [Fact]
    public void Reconcile_WhenNewItemIsPickedUpFromWorld_EmitsPickedUpDelta()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        var previous = new Dictionary<string, int>();
        var previousItems = new Dictionary<string, ItemIdentity>();

        // Player walks over 5 sticks -> enters hotbar:2
        var current = new Dictionary<string, int> { ["hotbar:2"] = 5 };
        var currentItems = new Dictionary<string, ItemIdentity> { ["hotbar:2"] = Stick };

        // Act
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        // Assert
        var delta = Assert.Single(deltas);
        Assert.Equal(Stick, delta.Item);
        Assert.Equal(5, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.PickedUp, delta.ActivityType);
        Assert.Equal(5, delta.TotalRemainingInPossession);
    }

    [Fact]
    public void Reconcile_WhenItemLeavesPossessionWithoutContainer_EmitsDroppedDelta()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        // Player had 10 Flint in hotbar:0
        var previous = new Dictionary<string, int> { ["hotbar:0"] = 10 };
        var previousItems = new Dictionary<string, ItemIdentity> { ["hotbar:0"] = Flint };

        // Player throws all 10 out with Q: hotbar:0 is now 0 and cursor is empty
        var current = new Dictionary<string, int> { ["hotbar:0"] = 0 };
        var currentItems = new Dictionary<string, ItemIdentity> { ["hotbar:0"] = default };

        // Act
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        // Assert
        var delta = Assert.Single(deltas);
        Assert.Equal(Flint, delta.Item);
        Assert.Equal(10, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.Dropped, delta.ActivityType);
        Assert.Equal(0, delta.TotalRemainingInPossession);
    }

    [Fact]
    public void Reconcile_WhenExternalContainerIsOpen_CategorizesAsContainerTransfer()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        var previous = new Dictionary<string, int> { ["backpack:0"] = 20 };
        var previousItems = new Dictionary<string, ItemIdentity> { ["backpack:0"] = Flint };

        var current = new Dictionary<string, int> { ["backpack:0"] = 0 };
        var currentItems = new Dictionary<string, ItemIdentity> { ["backpack:0"] = default };

        // Act with chest open
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: true);

        // Assert
        var delta = Assert.Single(deltas);
        Assert.Equal(Flint, delta.Item);
        Assert.Equal(20, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.StoredInContainer, delta.ActivityType);
    }

    [Fact]
    public void Reconcile_WhenSwappingTwoDifferentItems_PreservesBothWithoutFalseDeltas()
    {
        // Arrange
        var reconciler = new ItemActivityReconciler();

        // Slot 0 has 10 Flint, Slot 1 has 5 Sticks
        var previous = new Dictionary<string, int>
        {
            ["hotbar:0"] = 10,
            ["hotbar:1"] = 5
        };
        var previousItems = new Dictionary<string, ItemIdentity>
        {
            ["hotbar:0"] = Flint,
            ["hotbar:1"] = Stick
        };

        // Swapped: Slot 0 has 5 Sticks, Slot 1 has 10 Flint
        var current = new Dictionary<string, int>
        {
            ["hotbar:0"] = 5,
            ["hotbar:1"] = 10
        };
        var currentItems = new Dictionary<string, ItemIdentity>
        {
            ["hotbar:0"] = Stick,
            ["hotbar:1"] = Flint
        };

        // Act
        var deltas = reconciler.ComputeDeltas(previous, previousItems, current, currentItems, isExternalContainerOpen: false);

        // Assert: total possession of Flint is 10, Sticks is 5 -> 0 deltas
        Assert.Empty(deltas);
    }
}
