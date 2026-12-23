using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Modules.Diagnostics;

internal sealed class Report : IDisposable
{
    private readonly string directory;
    private readonly object run;
    private readonly StreamWriter series, operations;
    private readonly Dictionary<string, Distribution> phases = new();
    private readonly Dictionary<string, Cost> features = new();
    private int? providers, duplicates, known;
    private sealed class Cost
    {
        public long Count { get; private set; }
        public double TotalMs { get; private set; }
        public double MeanMs => TotalMs / Count;
        public double MaxMs { get; private set; }
        public void Add(double ms)
        {
            Count++;
            TotalMs += ms;
            MaxMs = Math.Max(MaxMs, ms);
        }
    }
    private long peak;
    private int pending;
    private long draws, refreshes;
    private double drawMs, refreshMs;
    private double? MeanDraw => draws == 0 ? null : drawMs / draws;
    private double? MeanRefresh => refreshes == 0 ? null : refreshMs / refreshes;

    public Report(string directory, object run)
    {
        this.directory = directory;
        this.run = run;
        Directory.CreateDirectory(directory);
        Metadata(false, 0);
        series = File.CreateText(Path.Combine(directory, "series.csv"));
        try
        {
            series.WriteLine("elapsed_ms,source,metric,value");
            operations = File.CreateText(Path.Combine(directory, "operations.jsonl"));
        }
        catch { series.Dispose(); throw; }
    }

    public void Accept(Sample sample)
    {
        if (sample.Source == "frame")
        {
            if (!phases.TryGetValue(sample.Name, out var distribution))
                phases.Add(sample.Name, distribution = new());
            distribution.Add(sample.Value);
        }
        if (sample.Source == "process" && sample.Name == "rss.bytes") peak = Math.Max(peak, (long)sample.Value);
        if (sample.Source == "setting.client")
        {
            if (sample.Name == "providers") providers = Math.Max(providers ?? 0, (int)sample.Value);
            if (sample.Name == "duplicates") duplicates = Math.Max(duplicates ?? 0, (int)sample.Value);
        }
        if (sample.Source == "traders.client" && sample.Name == "known") known = (int)sample.Value;
        string? operation = (sample.Source, sample.Name) switch
        {
            ("setting.client", "open.ms") => "setting.open",
            ("setting.client", "close.ms") => "setting.close",
            ("qol.client", "activity.ms") => "qol.activity",
            ("qol.client", "animals.ms") => "qol.animals",
            ("qol.client", "beehive.ms") => "qol.beehive",
            ("qol.client", "compass.ms") => "qol.compass",
            ("qol.client", "ground.ms") => "qol.ground",
            ("qol.client", "interaction.ms") => "qol.interaction",
            ("traders.client", "directory.ms") => known switch
            {
                null => "traders.unknown",
                0 => "traders.empty",
                <= 10 => "traders.1-10",
                <= 50 => "traders.11-50",
                _ => "traders.51+"
            },
            _ => null
        };
        if (operation != null && double.IsFinite(sample.Value) && sample.Value >= 0)
        {
            if (!features.TryGetValue(operation, out var cost)) features.Add(operation, cost = new());
            cost.Add(sample.Value);
            if (sample.Source == "traders.client") known = null;
        }
        if (sample.Source == "panel.client")
        {
            if (sample.Name == "draw.ms") { draws++; drawMs += sample.Value; }
            if (sample.Name == "refresh.ms") { refreshes++; refreshMs += sample.Value; }
        }
        if (sample.Source is "frame" or "process")
            series.WriteLine(FormattableString.Invariant($"{sample.Milliseconds},{sample.Source},{sample.Name},{sample.Value:R}"));
        else operations.WriteLine(JsonSerializer.Serialize(sample));
        if (sample.Source == "route.client" && sample.Name is "finished" or "failed")
        {
            operations.Flush();
            File.WriteAllText(Path.Combine(directory, "route.done"), sample.Name);
        }
        if (++pending < 256) return;
        series.Flush();
        operations.Flush();
        pending = 0;
    }

    private void Metadata(bool complete, long dropped)
    {
        string path = Path.Combine(directory, "metadata.json");
        var stats = phases.ToDictionary(pair => pair.Key, pair => new {
            median = pair.Value.Percentile(.5), p95 = pair.Value.Percentile(.95),
            p99 = pair.Value.Percentile(.99), fps = pair.Value.Fps, lowFps = pair.Value.LowFps
        });
        var panelCost = new { draws, refreshes, meanDrawMs = MeanDraw, meanRefreshMs = MeanRefresh };
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(new { schema = 1, complete, dropped,
            peakResidentBytes = peak, run, phases = stats, panelCost, features, maxProviders = providers,
            maxDuplicateProviders = duplicates }));
        File.Move(path + ".tmp", path, true);
    }

    public void Finish(bool complete, long dropped)
    {
        Dispose();
        complete &= dropped == 0 && phases.Values.Any(p => p.Count > 0);
        var text = new StringBuilder("# Seraph Diagnostics\n\n");
        text.AppendLine($"Complete: {complete}. Dropped: {dropped}. Sampled process RSS peak: {peak} bytes.\n");
        text.AppendLine("|Phase|Frames|Median ms|p95 ms|p99 ms|FPS|1% low FPS|>16.67/33.33/50/100 ms|");
        text.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var (phase, f) in phases)
            text.AppendLine(CultureInfo.InvariantCulture,
                $"|{phase}|{f.Count}|{f.Percentile(.5)}|{f.Percentile(.95)}|{f.Percentile(.99)}|{f.Fps:F2}|{f.LowFps:F2}|{string.Join('/', f.Over)}|");
        if (draws > 0) text.AppendLine(CultureInfo.InvariantCulture, $"\nPanel draw: {draws} calls, mean {MeanDraw:F6} ms.");
        if (refreshes > 0) text.AppendLine(CultureInfo.InvariantCulture, $"\nPanel texture refresh: {refreshes} calls, mean {MeanRefresh:F6} ms.");
        if (providers.HasValue) text.AppendLine($"\nSetting: up to {providers} distinct providers; peak duplicate registrations: {duplicates}.");
        if (features.Count > 0)
        {
            text.AppendLine("\n|Observed operation|Calls|Mean ms|Max ms|Total ms|\n|---|---:|---:|---:|---:|");
            foreach (var (name, cost) in features.OrderBy(p => p.Key))
                text.AppendLine(CultureInfo.InvariantCulture,
                    $"|{name}|{cost.Count}|{cost.MeanMs:F6}|{cost.MaxMs:F6}|{cost.TotalMs:F3}|");
            text.AppendLine("\nTrader groups use known entries per directory update. Unobserved operations are omitted.");
        }
        text.AppendLine("\nFrame bins: 0.1 ms, capped at 1000 ms. CPU, allocations and GC are process totals. Process I/O, first visible pixels, vanilla view completion and map/world save timings unavailable.");
        File.WriteAllText(Path.Combine(directory, "summary.md"), text.ToString());
        Metadata(complete, dropped);
    }

    public void Dispose()
    {
        try { series.Dispose(); }
        finally { operations.Dispose(); }
    }
}
