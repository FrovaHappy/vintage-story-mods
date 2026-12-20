using SeraphQoL.Inventory.ItemEvents;
using Xunit;
using SeraphQoL.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using static SeraphQoL.Tests.ItemEventFixtures;
using static SeraphQoL.Inventory.ItemEvents.ItemObservationDirection;

namespace SeraphQoL.Tests;

public class ActivityResolverTests
{
    private readonly ActivityResolver _resolver = new(new ItemActivityJournal(100));
    private JournalEntry[] Entries => _resolver.Journal.Snapshot();

    private static ItemObservation Nearby(long time, int id, bool uncertain = true) =>
        Obs(time, Flint, 1, World, LeavingPlayer, correlationId: $"entity:{id}") with { NearbyDespawn = uncertain };

    [Fact]
    public void NearbyFallback_RequiresTrackedOutOfRangeAndExcludesCompetingPlayers()
    {
        Assert.True(WorldObserver.IsNearbyCandidate(true, EnumDespawnReason.OutOfRange));
        Assert.False(WorldObserver.IsNearbyCandidate(false, EnumDespawnReason.OutOfRange));
        Assert.False(WorldObserver.IsNearbyCandidate(true, EnumDespawnReason.Expire));
        Assert.True(WorldObserver.CompetingPlayer(16, 2, true));
        Assert.True(WorldObserver.CompetingPlayer(36, 6, true));
        Assert.False(WorldObserver.CompetingPlayer(49, 6, true));
    }

    [Theory]
    [InlineData("POPP OOOPPPO", 4)]
    [InlineData("OPPOOOPP", 7)]
    public void MultiplayerBasaltTrace_OnePickupPerGain(string reasons, int initial)
    {
        int total = initial;
        foreach (char reason in reasons.Replace(" ", ""))
        {
            long t = 45 * total;
            var gain = Obs(t, Flint, 1, Hotbar0, EnteringPlayer) with { PossessionAfter = ++total };
            var source = Nearby(t, total, reason == 'O');
            if (total % 2 == 0) { Send(gain); Send(source); }
            else { Send(source); Send(gain); }
            Send(source);
        }
        Assert.Equal(15 - initial, Entries.Sum(x => x.Activity.Quantity));
        Assert.Equal(15, Entries[^1].PossessionAfter);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void SinglePlayerDiamondTrace_AllElevenGainsCountOnce()
    {
        int total = 4;
        void Gain(long t) => Send(Obs(t, Flint, 1, Hotbar0, EnteringPlayer) with { PossessionAfter = ++total });
        foreach (long t in new[] { 100633, 100656, 100702, 100766 }) Gain(t);
        Send(Nearby(100801, 3113), Nearby(100801, 3114), Nearby(100801, 3115),
            Nearby(100801, 3112, false), Nearby(100802, 3116, false));
        foreach (long t in new[] { 100802, 100833, 100867, 100944, 100977 }) Gain(t);
        Send(Nearby(101010, 3117), Nearby(101010, 3118), Nearby(101010, 3119, false),
            Nearby(101010, 3120, false), Nearby(101010, 3121, false), Nearby(101010, 3122));
        Gain(101010);
        Gain(101044);
        Assert.Equal(11, Entries.Sum(e => e.Activity.Quantity));
        Assert.Equal(15, Entries[^1].PossessionAfter);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void SinglePlayerFlaxTrace_BothDespawnReasonsMissing()
    {
        Send(Obs(271430, Flint, 1, Hotbar0, EnteringPlayer), Obs(271464, Flint, 1, Hotbar0, EnteringPlayer));
        Send(Nearby(271500, 3303), Nearby(271500, 3304));
        Assert.Equal(2, Entries.Length);
    }

    [Fact]
    public void NearbyDespawn_RejectStaleGainInternalMoveAndContainerConflict()
    {
        Send(Nearby(100, 1));
        Send(Obs(600, Flint, 1, Hotbar0, EnteringPlayer));
        Assert.Empty(Entries);
        Send(Nearby(2000, 2), Obs(2000, Flint, 1, Hotbar1, LeavingPlayer), Obs(2000, Flint, 1, Hotbar0, EnteringPlayer));
        Assert.Empty(Entries);
        Send(Nearby(4000, 3), Obs(4000, Flint, 1, ContainerChest, LeavingPlayer), Obs(4000, Flint, 1, Hotbar0, EnteringPlayer));
        Assert.Equal(ItemEventKind.Retrieve, Assert.Single(Entries).Activity.Kind);
    }

    private void Send(params ItemObservation[] observations)
    {
        foreach (var observation in observations) _resolver.Observe(observation);
        _resolver.Flush(observations.Max(x => x.TimestampMs));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeparateTicks_BothOrders_CommitOnce(bool slotFirst)
    {
        var pair = WorldPickup();
        Send(pair[slotFirst ? 1 : 0]);
        Assert.Empty(Entries);
        Send(pair[slotFirst ? 0 : 1] with { TimestampMs = 350 });
        Assert.Equal(5, Assert.Single(Entries).Activity.Quantity);
        _resolver.Flush(700);
        Assert.Single(Entries);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void DropAndRepickup_OnlyExactSlotConsumed()
    {
        var loss = DirectDrop()[0] with { Origin = ItemObservationOrigin.Inferred, PossessionAfter = 0 };
        Send(loss, loss with { Endpoint = Hotbar1 }, DirectDrop()[0],
            Obs(120, Flint, 2, ContainerChest, EnteringPlayer),
            Obs(130, Flint, 2, World, LeavingPlayer), Obs(140, Flint, 2, Hotbar0, EnteringPlayer));
        Assert.Equal(new[] { ItemEventKind.Drop, ItemEventKind.Store, ItemEventKind.Pickup },
            Entries.Select(e => e.Activity.Kind));
        Assert.Equal(0, Entries[0].PossessionAfter);
        Assert.Equal(Hotbar1, Entries[1].Activity.Source);
    }

    [Fact]
    public void LateSlotLoss_MatchesOnlyOnce()
    {
        var drop = DirectDrop()[0];
        Send(drop);
        Send(drop with { Origin = ItemObservationOrigin.Inferred, TimestampMs = 155 });
        Assert.Equal(0, _resolver.PendingCount);
        Send(drop with { Origin = ItemObservationOrigin.Inferred, TimestampMs = 175 },
            Obs(180, Flint, 2, ContainerChest, EnteringPlayer));
        Assert.Equal(ItemEventKind.Store, Entries[1].Activity.Kind);
    }

    [Fact]
    public void AutoLoot_ReplayedCompletionDoesNotLeaveSyntheticGain()
    {
        var loot = Obs(100, Flint, 3, World, LeavingPlayer, ItemObservationOrigin.Mod, correlationId: "loot:1:0");
        Send(loot);
        Send(loot, ContainerRetrieve()[0]);
        Assert.Equal(ItemEventKind.Pickup, Assert.Single(Entries).Activity.Kind);
        Assert.Equal(1, _resolver.Duplicates);
        Assert.Equal(1, _resolver.PendingCount);
    }

    [Fact]
    public void CombinedChestSlots_CaptureOnlyProvenAggregate()
    {
        Send(Obs(100, Flint, 2, ContainerChest, LeavingPlayer),
            Obs(101, Flint, 3, ContainerChest with { SlotId = 4 }, LeavingPlayer),
            Obs(110, Flint, 5, Hotbar0, EnteringPlayer));
        var row = Assert.Single(Entries);
        Assert.Equal(5, row.Activity.Quantity);
        Assert.Null(row.Activity.Source.SlotId);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void ConfirmedDropWithoutDiff_DoesNotConsumeFutureStore()
    {
        Send(DirectDrop()[0]);
        Send(Obs(400, Flint, 2, Hotbar0, LeavingPlayer), Obs(420, Flint, 2, ContainerChest, EnteringPlayer));
        Assert.Equal(ItemEventKind.Store, Entries[1].Activity.Kind);
    }

    [Fact]
    public void IncompleteOperation_DoesNotBlockPickupAndStore()
    {
        Send(Obs(50, Flint, 9, World, LeavingPlayer, correlationId: "incomplete"),
            WorldPickup()[0], ContainerStore()[0], WorldPickup()[1], ContainerStore()[1]);
        Assert.Equal(2, Entries.Length);
        Assert.Equal(1, _resolver.PendingCount);
        _resolver.Flush(1050);
        Assert.Equal(1, _resolver.Expired);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void NoPairAfterTimeout_EvenWhenOtherSignalsKeepArriving()
    {
        Send(WorldPickup()[0]);
        Send(Obs(990, Stick, 1, Hotbar0, EnteringPlayer));
        Send(WorldPickup()[1] with { TimestampMs = 1100 });
        Assert.Empty(Entries);
        Assert.Equal(1, _resolver.Expired);
    }

    [Fact]
    public void InventoryGainSplitAcrossSlots_OneTransfer()
    {
        Send(WorldPickup()[0], WorldPickup()[1] with { Quantity = 3 });
        Assert.Empty(Entries);
        Send(WorldPickup()[1] with { Endpoint = Hotbar1, Quantity = 2, PossessionAfter = 7 });
        var row = Assert.Single(Entries);
        Assert.Equal(5, row.Activity.Quantity);
        Assert.Equal(7, row.PossessionAfter);
    }

    [Fact]
    public void DistinctEntities_SharedGain_NoInventedIntermediateTotals()
    {
        Send(Obs(100, Flint, 3, World, LeavingPlayer, correlationId: "entity:1"),
            Obs(105, Flint, 2, World, LeavingPlayer, correlationId: "entity:2"),
            Obs(110, Flint, 5, Hotbar0, EnteringPlayer) with { PossessionAfter = 15 });
        Assert.Equal(new[] { 3, 2 }, Entries.Select(e => e.Activity.Quantity));
        Assert.All(Entries, e => Assert.Null(e.PossessionAfter));
    }

    [Fact]
    public void AmbiguousSources_NoInventedPlayerTransfer()
    {
        Send(Obs(100, Flint, 2, World, LeavingPlayer),
            Obs(101, Flint, 2, ContainerChest, LeavingPlayer),
            Obs(110, Flint, 2, Hotbar0, EnteringPlayer));
        Assert.Empty(Entries);
    }

    [Fact]
    public void ScopeChange_DoesNotPairBetweenChests()
    {
        Send(ContainerRetrieve()[0] with { ContainerScope = 1 });
        Send(ContainerRetrieve()[1] with { ContainerScope = 2 });
        Assert.Empty(Entries);
    }

    [Fact]
    public void OtherPlayerCannotSupplyPickup()
    {
        Send(WorldPickup()[0] with { Endpoint = World with { OwnerId = "other" } }, WorldPickup()[1]);
        Assert.Empty(Entries);
    }

    [Fact]
    public void StructuralAndInternalChangesAndCancelledDrop_AreSilent()
    {
        Send(CreativeOpenClose().Concat(VendorOpenClose()).Concat(InternalMove()).Concat(BackpackRewrite()).ToArray());
        Send(Obs(120, Flint, 2, Hotbar0, LeavingPlayer));
        _resolver.Flush(2000);
        Assert.Empty(Entries);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void PendingBound_EvictsOldest()
    {
        for (int i = 0; i <= ActivityResolver.PendingLimit; i++)
            _resolver.Observe(Obs(i, Flint, 1, Hotbar0, EnteringPlayer));
        Assert.Equal(ActivityResolver.PendingLimit, _resolver.PendingCount);
        Assert.Equal(1, _resolver.Overflow);
        _resolver.Flush(3000);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void ReplayAfterClear_OnlyAcceptedInNextSession()
    {
        Send(WorldPickup().ToArray());
        Guid session = Entries[0].SessionId;
        _resolver.Possession.ApplyDelta(Flint, 5);
        _resolver.ClearHistory();
        Send(WorldPickup().ToArray());
        Assert.Empty(Entries);
        Assert.Equal(5, _resolver.Possession.GetTotal(Flint));
        _resolver.ClearHistory(endSession: true);
        Send(WorldPickup().ToArray());
        Assert.NotEqual(session, Assert.Single(Entries).SessionId);
        Assert.Equal(0, _resolver.Possession.GetTotal(Flint));
    }
}
