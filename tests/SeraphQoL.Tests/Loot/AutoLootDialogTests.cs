using SeraphQoL.Loot;
using Xunit;

namespace SeraphQoL.Tests;

public sealed class AutoLootDialogTests
{
    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void OnlyLatestTargetCanReopenOnce(bool leftovers, int expected)
    {
        var pending = new AutoLootDialog();
        int opened = 0;
        Assert.True(pending.Defer(1, 0, () => opened += 10));
        Assert.True(pending.Defer(2, 10, () => opened++));
        pending.Complete(1, pending.RequestId, true);
        pending.Complete(2, pending.RequestId, leftovers);
        pending.Complete(2, pending.RequestId, true);
        pending.Tick(5000);
        Assert.Equal(expected, opened);
    }

    [Fact]
    public void TimeoutRestoresAccessAndSecondClickUsesVanilla()
    {
        var pending = new AutoLootDialog();
        int opened = 0;
        pending.Defer(1, 100, () => opened++);
        pending.Tick(101);
        Assert.Equal(0, opened);
        pending.Tick(5000);
        pending.Complete(1, pending.RequestId, true);
        Assert.Equal(1, opened);
        pending.Defer(2, 5001, () => opened++);
        Assert.False(pending.Defer(2, 5002, () => opened++));
        pending.Complete(2, pending.RequestId, true);
        pending.Defer(3, 5003, () => opened++);
        pending.Reset();
        pending.Tick(10000);
        Assert.Equal(1, opened);
    }
}
