using SeraphQoL.Config;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class DebugConfigTests
{
    [Fact]
    public void DebugLogging_IsOptInOnBothSides()
    {
        Assert.False(new SeraphQoLClientConfig().EnableDebugLogging);
        Assert.False(new SeraphQoLServerConfig().EnableServerDebugLogging);
    }
}
