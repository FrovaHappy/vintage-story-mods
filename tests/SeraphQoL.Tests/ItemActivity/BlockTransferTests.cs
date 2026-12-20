using HarmonyLib;
using SeraphQoL.Client;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using SeraphQoL.Patches;
using Vintagestory.API.Common;
using Xunit;
using static SeraphQoL.Tests.ItemEventFixtures;
using static SeraphQoL.Inventory.ItemEvents.ItemObservationDirection;

namespace SeraphQoL.Tests;

public class BlockTransferTests
{
    private readonly ActivityResolver _resolver = new(new ItemActivityJournal(100));

    [Fact]
    public void RyeTrace_VanillaTroughAcceptsSeventeenFillsWithDifferentStoredAttributes()
    {
        var rye = new ItemKey("12", "item", "grain-rye", "hand");
        var stored = rye with { VariantAttributes = "stored" };
        var delta = new Dictionary<ItemKey, int> { [stored] = 2 };
        for (int i = 1; i <= 17; i++)
            _resolver.ResolveBlock("trough", delta,
                [Obs(250 * i, rye, 2, Hotbar0, LeavingPlayer) with { PossessionAfter = 128 - 2 * i }], true);
        var rows = _resolver.Journal.Snapshot();
        Assert.Equal(17, rows.Length);
        Assert.Equal(34, rows.Sum(x => x.Activity.Quantity));
        Assert.Equal(94, rows[^1].PossessionAfter);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void TroughExceptionRequiresOneMatchingHandLossAndNeverAppliesToCrates()
    {
        var delta = new Dictionary<ItemKey, int> { [Stick with { VariantAttributes = "stored" }] = 2 };
        var loss = Obs(10, Stick, 2, Hotbar0, LeavingPlayer);
        _resolver.ResolveBlock("crate", delta, [loss]);
        _resolver.ResolveBlock("trough", delta, [loss with { Item = Flint }], true);
        _resolver.ResolveBlock("trough", delta, [loss with { Quantity = 1 }], true);
        _resolver.ResolveBlock("trough", delta, [loss with { Endpoint = Backpack0 }], true);
        _resolver.ResolveBlock("trough", delta, [loss, loss], true);
        Assert.Empty(_resolver.Journal.Snapshot());
    }

    [Fact]
    public void BloomeryCursor_InPlaceChangesPreserveCoalAndSplitCopperDeposits()
    {
        var cursor = new InventoryGeneric(1, "mouse-1", null!, null);
        var endpoint = PlayerInventory with { InventoryId = "mouse-1" };
        var oven = ContainerChest with { InventoryId = "bloomerymenu-1" };
        var before = ItemTrackingMonitor.Read(cursor, 0, endpoint);
        long now = 0;
        void Sample(int count, int deposited)
        {
            now += 50;
            cursor[0].Itemstack!.StackSize = count;
            var after = ItemTrackingMonitor.Read(cursor, 0, endpoint);
            foreach (var signal in ItemObservationSources.Diff([before], [after], now))
                _resolver.Observe(signal with { PossessionAfter = count });
            if (deposited > 0) _resolver.Observe(Obs(now, after.Item!, deposited, oven, EnteringPlayer));
            _resolver.Flush(now);
            before = after;
        }
        cursor[0].Itemstack = new ItemStack(new Item(1) { Code = new AssetLocation("game:ore-bituminouscoal") });
        for (int i = 1; i <= 8; i++) Sample(i, 0);
        Sample(2, 6);
        Sample(2, 0);
        cursor[0].Itemstack = new ItemStack(new Item(2) { Code = new AssetLocation("game:nugget-nativecopper") });
        Sample(128, 0);
        Sample(122, 6);
        Sample(8, 114);
        var rows = _resolver.Journal.Snapshot();
        Assert.Equal(new[] { 6, 6, 114 }, rows.Select(r => r.Activity.Quantity));
        Assert.Equal(new int?[] { 2, 122, 8 }, rows.Select(r => r.PossessionAfter));
    }

    [Fact]
    public void CrateRepackingDoesNotChangeTheNetTransfer()
    {
        var crate = new InventoryGeneric(3, "crate-1", null!, null);
        var stick = new Item(102) { Code = new AssetLocation("game:stick") };
        crate[0].Itemstack = new ItemStack(stick, 5);
        var key = ItemIdentityResolver.ToItemKey(crate[0].Itemstack);
        var capture = new BlockTransfer(null!, null, crate, "crate:0:1,2,3", new DummySlot());
        crate[0].Itemstack!.StackSize = 2;
        crate[1].Itemstack = new ItemStack(stick, 3);
        Assert.Empty(capture.Delta());
        crate[2].Itemstack = new ItemStack(stick, 4);
        Assert.Equal(4, capture.Delta()[key]);
        crate[0].Itemstack = crate[1].Itemstack = crate[2].Itemstack = null;
        Assert.Equal(-5, capture.Delta()[key]);
    }

    [Fact]
    public void TroughFillDoesNotConsumeAnEarlierLossOrDuplicateOnFlush()
    {
        _resolver.Observe(Obs(1, Flint, 1, Hotbar0, LeavingPlayer));
        _resolver.ResolveBlock("trough", new Dictionary<ItemKey, int> { [Flint] = 1 },
            [Obs(2, Flint, 1, Hotbar1, LeavingPlayer) with { PossessionAfter = 127 }]);
        _resolver.Flush(3);
        var row = Assert.Single(_resolver.Journal.Snapshot());
        Assert.Equal(Hotbar1, row.Activity.Source);
        Assert.Equal("trough", row.Activity.Destination.InventoryId);
        Assert.Equal(127, row.PossessionAfter);
        Assert.Equal(1, _resolver.PendingCount);
    }

    [Fact]
    public void InstalledGameHasPatchableInteractionTargets()
    {
        var names = BlockTransferPatches.TargetMethods().Select(m => $"{m.DeclaringType!.Name}.{m.Name}").ToArray();
        Assert.Contains("BlockEntityTrough.OnInteract", names);
        Assert.Contains("BlockEntityBloomery.TryAdd", names);
        Assert.Contains("BlockEntityCrate.OnBlockInteractStart", names);
        Assert.Contains("BlockEntityGroundStorage.OnPlayerInteractStart", names);
        Assert.Contains("BlockEntityShelf.OnInteract", names);
        Assert.Contains("BlockEntityToolrack.OnPlayerInteract", names);
        var harmony = new Harmony("seraphqol.tests.blocktransfer");
        try
        {
            var patched = harmony.CreateClassProcessor(typeof(BlockTransferPatches)).Patch();
            Assert.Equal(names.Length, patched.Count);
        }
        finally { harmony.UnpatchAll(harmony.Id); }
    }

    [Fact]
    public void BloomeryTrace_RecordsActualAmountsIncludingLastPartialLoad()
    {
        int total = 51;
        foreach (int qty in Enumerable.Repeat(1, 7).Concat(Enumerable.Repeat(5, 8)).Append(4))
        {
            total -= qty;
            _resolver.ResolveBlock("bloomery", new Dictionary<ItemKey, int> { [Flint] = qty },
                [Obs(10, Flint, qty, Hotbar0, LeavingPlayer) with { PossessionAfter = total }]);
        }
        var rows = _resolver.Journal.Snapshot();
        Assert.Equal(16, rows.Length);
        Assert.Equal(51, rows.Sum(x => x.Activity.Quantity));
        Assert.All(rows, x => Assert.Equal(ItemEventKind.Store, x.Activity.Kind));
        Assert.Equal(0, rows[^1].PossessionAfter);
        Assert.Equal(0, _resolver.PendingCount);
    }

    [Fact]
    public void GroundStorageWithdrawal_SplitAcrossSlotsIsOneTransfer()
    {
        _resolver.ResolveBlock("ground", new Dictionary<ItemKey, int> { [Stick] = -8 },
            [Obs(10, Stick, 2, Hotbar0, EnteringPlayer),
             Obs(10, Stick, 6, Backpack0, EnteringPlayer) with { PossessionAfter = 20 }]);
        var row = Assert.Single(_resolver.Journal.Snapshot());
        Assert.Equal(ItemEventKind.Retrieve, row.Activity.Kind);
        Assert.Equal(8, row.Activity.Quantity);
        Assert.Equal("ground", row.Activity.Source.InventoryId);
        Assert.Equal(20, row.PossessionAfter);
    }

    [Fact]
    public void NoTransferForLidChangeOrMismatchedOrUnrelatedEvidence()
    {
        _resolver.Observe(Obs(1, Flint, 1, Hotbar0, LeavingPlayer));
        _resolver.ResolveBlock("crate", new Dictionary<ItemKey, int>(), []);
        _resolver.ResolveBlock("trough", new Dictionary<ItemKey, int> { [Flint] = 1 }, []);
        _resolver.ResolveBlock("crate", new Dictionary<ItemKey, int> { [Flint] = 2 },
            [Obs(2, Flint, 1, Hotbar1, LeavingPlayer)]);
        _resolver.Flush(3);
        Assert.Empty(_resolver.Journal.Snapshot());
    }
}
