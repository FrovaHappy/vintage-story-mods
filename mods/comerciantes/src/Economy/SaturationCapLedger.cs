using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Server;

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

public sealed class SaturationCapSimulation
{
    public Dictionary<string, int> UnitsAdded { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, double> GevAdded { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Ledger de cupos con ventana movil: unidades por comerciante y GEV global compartido.
/// La saturacion de precio sigue viviendo en <see cref="WorldSaturationRegistry"/>.
/// </summary>
public sealed class SaturationCapLedger
{
    private const string SaveKey = "tradersoverhaul_saturation_caps";
    private const int CurrentSchemaVersion = 1;

    private Dictionary<long, Dictionary<string, List<SaturationCapSale>>> _localUnits = new();
    private Dictionary<string, List<SaturationCapSale>> _globalGev = new(StringComparer.OrdinalIgnoreCase);

    public void Load(ICoreServerAPI sapi)
    {
        byte[]? raw = sapi.WorldManager.SaveGame.GetData(SaveKey);
        if (raw == null || raw.Length == 0)
        {
            ResetState();
            return;
        }

        ImportStateJson(System.Text.Encoding.UTF8.GetString(raw));
    }

    public void Save(ICoreServerAPI sapi)
    {
        string json = ExportStateJson();
        sapi.WorldManager.SaveGame.StoreData(SaveKey, System.Text.Encoding.UTF8.GetBytes(json));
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
        return events.Sum(e => e.Units);
    }

    public double GetGev(string saturationKey, double currentTotalDays, double windowDays)
    {
        if (string.IsNullOrWhiteSpace(saturationKey)) return 0;
        if (!_globalGev.TryGetValue(saturationKey, out List<SaturationCapSale>? events)) return 0;

        Prune(events, currentTotalDays, windowDays);
        return events.Sum(e => e.Gev);
    }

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
                    .Take(10_000)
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
                .Take(10_000)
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
