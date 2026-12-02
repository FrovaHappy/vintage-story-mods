using SeraphQoL.Common;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class PlayerRequestThrottleTests
{
    [Fact]
    public void TryAcquire_AcceptsFirstRequestAndRejectsWithinInterval()
    {
        var throttle = new PlayerRequestThrottle();

        Assert.True(throttle.TryAcquire("player-1", "scan", 1_000, 500));
        Assert.False(throttle.TryAcquire("player-1", "scan", 1_499, 500));
        Assert.True(throttle.TryAcquire("player-1", "scan", 1_500, 500));
    }

    [Fact]
    public void TryAcquire_KeepsPlayersAndActionsIndependent()
    {
        var throttle = new PlayerRequestThrottle();

        Assert.True(throttle.TryAcquire("player-1", "scan", 1_000, 500));
        Assert.True(throttle.TryAcquire("player-2", "scan", 1_000, 500));
        Assert.True(throttle.TryAcquire("player-1", "deposit", 1_000, 500));
    }

    [Fact]
    public void TryAcquire_AcceptsAfterClockMovesBackwards()
    {
        var throttle = new PlayerRequestThrottle();

        Assert.True(throttle.TryAcquire("player-1", "scan", 5_000, 500));
        Assert.True(throttle.TryAcquire("player-1", "scan", 1_000, 500));
    }

    [Fact]
    public void ClearPlayer_RemovesOnlyThatPlayersEntries()
    {
        var throttle = new PlayerRequestThrottle();
        throttle.TryAcquire("player-1", "scan", 1_000, 500);
        throttle.TryAcquire("player-2", "scan", 1_000, 500);

        throttle.ClearPlayer("player-1");

        Assert.True(throttle.TryAcquire("player-1", "scan", 1_001, 500));
        Assert.False(throttle.TryAcquire("player-2", "scan", 1_001, 500));
    }

    [Theory]
    [InlineData(null, "scan")]
    [InlineData("", "scan")]
    [InlineData("player-1", null)]
    [InlineData("player-1", "")]
    public void TryAcquire_RejectsInvalidKeys(string? playerUid, string? action)
    {
        var throttle = new PlayerRequestThrottle();

        Assert.False(throttle.TryAcquire(playerUid, action, 1_000, 500));
    }
}
