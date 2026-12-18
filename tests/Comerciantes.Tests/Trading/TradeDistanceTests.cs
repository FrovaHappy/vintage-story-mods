using Xunit;

namespace Comerciantes.Tests;

public sealed class TradeDistanceTests
{
    [Fact]
    public void IsWithinTradeDistance_AllowsRemoteTradeOnlyWhenInstantTradeEnabled()
    {
        var disabled = new ComerciantesConfig { EnableInstantTrade = false, MaxPhysicalTradeDistance = 6.0 };
        Assert.True(disabled.IsWithinTradeDistance(4.0));
        Assert.False(disabled.IsWithinTradeDistance(50.0));

        var enabled = new ComerciantesConfig { EnableInstantTrade = true, MaxPhysicalTradeDistance = 6.0 };
        Assert.True(enabled.IsWithinTradeDistance(5000.0));
    }
}
