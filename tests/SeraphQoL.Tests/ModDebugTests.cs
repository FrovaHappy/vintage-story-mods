using Modules.Utils;
using Xunit;

namespace SeraphQoL.Tests;

public class ModDebugTests
{
    [Fact]
    public void SidesFollowTheirOwnLiveConfigAndRouteWarningsSeparately()
    {
        bool enabled = false;
        var debug = new List<string>();
        var warnings = new List<string>();
        var client = new ModDebug("Client", () => enabled, debug.Add, warnings.Add);
        var server = new ModDebug("Server", () => true, debug.Add, warnings.Add);

        client.Log("Scan", "hidden");
        client.LogWarning("Scan", "hidden");
        server.Log("Loot", "stacks={0}", 3);
        enabled = true;
        client.LogWarning("Scan", "limit={0}", 5);
        enabled = false;
        client.Log("Scan", "hidden again");

        Assert.Equal("[Server:Loot] stacks=3", Assert.Single(debug));
        Assert.Equal("[Client:Scan] limit=5", Assert.Single(warnings));
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("true", "0", false)]
    [InlineData("1", null, true)]
    [InlineData(null, "1", true)]
    public void DevelopmentSwitchesOverrideDisabledConfig(string? common, string? legacy, bool expected)
    {
        var log = new ModDebug("Test", () => false, _ => { }, _ => { }, common, legacy);
        Assert.Equal(expected, log.Enabled);
    }

    [Fact]
    public void ThrottleIsLocalToTheInstanceAndCategoryAndIgnoresDisabledCalls()
    {
        bool enabled = false;
        var messages = new List<string>();
        var client = new ModDebug("Test", () => enabled, messages.Add, messages.Add);
        var server = new ModDebug("Test", () => true, messages.Add, messages.Add);

        Assert.False(client.LogThrottledAt("Scan", "empty", 1000, 99, "ignored"));
        enabled = true;
        Assert.True(client.LogThrottledAt("Scan", "empty", 1000, 100, "first"));
        Assert.False(client.LogThrottledAt("Scan", "empty", 1000, 1099, "skip"));
        Assert.True(server.LogThrottledAt("Scan", "empty", 1000, 1099, "other side"));
        Assert.True(client.LogThrottledAt("Delta", "empty", 1000, 1099, "other category"));
        Assert.True(client.LogThrottledAt("Scan", "empty", 1000, 1100, "next"));
        Assert.Equal(4, messages.Count);
    }
}
