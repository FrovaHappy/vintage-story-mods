using System.Text.Json;
using Modules.Diagnostics;
using Xunit;

public class ReportTests
{
    [Fact]
    public void PressureRouteVisitsEveryCellTwiceAndCloses()
    {
        var route = new Route(stress: true);
        var cells = new List<(int X, int Z)>();
        for (long t = 30000; t < 300000 && !route.Done; t += 500)
            if (route.Next(t) == "sweep") cells.Add(route.Offset);
        Assert.True(route.Done);
        Assert.Equal(162, cells.Count);
        Assert.Equal(81, cells.Distinct().Count());
        Assert.Equal(cells.Take(81), cells.Skip(81));
        Assert.Contains((-1024, -1024), cells);
        Assert.Contains((1024, 1024), cells);
    }

    [Fact]
    public void FeatureSummarySeparatesDirectorySizesAndUnpairedUpdates()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            using var report = new Report(dir.FullName, new { });
            report.Accept(new(1, "frame", "idle", 10));
            report.Accept(new(2, "setting.client", "duplicates", 1));
            report.Accept(new(3, "qol.client", "ground.ms", .5));
            report.Accept(new(4, "qol.client", "ground.ms", 1.5));
            report.Accept(new(5, "traders.client", "known", 11));
            report.Accept(new(6, "traders.client", "directory.ms", 5));
            report.Accept(new(7, "traders.client", "directory.ms", 2));
            report.Finish(true, 0);
            using var json = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir.FullName, "metadata.json")));
            Assert.Equal(1, json.RootElement.GetProperty("maxDuplicateProviders").GetInt32());
            var features = json.RootElement.GetProperty("features");
            Assert.Equal(1, features.GetProperty("qol.ground").GetProperty("MeanMs").GetDouble());
            Assert.Equal(5, features.GetProperty("traders.11-50").GetProperty("MaxMs").GetDouble());
            Assert.Equal(2, features.GetProperty("traders.unknown").GetProperty("TotalMs").GetDouble());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void OnlyOneSessionCanPublishAndStaleCloseCannotStopItsSuccessor()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            string PathFor(int i) => Path.Combine(dir.FullName, i.ToString());
            Session? Start(int i) => Session.TryStart(PathFor(i), new { }, () => 42);
            File.WriteAllText(PathFor(0), "occupied");
            Assert.Throws<IOException>(() => Start(0));
            var attempts = new Session?[16];
            Parallel.For(1, 16, i => attempts[i] = Start(i));
            var session = Assert.Single(attempts.OfType<Session>());
            Assert.Single(dir.GetDirectories());
            session.Capture.Record("frame", "idle", 10);
            session.Finish(true);
            using var successor = Start(16)!;
            session.Dispose();
            Assert.Null(Start(17));
            successor.Capture.Record("frame", "idle", 10);
            successor.Dispose();
            Assert.Contains("\"complete\":false", File.ReadAllText(Path.Combine(PathFor(16), "metadata.json")));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void OnlyPublishCompletionAfterFlushingBothStreams()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            using var report = new Report(dir.FullName, new { profile = "test" });
            string meta = Path.Combine(dir.FullName, "metadata.json");
            Assert.Contains("\"complete\":false", File.ReadAllText(meta));
            report.Accept(new(10, "frame", "idle", 18));
            report.Accept(new(11, "atlas.client", "read.ms", 1));
            report.Accept(new(12, "panel.client", "draw.ms", .01));
            report.Accept(new(13, "panel.client", "draw.ms", .03));
            report.Accept(new(14, "panel.client", "refresh.ms", 1.25));
            string signal = Path.Combine(dir.FullName, "route.done");
            Assert.False(File.Exists(signal));
            report.Accept(new(15, "route.client", "finished", 1));
            Assert.True(File.Exists(signal));
            report.Finish(true, 0);
            Assert.Contains("idle", File.ReadAllText(Path.Combine(dir.FullName, "summary.md")));
            Assert.Equal(2, File.ReadAllLines(Path.Combine(dir.FullName, "series.csv")).Length);
            Assert.Contains("read.ms", File.ReadAllText(Path.Combine(dir.FullName, "operations.jsonl")));
            using var json = JsonDocument.Parse(File.ReadAllText(meta));
            Assert.True(json.RootElement.GetProperty("complete").GetBoolean());
            var panel = json.RootElement.GetProperty("panelCost");
            Assert.Equal(.02, panel.GetProperty("meanDrawMs").GetDouble(), 6);
            Assert.Equal(1.25, panel.GetProperty("meanRefreshMs").GetDouble());
            Assert.Equal(2, panel.GetProperty("draws").GetInt32());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void RouteHasTwoIdleWindowsAndRejectsLateSteps()
    {
        var route = new Route();
        Assert.Null(route.Next(29999));
        var steps = new List<string>();
        for (long t = 30000; t < 250000 && !route.Done; t += 500)
            if (route.Next(t) is { } action) steps.Add(action);
        Assert.Equal(11, steps.Count(a => a == "open"));
        Assert.Equal(50, steps.Count(a => a.StartsWith("zoom")));
        Assert.Equal(4, steps.Count(a => a.StartsWith("pan")));
        Assert.True(route.Done);
        Assert.False(route.Failed);
        var stalled = new Route();
        Assert.Null(stalled.Next(50000));
        Assert.True(stalled.Failed);
    }
}
