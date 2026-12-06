using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class WorldItemCorrelatorTests
{
    private static readonly ItemIdentity Flint = new(101, "item", "game:flint");
    private static readonly ItemIdentity Stick = new(102, "item", "game:stick");

    [Fact]
    public void TryConsume_MatchesSpawnedDropAtSamePosition()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.True(correlator.TryConsume(Flint, 5, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_MatchesPickupAtSamePosition()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 3, 2, 0, 2, 1000, WorldItemObservationType.PickedUp));

        Assert.True(correlator.TryConsume(Flint, 3, 0, 0, 0, 1200, WorldItemObservationType.PickedUp));
    }

    [Fact]
    public void TryConsume_DoesNotMatchWrongObservationType()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.PickedUp));

        Assert.False(correlator.TryConsume(Flint, 5, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_DoesNotMatchDifferentItem()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Stick, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.False(correlator.TryConsume(Flint, 5, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_DoesNotMatchOutsideRadius()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 4);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 10, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.False(correlator.TryConsume(Flint, 5, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_DoesNotMatchOutsideWindow()
    {
        var correlator = new WorldItemCorrelator(windowMs: 500, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.False(correlator.TryConsume(Flint, 5, 0, 0, 0, 2000, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_PartialWorldQuantityStillCorroboratesAggregatedDelta()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 1, 0, 0, 0, 1000, WorldItemObservationType.Spawned));
        correlator.Observe(new WorldItemObservation(2, Flint, 1, 0, 0, 0, 1050, WorldItemObservationType.Spawned));
        correlator.Observe(new WorldItemObservation(3, Flint, 1, 0, 0, 0, 1100, WorldItemObservationType.Spawned));

        // The monitor may aggregate seven individual drops into a single -7 delta while only
        // three world entities are visible in the window. Partial coverage must still count.
        Assert.True(correlator.TryConsume(Flint, 7, 0, 0, 0, 1200, WorldItemObservationType.Spawned));
        Assert.Equal(0, correlator.PendingCount);
    }

    [Fact]
    public void TryConsume_ConsumesUpToRequestedQuantity()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.True(correlator.TryConsume(Flint, 3, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
        Assert.True(correlator.TryConsume(Flint, 2, 0, 0, 0, 1200, WorldItemObservationType.Spawned));
        Assert.False(correlator.TryConsume(Flint, 1, 0, 0, 0, 1300, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_AggregatesMultipleObservations()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 4, 0, 0, 0, 1000, WorldItemObservationType.Spawned));
        correlator.Observe(new WorldItemObservation(2, Flint, 4, 1, 0, 0, 1050, WorldItemObservationType.Spawned));

        Assert.True(correlator.TryConsume(Flint, 8, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_DoesNotReuseConsumedObservation()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.True(correlator.TryConsume(Flint, 5, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
        Assert.False(correlator.TryConsume(Flint, 5, 0, 0, 0, 1150, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void TryConsume_ConsumesOnlyRequestedQuantity()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 10, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        Assert.True(correlator.TryConsume(Flint, 4, 0, 0, 0, 1100, WorldItemObservationType.Spawned));
        Assert.True(correlator.TryConsume(Flint, 6, 0, 0, 0, 1150, WorldItemObservationType.Spawned));
        Assert.False(correlator.TryConsume(Flint, 1, 0, 0, 0, 1200, WorldItemObservationType.Spawned));
    }

    [Fact]
    public void Prune_RemovesExpiredObservations()
    {
        var correlator = new WorldItemCorrelator(windowMs: 500, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));
        Assert.Equal(1, correlator.PendingCount);

        correlator.Prune(2000);

        Assert.Equal(0, correlator.PendingCount);
    }

    [Fact]
    public void Clear_RemovesAllObservations()
    {
        var correlator = new WorldItemCorrelator(windowMs: 1000, radius: 8);
        correlator.Observe(new WorldItemObservation(1, Flint, 5, 0, 0, 0, 1000, WorldItemObservationType.Spawned));

        correlator.Clear();

        Assert.Equal(0, correlator.PendingCount);
    }
}
