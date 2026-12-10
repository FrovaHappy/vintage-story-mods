using SeraphQoL.Inventory;
using SeraphQoL.PlayerState;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PlayerStateSnapshotTests
{
    [Fact]
    public void EmptySnapshot_HasNoFavoritesOrLocks()
    {
        PlayerStateSnapshot snapshot = PlayerStateSnapshot.Empty;

        Assert.Equal(0u, snapshot.Version);
        Assert.Empty(snapshot.Favorites);
        Assert.Empty(snapshot.LockedSlots);
        Assert.False(snapshot.IsFavorite("game:torch"));
        Assert.False(snapshot.IsSlotLocked("backpack", 3));
    }

    [Fact]
    public void Collections_AreCaseInsensitive()
    {
        var snapshot = new PlayerStateSnapshot
        {
            Favorites = new HashSet<string>(["Game:Torch"], StringComparer.OrdinalIgnoreCase),
            LockedSlots = new Dictionary<string, IReadOnlySet<int>>(StringComparer.OrdinalIgnoreCase)
            {
                ["Backpack"] = new HashSet<int> { 2, 5 }
            }
        };

        Assert.True(snapshot.IsFavorite("game:torch"));
        Assert.True(snapshot.IsSlotLocked("backpack", 2));
        Assert.True(snapshot.IsSlotLocked("BACKPACK", 5));
        Assert.False(snapshot.IsSlotLocked("hotbar", 2));
    }

    [Fact]
    public void WithFavorite_ReturnsNewSnapshotAndReportsChange()
    {
        PlayerStateSnapshot original = PlayerStateSnapshot.Empty.WithVersion(4);

        PlayerStateSnapshot added = original.WithFavorite("game:torch", true, out bool addedChanged);
        PlayerStateSnapshot duplicate = added.WithFavorite("game:torch", true, out bool duplicateChanged);
        PlayerStateSnapshot removed = added.WithFavorite("game:torch", false, out bool removedChanged);

        Assert.True(addedChanged);
        Assert.False(duplicateChanged);
        Assert.True(removedChanged);
        Assert.False(original.IsFavorite("game:torch"));
        Assert.True(added.IsFavorite("game:torch"));
        Assert.False(removed.IsFavorite("game:torch"));
        Assert.Equal(4u, added.Version);
    }

    [Fact]
    public void WithLockedSlots_SanitizesAndRemovesEmptyClass()
    {
        PlayerStateSnapshot snapshot = PlayerStateSnapshot.Empty
            .WithLockedSlots("backpack", [-1, 3, 3, 5], out bool added)
            .WithLockedSlots("hotbar", [0], out _);

        Assert.True(added);
        Assert.Equal([3, 5], snapshot.GetLockedSlots("backpack").Order());
        Assert.True(snapshot.IsSlotLocked("hotbar", 0));

        PlayerStateSnapshot cleared = snapshot.WithLockedSlots("backpack", Array.Empty<int>(), out bool removed);

        Assert.True(removed);
        Assert.False(cleared.IsSlotLocked("backpack", 3));
        Assert.True(cleared.IsSlotLocked("hotbar", 0));
    }

    [Fact]
    public void WithLockedSlots_RejectsUnsupportedInventory()
    {
        PlayerStateSnapshot snapshot = PlayerStateSnapshot.Empty
            .WithLockedSlots("character", [0], out bool changed);

        Assert.False(changed);
        Assert.Empty(snapshot.LockedSlots);
    }

    [Fact]
    public void WithFavorite_EnforcesCapacity()
    {
        var favorites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < ClientInputLimits.MaxFavoriteEntries; i++)
        {
            favorites.Add($"game:item-{i}");
        }

        PlayerStateSnapshot snapshot = new PlayerStateSnapshot { Favorites = favorites };
        PlayerStateSnapshot result = snapshot.WithFavorite("game:overflow", true, out bool changed);

        Assert.False(changed);
        Assert.False(result.IsFavorite("game:overflow"));
        Assert.Equal(ClientInputLimits.MaxFavoriteEntries, result.Favorites.Count);
    }
}
