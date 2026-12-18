using SeraphQoL.Inventory;
using SeraphQoL.Network;
using SeraphQoL.PlayerState;
using Vintagestory.API.Datastructures;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PlayerStateServiceTests
{
    private readonly PlayerStateService _server = new(new LockedSlotsService());
    private readonly PlayerStateOwner _alice = new("alice", new SyncedTreeAttribute());

    private static PlayerStateOwner Reload(PlayerStateOwner owner)
    {
        var attributes = new SyncedTreeAttribute();
        attributes.FromBytes(owner.Attributes!.ToBytes());
        return new(owner.PlayerUID, attributes);
    }

    private static PlayerStateSyncPacket Wire(PlayerStateSnapshot state) =>
        PacketCodec.RoundTrip(PlayerStateSyncPacket.FromSnapshot(state));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReconnectRestoresSerializedStateAndPersistsRemovals(bool restart)
    {
        var client = new PlayerStateRegistry();
        Assert.True(_server.TrySetFavorite(_alice, "game:torch", true, out var first));
        Assert.True(_server.TrySetLockedSlots(_alice, "backpack", [3, 1, 3, -1], out _));
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [0], out var last));
        Assert.True(client.TryApply(Wire(last)));
        Assert.False(client.TryApply(Wire(first)));
        Assert.Empty(first.LockedSlots);
        Assert.Equal(4u, last.Version);

        client.Reset();
        _server.ClearPlayer(_alice.PlayerUID);
        var server = restart ? new PlayerStateService(new LockedSlotsService()) : _server;
        var restored = Reload(_alice);
        var state = server.BuildSnapshot(restored);
        Assert.Equal(1u, state.Version);
        Assert.True(client.TryApply(Wire(state)));
        Assert.True(client.IsFavorite("game:torch"));
        Assert.True(client.IsSlotLocked("hotbar", 0));
        Assert.True(state.GetLockedSlots("backpack").SetEquals([1, 3]));
        Assert.True(server.TrySetLockedSlots(restored, "backpack", [], out _));
        Assert.True(server.TrySetFavorite(restored, "game:torch", false, out _));
        server.ClearPlayer(restored.PlayerUID);
        var after = server.BuildSnapshot(Reload(restored));
        Assert.Empty(after.Favorites);
        Assert.Empty(after.GetLockedSlots("backpack"));
        Assert.True(after.IsSlotLocked("hotbar", 0));
    }

    [Fact]
    public void InterleavedPlayersKeepSeparateVersionsAndPersistedValues()
    {
        var bob = new PlayerStateOwner("bob", new SyncedTreeAttribute());
        Assert.True(_server.TrySetFavorite(_alice, "game:torch", true, out _));
        Assert.True(_server.TrySetFavorite(bob, "game:axe", true, out _));
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [0], out _));
        Assert.True(_server.TrySetLockedSlots(bob, "hotbar", [1], out var before));
        _server.ClearPlayer(_alice.PlayerUID);
        var alice = Wire(_server.BuildSnapshot(Reload(_alice))).ToSnapshot();
        var other = Wire(_server.BuildSnapshot(bob)).ToSnapshot();
        Assert.Equal(1u, alice.Version);
        Assert.Equal(3u, before.Version);
        Assert.Equal(before.Version, other.Version);
        Assert.Equal("game:torch", Assert.Single(alice.Favorites));
        Assert.Equal("game:axe", Assert.Single(other.Favorites));
        Assert.Equal(0, Assert.Single(alice.GetLockedSlots("hotbar")));
        Assert.Equal(1, Assert.Single(other.GetLockedSlots("hotbar")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("valid")]
    public void MissingIdentityOrAttributesCannotInitializeOrMutateState(string uid)
    {
        var missing = new PlayerStateOwner(uid, uid == "valid" ? null : new SyncedTreeAttribute());
        Assert.False(_server.TrySetFavorite(missing, "game:torch", true, out var first));
        Assert.False(_server.TrySetLockedSlots(missing, "hotbar", [0], out var second));
        Assert.Equal(0u, first.Version);
        Assert.Equal(0u, second.Version);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("{\"hotbar\":null,\"chest\":[1]}")]
    public void InvalidSavedLocksDoNotPreventNewWrites(string json)
    {
        _alice.Attributes!.SetString(PlayerStateService.LockedSlotsAttributeKey, json);
        Assert.Empty(_server.BuildSnapshot(_alice).LockedSlots);
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [0], out var result));
        Assert.True(result.IsSlotLocked("hotbar", 0));
    }

    [Fact]
    public void SixteenPlayersKeepTheirOwnDataAcrossRepeatedReconnects()
    {
        var players = Enumerable.Range(0, 16)
            .Select(i => new PlayerStateOwner($"player-{i}", new SyncedTreeAttribute())).ToArray();
        var clients = players.Select(_ => new PlayerStateRegistry()).ToArray();
        var versions = players.Select(_ => 1u).ToArray();
        for (int round = 0; round < 8; round++)
        {
            for (int i = 0; i < players.Length; i++)
            {
                if ((i + round) % 3 == 0)
                {
                    _server.ClearPlayer(players[i].PlayerUID);
                    players[i] = Reload(players[i]);
                    clients[i].Reset();
                    versions[i] = 1;
                }
                var initial = Wire(_server.BuildSnapshot(players[i]));
                Assert.Equal(versions[i], initial.Version);
                Assert.True(_server.TrySetFavorite(players[i], $"game:item-{i}-{round}", true, out var older));
                Assert.True(_server.TrySetLockedSlots(players[i], "backpack", [i + round], out var newer));
                versions[i] += 2;
                Assert.True(clients[i].TryApply(Wire(newer)));
                Assert.False(clients[i].TryApply(Wire(older)));
                Assert.False(clients[i].TryApply(initial));
            }
            for (int i = 0; i < players.Length; i++)
            {
                var state = clients[i].State;
                Assert.Equal(versions[i], state.Version);
                Assert.Equal(i + round, Assert.Single(state.GetLockedSlots("backpack")));
                Assert.True(state.Favorites.SetEquals(
                    Enumerable.Range(0, round + 1).Select(r => $"game:item-{i}-{r}")));
            }
        }
    }

    [Fact]
    public void InterruptedMigrationResumesMissingInventoryWithoutAffectingOtherPlayers()
    {
        var legacy = new Dictionary<string, HashSet<int>>
        {
            ["hotbar"] = [0, 3, -1],
            ["backpack"] = [7],
            ["chest"] = [1]
        };
        var migration = new LockedSlotsMigration();
        var sent = new List<UpdateLockedSlotsPacket>();
        var initial = _server.BuildSnapshot(_alice);
        Assert.False(migration.TryComplete(initial, legacy, sent.Add));
        Assert.Equal(2, sent.Count);
        Assert.False(migration.TryComplete(initial, legacy, sent.Add));
        Assert.Equal(2, sent.Count);
        var packet = PacketCodec.RoundTrip(sent.Single(p => p.InventoryClass == "hotbar"));
        Assert.Equal(new[] { 0, 3 }, packet.SlotIndices);
        Assert.True(_server.TrySetLockedSlots(_alice, packet.InventoryClass, packet.SlotIndices, out var partial));
        Assert.False(migration.TryComplete(Wire(partial).ToSnapshot(), legacy, sent.Add));
        Assert.Equal(2, sent.Count);
        _server.ClearPlayer(_alice.PlayerUID);
        var alice = Reload(_alice);
        migration.Reset();
        sent.Clear();
        Assert.False(migration.TryComplete(_server.BuildSnapshot(alice), legacy, sent.Add));
        var retry = PacketCodec.RoundTrip(Assert.Single(sent));
        Assert.Equal("backpack", retry.InventoryClass);
        Assert.True(_server.TrySetLockedSlots(alice, retry.InventoryClass, retry.SlotIndices, out var complete));
        Assert.True(migration.TryComplete(Wire(complete).ToSnapshot(), legacy, sent.Add));
        Assert.True(complete.IsSlotLocked("hotbar", 3));
        Assert.True(complete.IsSlotLocked("backpack", 7));
        Assert.Empty(_server.BuildSnapshot(new PlayerStateOwner("bob", new SyncedTreeAttribute())).LockedSlots);
    }

    [Fact]
    public void UnrelatedUpdatesCannotConfirmPendingMigration()
    {
        var migration = new LockedSlotsMigration();
        var sent = new List<UpdateLockedSlotsPacket>();
        var legacy = new Dictionary<string, HashSet<int>> { ["hotbar"] = [3] };
        Assert.False(migration.TryComplete(PlayerStateSnapshot.Empty, legacy, sent.Add));
        Assert.Empty(sent);
        Assert.False(migration.TryComplete(_server.BuildSnapshot(_alice), legacy, sent.Add));
        Assert.True(_server.TrySetFavorite(_alice, "game:torch", true, out var favorite));
        Assert.False(migration.TryComplete(favorite, legacy, sent.Add));
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [1], out var unrelated));
        Assert.False(migration.TryComplete(unrelated, legacy, sent.Add));
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [3], out var confirmed));
        Assert.True(migration.TryComplete(confirmed, legacy, sent.Add));
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [], out var cleared));
        Assert.True(migration.TryComplete(cleared, legacy, sent.Add));
        Assert.Single(sent);
    }

    [Fact]
    public void MigrationKeepsExistingServerLocksAndIgnoresInvalidLegacyEntries()
    {
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", [2], out var state));
        var migration = new LockedSlotsMigration();
        var sent = new List<UpdateLockedSlotsPacket>();
        Assert.True(migration.TryComplete(state, new()
        {
            ["HOTBAR"] = [5], ["backpack"] = [-1], ["chest"] = [0]
        }, sent.Add));
        Assert.Empty(sent);
        Assert.True(state.IsSlotLocked("hotbar", 2));
    }

    [Fact]
    public void PlayerAtCapacityDoesNotLimitOtherPlayers()
    {
        var bob = new PlayerStateOwner("bob", new SyncedTreeAttribute());
        _server.EnsurePlayer(_alice);
        var tree = _alice.Attributes!.GetTreeAttribute(FavoritesManager.FavoritesAttributeKey);
        for (int i = 0; i < ClientInputLimits.MaxFavoriteEntries; i++)
            tree.SetBool($"game:item{i}", true);
        Assert.False(_server.TrySetFavorite(_alice, "game:extra", true, out _));
        Assert.True(_server.TrySetFavorite(bob, "game:extra", true, out var other));
        Assert.Single(other.Favorites);
        Assert.True(_server.TrySetFavorite(_alice, "game:item0", false, out _));
        Assert.True(_server.TrySetFavorite(_alice, "game:extra", true, out _));
        Assert.True(_server.TrySetLockedSlots(_alice, "hotbar", Enumerable.Range(0, 300), out var capped));
        Assert.Equal(ClientInputLimits.MaxLockedSlots, capped.GetLockedSlots("hotbar").Count);
        Assert.Empty(_server.BuildSnapshot(bob).LockedSlots);
    }

    [Fact]
    public void RejectedAndDuplicateCommandsPreserveVersionAndData()
    {
        Assert.True(_server.TrySetFavorite(_alice, "game:torch", true, out _));
        Assert.True(_server.TrySetLockedSlots(_alice, "backpack", [1, 2], out var original));
        Assert.False(_server.TrySetFavorite(_alice, "game:torch", true, out _));
        Assert.False(_server.TrySetFavorite(_alice, "invalid", true, out _));
        Assert.False(_server.TrySetFavorite(_alice, "game:axe", false, out _));
        Assert.False(_server.TrySetLockedSlots(_alice, "chest", [4], out _));
        Assert.False(_server.TrySetLockedSlots(_alice, "hotbar", null, out _));
        Assert.False(_server.TrySetLockedSlots(_alice, "BACKPACK", [2, 1, 1], out var after));
        Assert.Equal(original.Version, after.Version);
        Assert.True(after.IsFavorite("game:torch"));
        Assert.True(after.GetLockedSlots("backpack").SetEquals([1, 2]));
    }
}
