using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class HandbookPacketTests
{
    [Fact]
    public void Scan_RoundTripsInventoryAndDurability()
    {
        var hbScanReq = RoundTrip(new RequestHandbookScanPacket { SearchRadius = 8 });
        Assert.Equal(8, hbScanReq.SearchRadius);

        var hbScanRes = RoundTrip(new HandbookScanResultPacket
        {
            SearchRadius = 8,
            ItemCodes = ["game:plank-oak", "game:saw-copper"],
            ItemCounts = [12, 1],
            MaxRemainingDurabilities = [0, 180]
        });
        Assert.Equal(2, hbScanRes.ItemCodes.Count);
        Assert.Equal(180, hbScanRes.MaxRemainingDurabilities[1]);
    }

    [Fact]
    public void FillGrid_RoundTripsRecipeAndResult()
    {
        var hbFillReq = RoundTrip(new HandbookFillGridPacket
        {
            FillMax = true,
            IncludeNearby = true,
            SearchRadius = 6,
            Candidates =
            [
                new HandbookRecipeCandidatePacket
                {
                    RecipeId = 42,
                    OutputCode = "game:chest-oak",
                    Width = 3,
                    Height = 3,
                    Shapeless = false,
                    SlotIngredientCodes = ["game:plank-oak", "game:plank-oak"]
                }
            ]
        });
        Assert.True(hbFillReq.FillMax);
        Assert.Single(hbFillReq.Candidates);
        Assert.Equal("game:chest-oak", hbFillReq.Candidates[0].OutputCode);

        var hbFillRes = RoundTrip(new HandbookFillResultPacket { Success = true });
        Assert.True(hbFillRes.Success);
    }
}
