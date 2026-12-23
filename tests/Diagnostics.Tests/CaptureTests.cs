using Modules.Diagnostics;
using Xunit;

public class CaptureTests
{
    [Fact]
    public void DistributionUsesNearestRankAndSlowestOnePercent()
    {
        var frames = new Distribution();
        for (int i = 1; i <= 100; i++) frames.Add(i);
        Assert.Equal(50, frames.Percentile(.5));
        Assert.Equal(95, frames.Percentile(.95));
        Assert.Equal(99, frames.Percentile(.99));
        Assert.Equal(10, frames.LowFps);
        Assert.Equal([84,67,50,0], frames.Over);
    }

    [Fact]
    public void ConcurrentSourcesCloseOnceAndRestart()
    {
        long now = 1;
        var samples = new List<Sample>();
        using var capture = new Capture(samples.Add, () => now);
        using (var interval = capture.Time("test.client", "read")) now += 5;
        Parallel.For(0, 1000, _ => capture.Record("test.server", "counter", 1));
        capture.Dispose();
        capture.Dispose();
        capture.Record("test.server","counter",1);
        Assert.Equal(1001, samples.Count);
        Assert.Equal(5, samples[0].Value);
        using var next = new Capture(samples.Add, () => now);
        next.Level = Level.Off;
        next.Record("test.client","off",1);
        next.Level = Level.Trace;
        now += 61000;
        Assert.Equal(Level.Detailed, next.Level);
        next.Cancel();
        Assert.False(next.Complete);
        Assert.Equal(1001, samples.Count);
    }

    [Fact]
    public void SlowDiskDropsWithoutBlockingAndFailureInvalidatesRun()
    {
        using var gate = new ManualResetEventSlim();
        using var capture = new Capture(_ => { gate.Wait(); throw new IOException("full"); }, () => 1, 2);
        for (int i=0; i<20; i++) capture.Record("test.client","count",1);
        Assert.True(capture.Dropped >= 17);
        gate.Set();
        capture.Dispose();
        Assert.False(capture.Complete);
        Assert.IsType<IOException>(capture.Error);
    }
}
