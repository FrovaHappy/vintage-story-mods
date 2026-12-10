using SeraphQoL.PlayerState;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PlayerStateRegistryTests
{
    [Fact]
    public void FirstSnapshotWinsEvenAtVersionZero()
    {
        var registry = new PlayerStateRegistry();

        Assert.True(registry.TryApply(PlayerStateSnapshot.Empty));
        Assert.False(registry.TryApply(PlayerStateSnapshot.Empty));
    }

    [Fact]
    public void AcceptsOnlyStrictlyNewerVersions()
    {
        var registry = new PlayerStateRegistry();
        var first = Snapshot(version: 3, favorite: "game:torch", backpackSlot: 2);
        var newer = Snapshot(version: 4, favorite: "game:axe", backpackSlot: 5);
        var stale = Snapshot(version: 2, favorite: "game:stale", backpackSlot: 1);

        Assert.True(registry.TryApply(first));
        Assert.True(registry.TryApply(newer));
        Assert.False(registry.TryApply(stale));
        Assert.False(registry.TryApply(newer));

        Assert.True(registry.IsFavorite("game:axe"));
        Assert.False(registry.IsFavorite("game:torch"));
        Assert.True(registry.IsSlotLocked("backpack", 5));
        Assert.False(registry.IsSlotLocked("backpack", 2));
    }

    [Fact]
    public void StateChangedFiresOnlyForAcceptedSnapshots()
    {
        var registry = new PlayerStateRegistry();
        int changes = 0;
        registry.StateChanged += _ => changes++;

        registry.TryApply(Snapshot(version: 1, favorite: "game:a", backpackSlot: null));
        registry.TryApply(Snapshot(version: 1, favorite: "game:b", backpackSlot: null));
        registry.TryApply(Snapshot(version: 2, favorite: "game:c", backpackSlot: null));

        Assert.Equal(2, changes);
    }

    [Fact]
    public void ResetAllowsLowerVersionAfterWorldChange()
    {
        var registry = new PlayerStateRegistry();
        registry.TryApply(Snapshot(version: 9, favorite: "game:a", backpackSlot: 1));

        registry.Reset();

        Assert.True(registry.TryApply(Snapshot(version: 1, favorite: "game:b", backpackSlot: 2)));
        Assert.True(registry.IsFavorite("game:b"));
        Assert.False(registry.IsFavorite("game:a"));
    }

    private static PlayerStateSnapshot Snapshot(uint version, string favorite, int? backpackSlot)
    {
        var locks = new Dictionary<string, IReadOnlySet<int>>();
        if (backpackSlot.HasValue)
        {
            locks["backpack"] = new HashSet<int> { backpackSlot.Value };
        }

        return new PlayerStateSnapshot
        {
            Version = version,
            Favorites = new HashSet<string> { favorite },
            LockedSlots = locks
        };
    }
}
