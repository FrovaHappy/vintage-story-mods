using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class EquipLightPlannerTests
{
    [Fact]
    public void PlanEquip_SelectsBrightestUnlockedCandidate_PreferringBackpackOnTie()
    {
        var candidates = new List<LightSourceCandidate>
        {
            new("hotbar", 2, "game:torch-basic-lit", 14, 5, 7, false),
            new("backpack", 4, "game:lantern-copper-up", 18, 5, 4, false),
            new("backpack", 5, "game:lantern-iron-up", 18, 5, 2, true),
            new("hotbar", 6, "game:lantern-brass-up", 18, 5, 4, false)
        };

        EquipLightDecision? decision = EquipLightPlanner.PlanEquip(
            candidates,
            targetInventoryClass: "hotbar",
            targetSlotIndex: 10,
            currentTargetItemCode: null,
            previousSwap: null);

        Assert.NotNull(decision);
        Assert.False(decision!.IsRestore);
        Assert.Equal("backpack", decision.SourceInventoryClass);
        Assert.Equal(4, decision.SourceSlotIndex);
        Assert.Equal("hotbar", decision.TargetInventoryClass);
        Assert.Equal(10, decision.TargetSlotIndex);
    }

    [Fact]
    public void PlanEquip_WhenTargetAlreadyHoldsPreviousLight_RestoresPreviousSlot()
    {
        var candidates = new List<LightSourceCandidate>
        {
            new("backpack", 4, "game:torch-basic-lit", 14, 5, 7, false),
            new("hotbar", 10, "game:lantern-copper-up", 18, 5, 4, false)
        };
        var previous = new EquipLightSwapState("backpack", 4, "hotbar", 10, "game:lantern-copper-up");

        EquipLightDecision? decision = EquipLightPlanner.PlanEquip(
            candidates,
            targetInventoryClass: "hotbar",
            targetSlotIndex: 10,
            currentTargetItemCode: "game:lantern-copper-up",
            previousSwap: previous);

        Assert.NotNull(decision);
        Assert.True(decision!.IsRestore);
        Assert.Equal("backpack", decision.SourceInventoryClass);
        Assert.Equal(4, decision.SourceSlotIndex);
        Assert.Equal("hotbar", decision.TargetInventoryClass);
        Assert.Equal(10, decision.TargetSlotIndex);
    }

    [Fact]
    public void PlanEquip_WhenTargetAlreadyHoldsBrightestAndNoPreviousSwap_ReturnsNull()
    {
        var candidates = new List<LightSourceCandidate>
        {
            new("hotbar", 10, "game:lantern-copper-up", 18, 5, 4, false),
            new("backpack", 0, "game:torch-basic-lit", 14, 5, 7, false)
        };

        EquipLightDecision? decision = EquipLightPlanner.PlanEquip(
            candidates,
            targetInventoryClass: "hotbar",
            targetSlotIndex: 10,
            currentTargetItemCode: "game:lantern-copper-up",
            previousSwap: null);

        Assert.Null(decision);
    }
}
