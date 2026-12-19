using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Comerciantes;

public sealed class SaturationCapSale
{
    public double TotalDays { get; set; }
    public int Units { get; set; }
    public double Gev { get; set; }
}

internal sealed class SaturationCapSnapshot
{
    public int SchemaVersion { get; set; }
    public Dictionary<long, Dictionary<string, List<SaturationCapSale>>> LocalUnits { get; set; } = new();
    public Dictionary<string, List<SaturationCapSale>> GlobalGev { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

// Read the same inclusive window as Prune without removing sales from the live ledger.
public readonly struct CapWindow
{
    private readonly List<SaturationCapSale>? _local;
    private readonly List<SaturationCapSale>? _global;
    private readonly double _day;
    private readonly double _window;

    internal CapWindow(List<SaturationCapSale>? local, List<SaturationCapSale>? global, double day, double window)
        => (_local, _global, _day, _window) = (local, global, day, window);

    public double Horizon(MarketItem item)
    {
        if (_window <= 0) return 0;
        double last = double.NegativeInfinity;
        if (item.MaxUnits > 0 && _local is { Count: > 0 }) last = _local.Max(e => e.TotalDays);
        if (item.MaxGev > 0 && _global is { Count: > 0 }) last = Math.Max(last, _global.Max(e => e.TotalDays));
        return Math.Max(0, last + _window - _day + 1e-8);
    }

    public (int Sold, double Volume) At(MarketItem item, double days)
    {
        if (_window <= 0 || days <= 0) return (item.Sold, item.Volume);
        long sold = 0;
        double volume = 0;
        if (item.MaxUnits > 0 && _local != null)
            foreach (var sale in _local)
                if (_day + days - sale.TotalDays <= _window) sold += sale.Units;
        if (item.MaxGev > 0 && _global != null)
            foreach (var sale in _global)
                if (_day + days - sale.TotalDays <= _window) volume += sale.Gev;
        return ((int)Math.Min(sold, int.MaxValue), volume);
    }
}

public sealed class SaturationCapLedger
{
    private const int CurrentSchemaVersion = 1;

    private Dictionary<long, Dictionary<string, List<SaturationCapSale>>> _localUnits = new();
    private Dictionary<string, List<SaturationCapSale>> _globalGev = new(StringComparer.OrdinalIgnoreCase);

    internal Action Checkpoint(long id, IEnumerable<string> families)
    {
        var original = _localUnits.GetValueOrDefault(id);
        var local = original?.ToDictionary(p => p.Key, p => p.Value.ToList(), StringComparer.OrdinalIgnoreCase);
        var global = families.Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(key => key,
            key => _globalGev.GetValueOrDefault(key)?.ToList());
        return () =>
        {
            if (local == null) _localUnits.Remove(id);
            else _localUnits[id] = local;
            foreach (var (key, entries) in global)
                if (entries != null) _globalGev[key] = entries;
                else _globalGev.Remove(key);
        };
    }

    public string ExportStateJson()
    {
        var snapshot = new SaturationCapSnapshot
        {
            SchemaVersion = CurrentSchemaVersion,
            LocalUnits = _localUnits,
            GlobalGev = _globalGev
        };
        return JsonConvert.SerializeObject(snapshot);
    }

    public void ImportStateJson(string? json)
    {
        ResetState();
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            JObject root = JObject.Parse(json);
            int schemaVersion = root.Value<int?>(nameof(SaturationCapSnapshot.SchemaVersion)) ?? 0;
            if (schemaVersion < CurrentSchemaVersion) return;

            SaturationCapSnapshot? snapshot = root.ToObject<SaturationCapSnapshot>();
            if (snapshot == null) return;

            _localUnits = SanitizeLocalUnits(snapshot.LocalUnits);
            _globalGev = SanitizeGev(snapshot.GlobalGev);
        }
        catch (Exception)
        {
            ResetState();
        }
    }

    public int GetUnits(long traderId, string saturationKey, double currentTotalDays, double windowDays)
    {
        if (string.IsNullOrWhiteSpace(saturationKey)) return 0;
        if (!_localUnits.TryGetValue(traderId, out Dictionary<string, List<SaturationCapSale>>? byKey)) return 0;
        if (!byKey.TryGetValue(saturationKey, out List<SaturationCapSale>? events)) return 0;

        Prune(events, currentTotalDays, windowDays);
        return (int)Math.Min(int.MaxValue, events.Sum(e => (long)e.Units));
    }

    public double GetGev(string saturationKey, double currentTotalDays, double windowDays)
    {
        if (string.IsNullOrWhiteSpace(saturationKey)) return 0;
        if (!_globalGev.TryGetValue(saturationKey, out List<SaturationCapSale>? events)) return 0;

        Prune(events, currentTotalDays, windowDays);
        return events.Sum(e => e.Gev);
    }

    public CapWindow Project(long id, string key, double day, double window) =>
        new(_localUnits.GetValueOrDefault(id)?.GetValueOrDefault(key), _globalGev.GetValueOrDefault(key), day, window);

    public void Record(
        long traderId,
        string saturationKey,
        double currentTotalDays,
        int units,
        double gev,
        double windowDays)
    {
        if (string.IsNullOrWhiteSpace(saturationKey)) return;

        if (units > 0)
        {
            if (!_localUnits.TryGetValue(traderId, out Dictionary<string, List<SaturationCapSale>>? byKey))
            {
                byKey = new Dictionary<string, List<SaturationCapSale>>(StringComparer.OrdinalIgnoreCase);
                _localUnits[traderId] = byKey;
            }
            if (!byKey.TryGetValue(saturationKey, out List<SaturationCapSale>? events))
            {
                events = [];
                byKey[saturationKey] = events;
            }

            events.Add(new SaturationCapSale { TotalDays = NormalizeDays(currentTotalDays), Units = units });
            Prune(events, currentTotalDays, windowDays);
        }

        if (gev > 0.0)
        {
            if (!_globalGev.TryGetValue(saturationKey, out List<SaturationCapSale>? events))
            {
                events = [];
                _globalGev[saturationKey] = events;
            }

            events.Add(new SaturationCapSale { TotalDays = NormalizeDays(currentTotalDays), Gev = gev });
            Prune(events, currentTotalDays, windowDays);
        }
    }

    public void PruneAll(double currentTotalDays, double windowDays)
    {
        foreach (long traderId in _localUnits.Keys.ToList())
        {
            Dictionary<string, List<SaturationCapSale>> byKey = _localUnits[traderId];
            foreach (string key in byKey.Keys.ToList())
            {
                Prune(byKey[key], currentTotalDays, windowDays);
                if (byKey[key].Count == 0) byKey.Remove(key);
            }
            if (byKey.Count == 0) _localUnits.Remove(traderId);
        }

        foreach (string key in _globalGev.Keys.ToList())
        {
            Prune(_globalGev[key], currentTotalDays, windowDays);
            if (_globalGev[key].Count == 0) _globalGev.Remove(key);
        }
    }

    private static void Prune(List<SaturationCapSale> events, double currentTotalDays, double windowDays)
    {
        if (windowDays <= 0.0) return;

        events.RemoveAll(sale =>
        {
            double age = currentTotalDays - sale.TotalDays;
            return age > windowDays;
        });
    }

    private static Dictionary<long, Dictionary<string, List<SaturationCapSale>>> SanitizeLocalUnits(
        Dictionary<long, Dictionary<string, List<SaturationCapSale>>>? source)
    {
        var result = new Dictionary<long, Dictionary<string, List<SaturationCapSale>>>();
        if (source == null) return result;

        foreach ((long traderId, Dictionary<string, List<SaturationCapSale>>? byKey) in source)
        {
            if (byKey == null) continue;

            var cleanByKey = new Dictionary<string, List<SaturationCapSale>>(StringComparer.OrdinalIgnoreCase);
            foreach ((string key, List<SaturationCapSale>? events) in byKey)
            {
                if (string.IsNullOrWhiteSpace(key) || events == null) continue;
                List<SaturationCapSale> clean = events
                    .Where(e => e != null && e.Units > 0)
                    .Select(e => new SaturationCapSale
                    {
                        TotalDays = NormalizeDays(e.TotalDays),
                        Units = Math.Max(0, e.Units)
                    })
                    .ToList();
                if (clean.Count > 0) cleanByKey[key] = clean;
            }

            if (cleanByKey.Count > 0) result[traderId] = cleanByKey;
        }

        return result;
    }

    private static Dictionary<string, List<SaturationCapSale>> SanitizeGev(
        Dictionary<string, List<SaturationCapSale>>? source)
    {
        var result = new Dictionary<string, List<SaturationCapSale>>(StringComparer.OrdinalIgnoreCase);
        if (source == null) return result;

        foreach ((string key, List<SaturationCapSale>? events) in source)
        {
            if (string.IsNullOrWhiteSpace(key) || events == null) continue;
            List<SaturationCapSale> clean = events
                .Where(e => e != null && e.Gev > 0.0)
                .Select(e => new SaturationCapSale
                {
                    TotalDays = NormalizeDays(e.TotalDays),
                    Gev = Math.Max(0.0, e.Gev)
                })
                .ToList();
            if (clean.Count > 0) result[key] = clean;
        }

        return result;
    }

    private static double NormalizeDays(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;

    private void ResetState()
    {
        _localUnits = new Dictionary<long, Dictionary<string, List<SaturationCapSale>>>();
        _globalGev = new Dictionary<string, List<SaturationCapSale>>(StringComparer.OrdinalIgnoreCase);
    }
}
