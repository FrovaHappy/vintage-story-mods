using SeraphQoL.Exploration;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ProjectileTrackerTests
{
    [Fact]
    public void ProjectileTrackerState_TracksLandedOnceAndClearsOnRemoval()
    {
        var tracker = new ProjectileTrackerState();
        tracker.Register(101L, "player-1", "Copper Arrow");

        Assert.True(tracker.TryMarkLanded(101L, out TrackedProjectileRecord? record));
        Assert.NotNull(record);
        Assert.Equal("seraphqol-proj-101", record!.WaypointKey);
        Assert.Equal("Copper Arrow", ProjectileWaypointFormatter.FormatTitle(record.ItemName));

        // Second landed check should not re-emit Add packet
        Assert.False(tracker.TryMarkLanded(101L, out _));

        Assert.True(tracker.TryRemove(101L, out TrackedProjectileRecord? removed));
        Assert.Equal("player-1", removed!.OwnerPlayerUid);
        Assert.False(tracker.TryRemove(101L, out _));
    }

    [Fact]
    public void ProjectileTrackerState_PreservesRecordOnChunkUnloadAndExpiresAfterTimeout()
    {
        var tracker = new ProjectileTrackerState();
        tracker.Register(202L, "player-1", "Flint Arrow", createdAtMs: 1000L);
        Assert.True(tracker.TryMarkLanded(202L, out _));

        // Chunk unload should mark unloaded without removing waypoint immediately
        Assert.True(tracker.TryMarkChunkUnloaded(202L));
        Assert.Equal(1, tracker.Count);

        // Before 5 minutes (300_000 ms), nothing expires
        Assert.Empty(tracker.CollectExpired(nowMs: 250_000L, timeoutSeconds: 300));

        // After 5 minutes, expired record is removed and returned
        IReadOnlyList<TrackedProjectileRecord> expired = tracker.CollectExpired(nowMs: 301_000L, timeoutSeconds: 300);
        Assert.Single(expired);
        Assert.Equal("seraphqol-proj-202", expired[0].WaypointKey);
        Assert.Equal(0, tracker.Count);
    }
}
