using SeraphQoL.Network;
using static SeraphQoL.Tests.PacketCodec;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class ProjectileWaypointPacketTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RoundTrip_PreservesWaypoint(bool remove)
    {
        var wp = RoundTrip(new ProjectileWaypointPacket
        {
            Remove = remove,
            WaypointKey = "seraphqol-proj-42",
            X = 12.5,
            Y = 110.2,
            Z = -8.75,
            Title = "Copper Arrow"
        });
        Assert.Equal(remove, wp.Remove);
        Assert.Equal("seraphqol-proj-42", wp.WaypointKey);
        Assert.Equal(12.5, wp.X);
        Assert.Equal(110.2, wp.Y);
        Assert.Equal(-8.75, wp.Z);
        Assert.Equal("Copper Arrow", wp.Title);
    }
}
