using ProtoBuf;
using SeraphQoL.Network;
using SeraphQoL.PlayerState;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PlayerStatePacketTests
{
    [Fact]
    public void PlayerStateSyncPacket_RoundTripsVersionFavoritesAndLocks()
    {
        var snapshot = new PlayerStateSnapshot
        {
            Version = 7,
            Favorites = new HashSet<string>(["game:torch", "game:axe"]),
            LockedSlots = new Dictionary<string, IReadOnlySet<int>>
            {
                ["backpack"] = new HashSet<int> { 2, 5 },
                ["hotbar"] = new HashSet<int> { 0 }
            }
        };

        PlayerStateSyncPacket decoded = RoundTrip(PlayerStateSyncPacket.FromSnapshot(snapshot));
        PlayerStateSnapshot restored = decoded.ToSnapshot();

        Assert.Equal(7u, decoded.Version);
        Assert.Equal(7u, restored.Version);
        Assert.True(restored.IsFavorite("game:torch"));
        Assert.True(restored.IsFavorite("game:axe"));
        Assert.True(restored.IsSlotLocked("backpack", 5));
        Assert.True(restored.IsSlotLocked("hotbar", 0));
    }

    [Fact]
    public void PlayerStateSyncPacket_DefaultsToEmptySnapshot()
    {
        PlayerStateSyncPacket decoded = RoundTrip(new PlayerStateSyncPacket());

        PlayerStateSnapshot snapshot = decoded.ToSnapshot();

        Assert.Equal(0u, snapshot.Version);
        Assert.Empty(snapshot.Favorites);
        Assert.Empty(snapshot.LockedSlots);
    }

    private static T RoundTrip<T>(T value)
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, value);
        stream.Position = 0;
        return Serializer.Deserialize<T>(stream);
    }
}
