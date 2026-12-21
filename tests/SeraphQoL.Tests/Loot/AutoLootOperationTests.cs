using HarmonyLib;
using SeraphQoL.Loot;
using SeraphQoL.Network;
using SeraphQoL.Patches;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AutoLootOperationTests
{
    [Fact]
    public void ReachUsesNearestCarcassSurfaceAndRejectsOtherDimensions()
    {
        var actor = new EntityPos(100, 10, 100);
        var eye = new Vec3d(0, 1.5, 0);
        var target = new EntityPos(106, 10, 100);
        var box = new Cuboidf(-1, 0, -1, 1, 2, 1);
        Assert.True(AutoLootCoordinator.InReach(actor, eye, target, box, 5));
        Assert.False(AutoLootCoordinator.InReach(actor, eye, target, box, 4.9f));
        Assert.False(AutoLootCoordinator.InReach(actor, eye, target, null, 5));
        target.Dimension = 1;
        Assert.False(AutoLootCoordinator.InReach(actor, eye, target, box, 5));
    }

    [Theory]
    [InlineData(false, true, AutoLootReason.Completed)]
    [InlineData(true, true, AutoLootReason.Partial)]
    [InlineData(true, false, AutoLootReason.NoDestination)]
    public void OutcomeReflectsActualTransfers(bool remains, bool moved, AutoLootReason expected)
    {
        var attempt = new AutoLootAttempt();
        if (moved) attempt.Looted.Add(new(default, 2));
        attempt.Finish(remains);
        Assert.Equal(expected, attempt.Reason);
        Assert.Equal(moved ? 2 : 0, attempt.Looted.Sum(s => s.Quantity));
    }

    [Fact]
    public void AbandonedAndCompletedInventoriesAreReleasedOnce()
    {
        var pending = new AutoLootDialog();
        int released = 0;
        pending.Defer(1, 0, () => Assert.Fail(), sync => { Assert.True(sync); released++; });
        pending.Defer(2, 50, () => Assert.Fail(), sync => { Assert.False(sync); released++; });
        Assert.Equal(1, released);
        pending.Complete(2, pending.RequestId, false);
        pending.Tick(3000);
        Assert.Equal(2, released);
    }

    [Fact]
    public void UnmatchedRequestExpiresOnceAndCannotAuthorizeLater()
    {
        var gate = new AutoLootGate();
        gate.Observe(42, 1, 0);
        Assert.True(gate.Expire(1));
        Assert.False(gate.Expire(1));
        Assert.Equal(0, gate.Observe(42, 0, 1001));
        Assert.Equal(2, gate.Observe(42, 2, 1002));
        Assert.False(gate.Expire(2));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneOpeningAndOneRequestAuthorizeExactlyOnce(bool requestFirst)
    {
        var gate = new AutoLootGate();
        Assert.Equal(0, gate.Observe(42, requestFirst ? 1 : 0, 0));
        Assert.Equal(1, gate.Observe(42, requestFirst ? 0 : 1, 10));
        Assert.Equal(0, gate.Observe(42, 1, 11));
        Assert.Equal(0, gate.Observe(42, 0, 12));
        Assert.Equal(0, gate.Observe(42, 1, 13));
        Assert.Equal(2, gate.Observe(42, 2, 14));
    }

    [Fact]
    public void CannotReuseExpiredOrDifferentOpening()
    {
        var gate = new AutoLootGate();
        gate.Observe(42, 0, 1);
        Assert.Equal(0, gate.Observe(43, 1, 2));
        Assert.Equal(0, gate.Observe(43, 0, 2000));
        Assert.Equal(0, gate.Observe(43, 2, 4000));
        Assert.Equal(0, gate.Observe(43, 0, 6000));
    }

    [Fact]
    public void OldReplyCannotResolveNewAttemptOnSameBody()
    {
        var dialog = new AutoLootDialog();
        int opened = 0;
        dialog.Defer(10, 0, () => opened++);
        long first = dialog.RequestId;
        dialog.Tick(1600);
        dialog.Defer(10, 1700, () => opened++);
        dialog.Complete(10, first, false);
        dialog.Complete(10, dialog.RequestId, true);
        Assert.Equal(2, opened);
    }

    [Fact]
    public void CorrelationAndPartialOutcomeSurviveWire()
    {
        var request = PacketCodec.RoundTrip(new AutoLootRequestPacket { EntityId = 42, RequestId = 20 });
        var reply = PacketCodec.RoundTrip(new AutoLootCompletedPacket
        {
            RequestId = request.RequestId, EntityId = request.EntityId,
            Reason = AutoLootReason.Partial, HasLeftovers = true
        });
        Assert.Equal(20, reply.RequestId);
        Assert.Equal(42, reply.EntityId);
        Assert.Equal(AutoLootReason.Partial, reply.Reason);
    }

    [Fact]
    public void GameHookRunsAfterRegistrationBeforeDialogCreation()
    {
        var original = typeof(EntityBehaviorHarvestable).GetMethod("OnInteract")!;
        var code = PatchProcessor.GetOriginalInstructions(original, out var generator);
        var patched = SeraphQoLCommonPatches.TranspileHarvestable(code, generator).ToList();
        int hook = patched.FindIndex(i => i.operand is System.Reflection.MethodInfo { Name: "OnHarvestOpened" });
        Assert.True(hook > patched.FindIndex(i => i.operand is System.Reflection.MethodInfo { Name: "OpenInventory" }));
        Assert.True(hook < patched.FindIndex(i => i.operand is System.Reflection.ConstructorInfo c && c.DeclaringType == typeof(GuiDialogCreatureContents)));
    }
}
