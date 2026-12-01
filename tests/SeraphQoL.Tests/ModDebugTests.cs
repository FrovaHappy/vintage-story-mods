using Modules.Utils;
using Xunit;

namespace SeraphQoL.Tests;

public class ModDebugTests
{
    [Fact]
    public void Log_WhenDisabled_DoesNotEmitMessages()
    {
        ModDebug.Reset();
        ModDebug.Enabled = false;

        bool emitted = false;
        ModDebug.OnLogMessage = (_, _) => emitted = true;

        ModDebug.Log("TestCategory", "This should not be logged.");

        Assert.False(emitted);
    }

    [Fact]
    public void Log_WhenEnabled_EmitsToCustomSink()
    {
        ModDebug.Reset();
        ModDebug.Enabled = true;

        string? capturedCat = null;
        string? capturedMsg = null;
        ModDebug.OnLogMessage = (cat, msg) =>
        {
            capturedCat = cat;
            capturedMsg = msg;
        };

        ModDebug.Log("ItemActivity", "Item picked up: {0}x {1}", 5, "Flint");

        Assert.Equal("ItemActivity", capturedCat);
        Assert.Equal("Item picked up: 5x Flint", capturedMsg);
    }

    [Fact]
    public void LogWarningAndLogPerf_AddLevelPrefixes()
    {
        ModDebug.Reset();
        ModDebug.Enabled = true;
        var messages = new List<string>();
        ModDebug.OnLogMessage = (_, message) => messages.Add(message);

        ModDebug.LogWarning("ItemActivity/Perf", "scan took {0:0.0}ms", 4.25);
        ModDebug.LogPerf("ItemActivity/Perf", "scan", 2.5, "dirty=4");

        Assert.Equal("WARN scan took 4.3ms", messages[0]);
        Assert.Equal("PERF scan=2.50ms dirty=4", messages[1]);
    }

    [Fact]
    public void LogThrottled_SuppressesSameKeyUntilIntervalExpires()
    {
        ModDebug.Reset();
        ModDebug.Enabled = true;
        int count = 0;
        ModDebug.OnLogMessage = (_, _) => count++;

        Assert.True(ModDebug.LogThrottledAt("ItemActivity/Scan", "net-zero", 1000, 100, "empty"));
        Assert.False(ModDebug.LogThrottledAt("ItemActivity/Scan", "net-zero", 1000, 1099, "empty"));
        Assert.True(ModDebug.LogThrottledAt("ItemActivity/Scan", "net-zero", 1000, 1100, "empty"));
        Assert.True(ModDebug.LogThrottledAt("ItemActivity/Delta", "net-zero", 1000, 1100, "empty"));

        Assert.Equal(3, count);
    }

    [Fact]
    public void Log_CanSuppressChatEchoWithoutSuppressingLogSink()
    {
        ModDebug.Reset();
        ModDebug.Enabled = true;
        ModDebug.EchoToChat = true;
        string? message = null;
        ModDebug.OnLogMessage = (_, value) => message = value;

        ModDebug.Log("ItemActivity/Scan", "tick=1", echoToChat: false);

        Assert.Equal("tick=1", message);
    }
}
