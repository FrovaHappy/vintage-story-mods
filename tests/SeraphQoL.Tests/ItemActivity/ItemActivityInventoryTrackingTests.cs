using SeraphQoL.Client;
using SeraphQoL.Inventory.ItemEvents;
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
        var inventory = new FakePlayerInventory("custommodhotbar", 10);

        Assert.True(ItemTrackingMonitor.IsTrackedInventory(inventory));
    }

    [Theory]
    [InlineData("xskillshotbar")]
    [InlineData("hunterbaginv")]
    public void IsTrackedInventory_SecondaryHotbar_IsNotTracked(string className)
    {
        var inventory = new FakePlayerInventory(className, 10);

        Assert.False(ItemTrackingMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsTrackedInventory_ExternalContainer_IsNotTracked()
    {
        var inventory = new FakeInventory("chest", 8);

        Assert.False(ItemTrackingMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsTrackedInventory_KnownVanillaClassOnNonPlayerInventory_RemainsTracked()
    {
        var inventory = new FakeInventory(GlobalConstants.hotBarInvClassName, 10);

        Assert.True(ItemTrackingMonitor.IsTrackedInventory(inventory));
    }

    [Theory]
    [InlineData("ground")]
    [InlineData("creative")]
    public void IsTrackedInventory_TransientSystemInventory_IsNotTracked(string className)
    {
        var inventory = new FakePlayerInventory(className, 10);

        Assert.False(ItemTrackingMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsTrackedInventory_IgnoredClassOverridesModdedPlayerInventory()
    {
        var inventory = new FakePlayerInventory("xskillshotbar", 10);
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "xskillshotbar" };

        Assert.False(ItemTrackingMonitor.IsTrackedInventory(inventory, ignored: ignored));
    }

    [Fact]
    public void IsTrackedInventory_AdditionalTrackedClassEnablesNonPlayerInventory()
    {
        var inventory = new FakeInventory("custompouch", 4);
        var additional = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "custompouch" };

        Assert.False(ItemTrackingMonitor.IsTrackedInventory(inventory));
        Assert.True(ItemTrackingMonitor.IsTrackedInventory(inventory, additionalTracked: additional));
    }

    [Fact]
    public void IsExternalContainerInventory_ModdedPlayerInventory_IsNotExternal()
    {
        var inventory = new FakePlayerInventory("custommodhotbar", 10);

        Assert.False(ItemTrackingMonitor.IsExternalContainerInventory(inventory));
    }

    [Fact]
    public void IsExternalContainerInventory_BlockContainer_IsExternal()
    {
        var inventory = new FakeInventory("chest", 8);

        Assert.True(ItemTrackingMonitor.IsExternalContainerInventory(inventory));
    }

    [Theory]
    [InlineData("comerciantessell")]
    [InlineData("COMERCIANTESBUY")]
    [InlineData("comercianteswanted")]
    [InlineData("comerciantescart")]
    public void TemporaryTraderSlotsAreNeverContainers(string name)
    {
        Assert.False(ItemTrackingMonitor.IsExternalContainerInventory(new FakeInventory(name, 5)));
    }

    [Fact]
    public void BloomeryInputsAreRealButResultIsPreviewOnly()
    {
        Assert.True(ItemTrackingMonitor.IsExternalContainerInventory(new FakeInventory("bloomerymenu", 5)));
        Assert.False(ItemTrackingMonitor.IsExternalContainerInventory(
            new InventoryGeneric(1, "seraphqol-bloomery-preview", null!, null)));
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
