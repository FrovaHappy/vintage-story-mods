using SeraphQoL.Inventory;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ClientInputLimitTests
{
    [Theory]
    [InlineData("game:gear-rusty", true)]
    [InlineData("seraphqol:custom-item", true)]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("gear-rusty", false)]
    [InlineData("game:", false)]
    [InlineData(":gear-rusty", false)]
    [InlineData(" game:gear-rusty", false)]
    [InlineData("game:gear-rusty ", false)]
    public void IsValidFavoriteKey_ValidatesShape(string? key, bool expected)
    {
        Assert.Equal(expected, ClientInputLimits.IsValidFavoriteKey(key));
    }

    [Fact]
    public void IsValidFavoriteKey_RejectsOversizedKey()
    {
        string key = "game:" + new string('x', ClientInputLimits.MaxFavoriteKeyLength);
        Assert.False(ClientInputLimits.IsValidFavoriteKey(key));
    }

    [Theory]
    [InlineData(0, false, true)]
    [InlineData(ClientInputLimits.MaxFavoriteEntries - 1, false, true)]
    [InlineData(ClientInputLimits.MaxFavoriteEntries, false, false)]
    [InlineData(ClientInputLimits.MaxFavoriteEntries + 10, false, false)]
    [InlineData(ClientInputLimits.MaxFavoriteEntries + 10, true, true)]
    public void CanStoreFavorite_EnforcesCapacity(int currentCount, bool alreadyStored, bool expected)
    {
        Assert.Equal(expected, ClientInputLimits.CanStoreFavorite(currentCount, alreadyStored));
    }

    [Theory]
    [InlineData("backpack", true)]
    [InlineData("hotbar", true)]
    [InlineData("Backpack", true)]
    [InlineData("character", false)]
    [InlineData("chest", false)]
    [InlineData(null, false)]
    public void IsSupportedLockInventory_AllowsOnlyPlayerInventories(string? inventoryClass, bool expected)
    {
        Assert.Equal(expected, ClientInputLimits.IsSupportedLockInventory(inventoryClass));
    }

    [Fact]
    public void SanitizeLockedSlots_RemovesInvalidAndDuplicateIndices()
    {
        IReadOnlyList<int> result = ClientInputLimits.SanitizeLockedSlots([-1, 3, 3, 5, 0]);

        Assert.Equal([0, 3, 5], result);
    }

    [Fact]
    public void SanitizeLockedSlots_CapsEntryCount()
    {
        IEnumerable<int> indices = Enumerable.Range(0, ClientInputLimits.MaxLockedSlots + 100);

        IReadOnlyList<int> result = ClientInputLimits.SanitizeLockedSlots(indices);

        Assert.Equal(ClientInputLimits.MaxLockedSlots, result.Count);
        Assert.Equal(0, result[0]);
        Assert.Equal(ClientInputLimits.MaxLockedSlots - 1, result[^1]);
    }

    [Fact]
    public void SanitizeLockedSlots_HandlesNull()
    {
        Assert.Empty(ClientInputLimits.SanitizeLockedSlots(null));
    }
}
