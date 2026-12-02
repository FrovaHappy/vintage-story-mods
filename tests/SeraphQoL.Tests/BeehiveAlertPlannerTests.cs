using SeraphQoL.Visuals;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class BeehiveAlertPlannerTests
{
    [Fact]
    public void FindNearest_ReturnsClosestHiveInsideRadiusAndVerticalRange()
    {
        var player = new WorldPoint3(0, 64, 0);
        WorldPoint3[] hives =
        [
            new(10, 64, 0),
            new(3, 64, 4),
            new(2, 90, 0)
        ];

        BeehiveAlert? alert = BeehiveAlertPlanner.FindNearest(player, hives, radius: 12, verticalRange: 6);

        Assert.NotNull(alert);
        Assert.Equal(5.0, alert!.Distance, 3);
    }

    [Fact]
    public void FindNearest_IgnoresHivesOutsideHorizontalRadius()
    {
        var player = new WorldPoint3(0, 64, 0);
        WorldPoint3[] hives = [new(20, 64, 0), new(0, 64, 20)];

        BeehiveAlert? alert = BeehiveAlertPlanner.FindNearest(player, hives, radius: 12, verticalRange: 6);

        Assert.Null(alert);
    }

    [Fact]
    public void FindNearest_IgnoresHivesOutsideVerticalRange()
    {
        var player = new WorldPoint3(0, 64, 0);
        WorldPoint3[] hives = [new(1, 75, 1)];

        BeehiveAlert? alert = BeehiveAlertPlanner.FindNearest(player, hives, radius: 12, verticalRange: 6);

        Assert.Null(alert);
    }

    [Fact]
    public void FindNearest_CloserHiveProducesStrongerIntensity()
    {
        var player = new WorldPoint3(0, 64, 0);
        BeehiveAlert near = BeehiveAlertPlanner.FindNearest(player, [new(2, 64, 0)], 12, 6)!;
        BeehiveAlert far = BeehiveAlertPlanner.FindNearest(player, [new(10, 64, 0)], 12, 6)!;

        Assert.True(near.Intensity > far.Intensity);
        Assert.InRange(near.Intensity, 0.0, 1.0);
        Assert.InRange(far.Intensity, 0.0, 1.0);
    }

    [Fact]
    public void State_StaysVisibleDuringCooldownAndHidesAfterwards()
    {
        var state = new BeehiveAlertState();
        var alert = new BeehiveAlert(4.0, 0.8);

        Assert.True(state.Update(nowMs: 1000, alert, lingerMs: 3000));
        Assert.True(state.IsVisible);

        Assert.True(state.Update(nowMs: 3000, detected: null, lingerMs: 3000));
        Assert.True(state.IsVisible);

        Assert.False(state.Update(nowMs: 4500, detected: null, lingerMs: 3000));
        Assert.False(state.IsVisible);
        Assert.Null(state.Current);
    }

    [Fact]
    public void State_RefreshWhileNearby_ExtendsVisibility()
    {
        var state = new BeehiveAlertState();
        var alert = new BeehiveAlert(4.0, 0.8);

        Assert.True(state.Update(1000, alert, 3000));
        Assert.True(state.Update(2500, alert, 3000));
        Assert.True(state.Update(5000, detected: null, lingerMs: 3000));
        Assert.False(state.Update(6000, detected: null, lingerMs: 3000));
    }

    [Fact]
    public void State_Reset_HidesImmediately()
    {
        var state = new BeehiveAlertState();
        state.Update(1000, new BeehiveAlert(2.0, 0.9), 3000);

        state.Reset();

        Assert.False(state.IsVisible);
        Assert.Null(state.Current);
    }

    [Fact]
    public void Pulse_FarHiveUsesLongerPeriodThanNearHive()
    {
        double farPeriod = BeehiveAlertPulse.PeriodMs(0.25);
        double nearPeriod = BeehiveAlertPulse.PeriodMs(1.0);

        Assert.True(farPeriod > nearPeriod);
        Assert.Equal(BeehiveAlertPulse.FarPeriodMs, farPeriod, 3);
        Assert.Equal(BeehiveAlertPulse.NearPeriodMs, nearPeriod, 3);
    }

    [Fact]
    public void Animator_AdvancesContinuouslyWhenIntensityChanges()
    {
        var animator = new BeehiveHudAnimator();

        BeehivePulseFrame first = animator.Advance(0, 1.0);
        double phaseBefore = animator.Phase;
        BeehivePulseFrame second = animator.Advance(20, 0.4);

        Assert.NotEqual(first.BeeAlpha, second.BeeAlpha);
        Assert.True(animator.Phase > phaseBefore);
        Assert.True(animator.Phase - phaseBefore < 0.1);
    }

    [Fact]
    public void Animator_PulseCircleFadesToTransparentAtFullScale()
    {
        var animator = new BeehiveHudAnimator();
        double period = BeehiveAlertPulse.PeriodMs(1.0);

        animator.Advance(0, 1.0);
        BeehivePulseFrame frame = animator.Advance((long)(period - 1.0), 1.0);

        Assert.True(frame.PulseAlpha <= 0.01);
        Assert.True(frame.PulseScale > BeehiveHudAnimator.PulseStartScale);
    }

    [Fact]
    public void Animator_ResetRestartsFromFullBee()
    {
        var animator = new BeehiveHudAnimator();

        animator.Advance(0, 1.0);
        animator.Advance(300, 1.0);
        Assert.True(animator.Phase > 0.0);

        animator.Reset();
        Assert.Equal(0.0, animator.Phase, 3);

        BeehivePulseFrame restarted = animator.Advance(1000, 1.0);

        Assert.Equal(1.0, restarted.BeeAlpha, 3);
        Assert.True(restarted.PulseAlpha > 0.0);
    }
}
