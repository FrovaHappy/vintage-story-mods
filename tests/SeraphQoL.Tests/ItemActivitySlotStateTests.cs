using System.Diagnostics;
using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public class ItemActivitySlotStateTests
{
    private static readonly ItemIdentity Flint = new(101, "item", "game:flint");
    private static readonly ItemIdentity Stick = new(102, "item", "game:stick");
    private static readonly ItemIdentity Pickaxe = new(201, "item", "game:pickaxe-copper");

    private static readonly ItemActivitySlotKey Backpack0 = new("backpack", 0);
    private static readonly ItemActivitySlotKey Backpack1 = new("backpack", 1);
    private static readonly ItemActivitySlotKey Hotbar0 = new("hotbar", 0);
    private static readonly ItemActivitySlotKey Mouse0 = new("mouse", 0);

    [Fact]
    public void ConsumeDeltas_WhenItemMovesBetweenSlots_ProducesZeroDeltas()
    {
        var state = new ItemActivitySlotState();
        state.Seed([
            new InventorySlotSnapshot("backpack", 0, Flint, 10),
            new InventorySlotSnapshot("backpack", 1, default, 0)
        ]);

        state.SetSlot(Backpack0, default, 0);
        state.SetSlot(Backpack1, Flint, 10);

        Assert.Empty(state.ConsumeDeltas(isExternalContainerOpen: false));
    }

    [Fact]
    public void ConsumeDeltas_DistinguishesInventoriesByInventoryId()
    {
        var state = new ItemActivitySlotState();
        state.Seed([
            new InventorySlotSnapshot("backpack-uid-1", 0, Flint, 10),
            new InventorySlotSnapshot("backpack-uid-2", 0, default, 0)
        ]);

        state.SetSlot(new ItemActivitySlotKey("backpack-uid-1", 0), default, 0);
        state.SetSlot(new ItemActivitySlotKey("backpack-uid-2", 0), Flint, 10);

        Assert.Empty(state.ConsumeDeltas(isExternalContainerOpen: false));
    }

    [Fact]
    public void ConsumeDeltas_WhenStackIsSplit_ProducesZeroDeltas()
    {
        var state = new ItemActivitySlotState();
        state.Seed([new InventorySlotSnapshot("backpack", 0, Flint, 32)]);

        state.SetSlot(Backpack0, Flint, 16);
        state.SetSlot(Mouse0, Flint, 16);

        Assert.Empty(state.ConsumeDeltas(isExternalContainerOpen: false));
    }

    [Fact]
    public void ConsumeDeltas_WhenSlotsAreSwapped_ProducesZeroDeltas()
    {
        var state = new ItemActivitySlotState();
        state.Seed([
            new InventorySlotSnapshot("backpack", 0, Flint, 10),
            new InventorySlotSnapshot("backpack", 1, Stick, 5)
        ]);

        state.SetSlot(Backpack0, Stick, 5);
        state.SetSlot(Backpack1, Flint, 10);

        Assert.Empty(state.ConsumeDeltas(isExternalContainerOpen: false));
    }

    [Fact]
    public void ConsumeDeltas_WhenItemIsHeldOnCursor_ProducesZeroDeltas()
    {
        var state = new ItemActivitySlotState();
        state.Seed([new InventorySlotSnapshot("hotbar", 0, Stick, 4)]);

        state.SetSlot(Hotbar0, default, 0);
        state.SetSlot(Mouse0, Stick, 4);

        Assert.Empty(state.ConsumeDeltas(isExternalContainerOpen: false));
    }

    [Fact]
    public void ConsumeDeltas_WhenNewItemIsPickedUp_EmitsPickedUpDelta()
    {
        var state = new ItemActivitySlotState();
        state.Seed([]);

        state.SetSlot(Hotbar0, Stick, 5);

        ItemActivityDelta delta = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: false));
        Assert.Equal(Stick, delta.Item);
        Assert.Equal(5, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.PickedUp, delta.ActivityType);
        Assert.Equal(5, delta.TotalRemainingInPossession);
    }

    [Fact]
    public void ConsumeDeltas_WhenItemIsDropped_EmitsDroppedDelta()
    {
        var state = new ItemActivitySlotState();
        state.Seed([new InventorySlotSnapshot("hotbar", 0, Flint, 10)]);

        state.SetSlot(Hotbar0, default, 0);

        ItemActivityDelta delta = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: false));
        Assert.Equal(Flint, delta.Item);
        Assert.Equal(10, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.Dropped, delta.ActivityType);
        Assert.Equal(0, delta.TotalRemainingInPossession);
    }

    [Fact]
    public void ConsumeDeltas_WhenContainerIsOpen_UsesContainerActivityTypes()
    {
        var state = new ItemActivitySlotState();
        state.Seed([]);

        state.SetSlot(Backpack0, Flint, 7);
        ItemActivityDelta retrieved = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: true));
        Assert.Equal(ItemActivityType.RetrievedFromContainer, retrieved.ActivityType);
        Assert.Equal(7, retrieved.TotalRemainingInPossession);

        state.SetSlot(Backpack0, default, 0);
        ItemActivityDelta stored = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: true));
        Assert.Equal(ItemActivityType.StoredInContainer, stored.ActivityType);
        Assert.Equal(0, stored.TotalRemainingInPossession);
    }

    [Fact]
    public void ConsumeDeltas_WhenContainerCloses_TrackingContinuesAndHistoryIsNotCleared()
    {
        var state = new ItemActivitySlotState();
        var tracker = new ItemActivityTracker(capacity: 10);
        state.Seed([new InventorySlotSnapshot("hotbar", 0, Flint, 10)]);

        state.SetSlot(Hotbar0, default, 0);
        ItemActivityDelta stored = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: true));
        tracker.RecordActivity(
            stored.Item,
            "Flint",
            stored.QuantityDelta,
            stored.ActivityType,
            timestampMs: 1000,
            stored.TotalRemainingInPossession);

        state.SetSlot(Backpack0, Stick, 4);
        ItemActivityDelta pickedUp = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: false));
        tracker.RecordActivity(
            pickedUp.Item,
            "Stick",
            pickedUp.QuantityDelta,
            pickedUp.ActivityType,
            timestampMs: 2000,
            pickedUp.TotalRemainingInPossession);

        Assert.Equal(2, tracker.GetHistory().Count);
    }

    [Fact]
    public void ConsumeDeltas_WhenSlotChangesMultipleTimesInOneTick_EmitsNetDelta()
    {
        var state = new ItemActivitySlotState();
        state.Seed([new InventorySlotSnapshot("hotbar", 0, Flint, 10)]);

        state.SetSlot(Hotbar0, Flint, 4);
        state.SetSlot(Hotbar0, Flint, 12);
        state.SetSlot(Hotbar0, Flint, 7);

        ItemActivityDelta delta = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: false));
        Assert.Equal(Flint, delta.Item);
        Assert.Equal(3, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.Dropped, delta.ActivityType);
        Assert.Equal(7, delta.TotalRemainingInPossession);
    }

    [Fact]
    public void ConsumeDeltas_WhenOnlyDurabilityChanges_ProducesZeroDeltas()
    {
        var state = new ItemActivitySlotState();
        state.Seed([new InventorySlotSnapshot("hotbar", 0, Pickaxe, 1, Durability: 100)]);

        state.SetSlot(Hotbar0, Pickaxe, 1, durability: 99);

        Assert.Empty(state.ConsumeDeltas(isExternalContainerOpen: false));
    }

    [Fact]
    public void HasPendingDeltas_TracksUnconsumedChangesUntilEmittedOrDiscarded()
    {
        var state = new ItemActivitySlotState();
        state.Seed([new InventorySlotSnapshot("hotbar", 0, Flint, 10)]);
        Assert.False(state.HasPendingDeltas);

        state.SetSlot(Hotbar0, Flint, 7);
        Assert.True(state.HasPendingDeltas);
        Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: false));
        Assert.False(state.HasPendingDeltas);

        state.SetSlot(Hotbar0, Stick, 2);
        Assert.True(state.HasPendingDeltas);
        state.DiscardPendingDeltas();
        Assert.False(state.HasPendingDeltas);
    }

    [Fact]
    public void RemoveMissing_RemovesSlotsThatDisappearedDuringFullScan()
    {
        var state = new ItemActivitySlotState();
        state.Seed([
            new InventorySlotSnapshot("backpack", 0, Flint, 10),
            new InventorySlotSnapshot("backpack", 1, Stick, 5)
        ]);

        state.RemoveMissing(new HashSet<ItemActivitySlotKey> { Backpack0 });

        ItemActivityDelta delta = Assert.Single(state.ConsumeDeltas(isExternalContainerOpen: false));
        Assert.Equal(Stick, delta.Item);
        Assert.Equal(5, delta.QuantityDelta);
        Assert.Equal(ItemActivityType.Dropped, delta.ActivityType);
    }

    [Fact]
    public void Stress_200SlotsAnd1000Changes_RemainsFastAndConsistent()
    {
        const int slotCount = 200;
        const int changeCount = 1000;
        var state = new ItemActivitySlotState();
        var expected = new Dictionary<ItemIdentity, int>();
        var slotQuantities = new int[slotCount];
        var slotItems = new ItemIdentity[slotCount];

        for (int i = 0; i < slotCount; i++)
        {
            state.SetSlot(new ItemActivitySlotKey("backpack", i), default, 0);
        }
        state.DiscardPendingDeltas();

        var stopwatch = Stopwatch.StartNew();
        for (int i = 0; i < changeCount; i++)
        {
            int slotId = i % slotCount;
            ItemIdentity item = (i / 2) % 2 == 0 ? Flint : Stick;
            int quantity = (i % 5) + 1;
            if (slotQuantities[slotId] > 0)
            {
                ItemIdentity previousItem = slotItems[slotId];
                expected[previousItem] = expected.GetValueOrDefault(previousItem) - slotQuantities[slotId];
            }

            expected[item] = expected.GetValueOrDefault(item) + quantity;
            slotQuantities[slotId] = quantity;
            slotItems[slotId] = item;
            state.SetSlot(new ItemActivitySlotKey("backpack", slotId), item, quantity);
        }

        IReadOnlyList<ItemActivityDelta> deltas = state.ConsumeDeltas(isExternalContainerOpen: false);
        stopwatch.Stop();

        Assert.True(stopwatch.ElapsedMilliseconds < 2000, $"Stress test took {stopwatch.ElapsedMilliseconds}ms.");
        Assert.Equal(2, deltas.Count);
        Assert.Equal(expected.GetValueOrDefault(Flint), deltas.Single(d => d.Item == Flint).QuantityDelta);
        Assert.Equal(expected.GetValueOrDefault(Stick), deltas.Single(d => d.Item == Stick).QuantityDelta);
    }
}
