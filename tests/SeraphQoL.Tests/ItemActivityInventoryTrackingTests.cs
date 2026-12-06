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
        var inventory = new FakePlayerInventory("custommodhotbar", 10);

        Assert.True(ItemActivityMonitor.IsTrackedInventory(inventory));
    }

    [Theory]
    [InlineData("xskillshotbar")]
    [InlineData("hunterbaginv")]
    public void IsTrackedInventory_SecondaryHotbar_IsNotTracked(string className)
    {
        var inventory = new FakePlayerInventory(className, 10);

        Assert.False(ItemActivityMonitor.IsTrackedInventory(inventory));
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

    [Theory]
    [InlineData("ground")]
    [InlineData("creative")]
    public void IsTrackedInventory_TransientSystemInventory_IsNotTracked(string className)
    {
        var inventory = new FakePlayerInventory(className, 10);

        Assert.False(ItemActivityMonitor.IsTrackedInventory(inventory));
    }

    [Fact]
    public void IsTrackedInventory_IgnoredClassOverridesModdedPlayerInventory()
    {
        var inventory = new FakePlayerInventory("xskillshotbar", 10);
        var ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "xskillshotbar" };

        Assert.False(ItemActivityMonitor.IsTrackedInventory(inventory, ignored: ignored));
    }

    [Fact]
    public void IsTrackedInventory_AdditionalTrackedClassEnablesNonPlayerInventory()
    {
        var inventory = new FakeInventory("custompouch", 4);
        var additional = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "custompouch" };

        Assert.False(ItemActivityMonitor.IsTrackedInventory(inventory));
        Assert.True(ItemActivityMonitor.IsTrackedInventory(inventory, additionalTracked: additional));
    }

    [Fact]
    public void IsExternalContainerInventory_ModdedPlayerInventory_IsNotExternal()
    {
        var inventory = new FakePlayerInventory("custommodhotbar", 10);

        Assert.False(ItemActivityMonitor.IsExternalContainerInventory(inventory));
    }

    [Fact]
    public void IsExternalContainerInventory_BlockContainer_IsExternal()
    {
        var inventory = new FakeInventory("chest", 8);

        Assert.True(ItemActivityMonitor.IsExternalContainerInventory(inventory));
    }

    [Fact]
    public void ActivitySettleDelay_IsShortEnoughToFeelInstant()
    {
        Assert.InRange(ItemActivityMonitor.ActivitySettleDelayMs, 50, 150);
    }

    [Fact]
    public void HasSettled_ReturnsFalseBeforeDelay_SoQuickSwapsCanFinish()
    {
        const long lastActivityChangeMs = 5_000;

        Assert.False(ItemActivityMonitor.HasSettled(
            lastActivityChangeMs,
            lastActivityChangeMs));

        Assert.False(ItemActivityMonitor.HasSettled(
            lastActivityChangeMs + ItemActivityMonitor.ActivitySettleDelayMs - 1,
            lastActivityChangeMs));
    }

    [Fact]
    public void HasSettled_ReturnsTrueAtAndAfterDelay()
    {
        const long lastActivityChangeMs = 5_000;
        long settledAt = lastActivityChangeMs + ItemActivityMonitor.ActivitySettleDelayMs;

        Assert.True(ItemActivityMonitor.HasSettled(settledAt, lastActivityChangeMs));
        Assert.True(ItemActivityMonitor.HasSettled(settledAt + 1_000, lastActivityChangeMs));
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
