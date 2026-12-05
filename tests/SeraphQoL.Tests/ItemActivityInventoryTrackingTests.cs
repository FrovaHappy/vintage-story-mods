using SeraphQoL.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ItemActivityInventoryTrackingTests
{
    [Fact]
    public void IsTrackedInventory_ModdedPlayerInventory_IsTracked()
    {
        var inventory = new FakePlayerInventory("xskillshotbar", 10);

        Assert.True(ItemActivityMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsTrackedInventory_ExternalContainer_IsNotTracked()
    {
        var inventory = new FakeInventory("chest", 8);

        Assert.False(ItemActivityMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsTrackedInventory_KnownVanillaClassOnNonPlayerInventory_RemainsTracked()
    {
        var inventory = new FakeInventory(GlobalConstants.hotBarInvClassName, 10);

        Assert.True(ItemActivityMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsExternalContainerInventory_ModdedPlayerInventory_IsNotExternal()
    {
        var inventory = new FakePlayerInventory("xskillshotbar", 10);

        Assert.False(ItemActivityMonitor.IsExternalContainerInventory(inventory));
    }

    [Fact]
    public void IsExternalContainerInventory_BlockContainer_IsExternal()
    {
        var inventory = new FakeInventory("chest", 8);

        Assert.True(ItemActivityMonitor.IsExternalContainerInventory(inventory));
    }

    private class FakeInventory : InventoryBase
    {
        private readonly ItemSlot[] _slots;

        public FakeInventory(string className, int slotCount)
            : base(className, "test-instance", null!)
        {
            _slots = new ItemSlot[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                _slots[i] = new ItemSlot(this);
            }
        }

        public override int Count => _slots.Length;

        public override ItemSlot this[int slotId]
        {
            get => _slots[slotId];
            set => _slots[slotId] = value;
        }

        public override void FromTreeAttributes(ITreeAttribute tree)
        {
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
        }
    }

    private sealed class FakePlayerInventory : InventoryBasePlayer
    {
        private readonly ItemSlot[] _slots;

        public FakePlayerInventory(string className, int slotCount)
            : base(className, "test-player", null!)
        {
            _slots = new ItemSlot[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                _slots[i] = new ItemSlot(this);
            }
        }

        public override int Count => _slots.Length;

        public override ItemSlot this[int slotId]
        {
            get => _slots[slotId];
            set => _slots[slotId] = value;
        }

        public override void FromTreeAttributes(ITreeAttribute tree)
        {
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
        }
    }
}
