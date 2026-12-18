using SeraphQoL.Config;
using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class SortInventoryPacketTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SortInventoryPacket_RoundTripsSkipFavoritesWhenSortingThroughProtobuf(bool skipFavorites)
    {
        var original = new SortInventoryPacket
        {
            InventoryId = "backpack-test",
            SortOrder = (int)SortOrder.Code,
            SortHotbarWithBackpack = true,
            StackPerishables = true,
            SkipFavoritesWhenSorting = skipFavorites
        };

        SortInventoryPacket decoded = RoundTrip(original);
        Assert.Equal(skipFavorites, decoded.SkipFavoritesWhenSorting);
        Assert.Equal(original.InventoryId, decoded.InventoryId);
        Assert.Equal(original.SortOrder, decoded.SortOrder);
    }
}
