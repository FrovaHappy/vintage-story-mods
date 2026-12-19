using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.MathTools;

namespace Comerciantes;

public sealed partial class TraderSaturationState
{
    public Dictionary<string, FamilyReserve> Families { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public double MarketDay { get; set; }
    public double NextRotation { get; set; }
    public int Capital { get; set; } = 30;
    public TraderProsperity? Prosperity { get; set; }
    public TraderCash? Cash { get; set; }
    public BlockPos LastPos { get; set; } = new(0, 0, 0);
}

internal sealed class WorldSaturationSnapshot
{
    public int SchemaVersion { get; set; }
    public Dictionary<long, TraderSaturationState> Traders { get; set; } = new();
    public Dictionary<string, MarketRequest> Events { get; set; } = new();
    public Dictionary<string, double> GlobalVolumes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public double GlobalLastUpdatedTotalDays { get; set; }
    public Dictionary<string, double> GlobalRates { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Persistent market state and optional world-wide sales pressure.
/// </summary>
public sealed partial class WorldSaturationRegistry
{
    private const int CurrentSchemaVersion = 3;
    internal int Count => _traders.Count;

    private Dictionary<long, TraderSaturationState> _traders = new();
    private Dictionary<string, double> _globalVolumes = new(StringComparer.OrdinalIgnoreCase);
    private double _globalLastUpdatedTotalDays;
    private Dictionary<string, double> _globalRates = new(StringComparer.OrdinalIgnoreCase);

    internal Action Checkpoint(long id)
    {
        var saved = JObject.FromObject(_traders[id]).ToObject<TraderSaturationState>()!;
        var key = EventKey(_traders[id]);
        var regional = _events.GetValueOrDefault(key);
        var previous = regional == null ? null : regional with { };
        var global = new Dictionary<string, double>(_globalVolumes, StringComparer.OrdinalIgnoreCase);
        var rates = new Dictionary<string, double>(_globalRates, StringComparer.OrdinalIgnoreCase);
        var last = _globalLastUpdatedTotalDays;
        return () =>
        {
            _traders[id] = saved;
            if (previous != null) _events[key] = previous;
            else _events.Remove(key);
            _globalVolumes = global;
            _globalRates = rates;
            _globalLastUpdatedTotalDays = last;
        };
    }

    public void Prune(double day, ComerciantesConfig config)
    {
        AdvanceProsperity(day, config);
        foreach (var key in _events.Where(p => p.Value.Expires <= day).Select(p => p.Key).ToArray())
            _events.Remove(key);
        foreach (var state in _traders.Values)
        {
            if (state.AnchorsUntil <= day) state.Anchors.Clear();
            foreach (var (key, r) in state.Families.ToArray())
                if (r.Deviation == 0 && r.Spent == 0 && r.Pending == 0 && r.Outstanding == 0
                    && !state.Shelf.Any(l => l.Family == key) && state.Prosperity?.NetVolume.ContainsKey(key) != true)
                    state.Families.Remove(key);
        }
    }

    public string ExportStateJson()
    {
        var snapshot = new WorldSaturationSnapshot
        {
            SchemaVersion = CurrentSchemaVersion,
            Traders = _traders,
            Events = _events,
            GlobalVolumes = _globalVolumes,
            GlobalRates = _globalRates,
            GlobalLastUpdatedTotalDays = _globalLastUpdatedTotalDays
        };
        return JsonConvert.SerializeObject(snapshot);
    }

    public void ImportStateJson(string json)
    {
        var snapshot = JsonConvert.DeserializeObject<WorldSaturationSnapshot>(json);
        if (snapshot?.SchemaVersion != CurrentSchemaVersion) throw new InvalidDataException("Invalid market schema");
        _traders = snapshot.Traders;
        foreach (var state in _traders.Values)
        {
            if (state.NextRotation > state.MarketDay) continue;
            // Earlier saves stored the rotation end on orders, even for short requests.
            state.NextRotation = state.Orders.Values.Select(order => order.Resets)
                .Where(end => end > state.MarketDay && double.IsFinite(end)).DefaultIfEmpty().Min();
        }
        _events = snapshot.Events;
        _globalVolumes = snapshot.GlobalVolumes;
        _globalRates = snapshot.GlobalRates;
        _globalLastUpdatedTotalDays = snapshot.GlobalLastUpdatedTotalDays;
        Reindex();
    }

    public double GlobalVolume(double day, string group, ComerciantesConfig config)
    {
        ApplyDailyRecovery(_globalVolumes, _globalRates, ref _globalLastUpdatedTotalDays, day, config);
        return _globalVolumes.GetValueOrDefault(group);
    }

    public MarketCatalog Catalog { get; set; } = new();
    private int BaseCapital(string archetype) => Catalog.Traders.ContainsKey(archetype)
        ? Catalog.Trader(archetype).Capital : archetype == "artisan" ? 40 : 30;

    public TraderCash Cash(long id, BlockPos pos, double day, string archetype, int observed, ComerciantesConfig config)
    {
        var state = GetOrCreateState(id, pos, day);
        state.Capital = BaseCapital(archetype);
        state.Prosperity ??= new();
        state.Cash ??= new() { Balance = Math.Max(0, observed), LastDay = day, BaseCapital = BaseCapital(archetype) };
        AdvanceMarket(state, day, config);
        state.Cash.BaseCapital = BaseCapital(archetype);
        return state.Cash;
    }

    public void ScheduleRotation(long id, double end)
    {
        var state = Market(id);
        if (state.NextRotation == 0 && double.IsFinite(end) && end > state.MarketDay)
            state.NextRotation = end;
    }

    private static void AdvanceMarket(TraderSaturationState state, double day, ComerciantesConfig config)
    {
        var progress = state.Prosperity;
        if (progress == null) return;
        if (!double.IsFinite(day) || day < state.MarketDay) return;
        if (state.Orders.Count > 0)
            foreach (var key in state.Orders.Where(p => p.Value.Resets <= day).Select(p => p.Key).ToArray())
                state.Orders.Remove(key);
        foreach (double expiry in state.Shelf.Where(s => s.Expires <= day)
            .Select(s => s.Expires).Distinct().Order().ToArray())
        {
            var expired = state.Shelf.Where(s => s.Expires == expiry).ToArray();
            state.Shelf.RemoveAll(s => s.Expires == expiry);
            AdvanceMarketBeforeExpiry(Math.Max(state.MarketDay, expiry));
            foreach (var lot in expired)
                if (progress.Enabled && state.Families.TryGetValue(lot.Family, out var reserve))
                    reserve.Pending += Math.Max(0, lot.Stock * lot.Units - lot.ExcludedUnits);
        }
        AdvanceMarketBeforeExpiry(day);

        void AdvanceMarketBeforeExpiry(double end)
        {
            if (state.NextRotation > 0 && state.NextRotation <= end)
            {
                AdvanceCycles(state.NextRotation);
                state.NextRotation = 0;
                double capacity = config.CapacityMultiplier * progress.CapacityMultiplier;
                double carry = config.EconomyMode switch
                {
                    EconomyMode.VeryEasy => 0, EconomyMode.Easy => .05,
                    EconomyMode.Hard => .2, EconomyMode.Extreme => .3, _ => .1
                };
                foreach (var reserve in state.Families.Values)
                {
                    // Rotation clears excess goods, never scarcity, cash or personal credit.
                    reserve.Deviation = Math.Min(reserve.Deviation, reserve.Target * capacity * carry);
                    reserve.Spent = Math.Min(reserve.Spent, state.Capital * capacity * carry);
                    if (reserve.Deviation == 0) reserve.DeadlineRate = 0;
                }
            }
            AdvanceCycles(end);
        }

        void AdvanceCycles(double end)
        {
            while (progress.Enabled && progress.CycleStart is double start && progress.Closes <= end
                && (progress.NetVolume.Count > 0 || progress.Points > 0 && !progress.PreserveIdle
                    || progress.Rules.CycleDays != config.Prosperity.CycleDays
                    || state.Families.Values.Any(f => f.Pending > 0 && f.Rate > 0)))
            {
                Settle(progress.Closes);
                if (progress.CycleStart == start) break;
            }
            Settle(end);
        }

        void Settle(double until)
        {
            double capacity = config.CapacityMultiplier * progress.CapacityMultiplier;
            foreach (var (family, reserve) in state.Families)
            {
                // Older saves can have a world deadline but no rate. Restore it once,
                // before consuming elapsed time, without extending it on each query.
                if (reserve.DeadlineRate == 0 && !reserve.AutomaticFamilyOverride && reserve.Deviation != 0)
                    reserve.SetDeadline(Deadline(config, family));
                // Shelf stock released at expiry may already be at equilibrium. Consume its
                // pending contribution at the normal rate without moving the reserve twice.
                double elapsed = until - state.MarketDay;
                double absorbed = Math.Min(elapsed * reserve.Daily(capacity, config), reserve.Pending);
                reserve.Recover(elapsed, capacity, config);
                reserve.Pending -= absorbed;
                if (absorbed > 0)
                    progress.Record(state.MarketDay, family, absorbed * reserve.Reference, state.Capital, config);
            }
            state.Cash?.Recover(until, progress, config);
            progress.Advance(until, config);
            state.MarketDay = until;
        }
    }

    public void AdvanceProsperity(double day, ComerciantesConfig config)
    {
        foreach (var state in _traders.Values)
            AdvanceMarket(state, day, config);
    }

    public void ChangeRules(double day, ComerciantesConfig before, ComerciantesConfig after)
    {
        AdvanceProsperity(day, before);
        ApplyDailyRecovery(_globalVolumes, _globalRates, ref _globalLastUpdatedTotalDays, day, before);
        RepriceRates(_globalVolumes, _globalRates);
        foreach (var state in _traders.Values)
        {
            if (before.ProsperityEnabled != after.ProsperityEnabled)
            {
                state.Prosperity?.Advance(state.MarketDay, after);
                foreach (var reserve in state.Families.Values) reserve.Pending = 0;
                for (int i = 0; i < state.Shelf.Count; i++)
                {
                    var lot = state.Shelf[i];
                    state.Shelf[i] = lot with { ExcludedUnits = lot.Stock * lot.Units };
                }
            }
            foreach (var (key, reserve) in state.Families)
                if (Deadline(before, key) != Deadline(after, key))
                {
                    reserve.AutomaticFamilyOverride = after.SaturationCaps.GetValueOrDefault(key)?.MaxDemandRecoveryDays == 0;
                    reserve.SetDeadline(Deadline(after, key));
                }
        }
        void RepriceRates(Dictionary<string, double> volumes, Dictionary<string, double> rates)
        {
            foreach ((string group, double volume) in volumes)
                if (Deadline(before, group) != Deadline(after, group))
                    SetDeadline(group, volume, rates, after);
        }
    }

    public double Capacity(long id, double day, ComerciantesConfig config)
    {
        if (!_traders.TryGetValue(id, out var state) || state.Prosperity is not { } progress) return config.CapacityMultiplier;
        AdvanceMarket(state, day, config);
        return progress.CapacityMultiplier * config.CapacityMultiplier;
    }

    public double EvaluateMultiplier(double volume, ComerciantesConfig config)
    {
        if (volume <= 0.0) return 1.0;
        double ratio = volume / Math.Max(0.01, config.SaturationS50);
        double factor = 1.0 / (1.0 + Math.Pow(ratio, config.SaturationCurvePower));
        return Math.Max(config.SaturationMinFloor, factor);
    }

    public void RecordGlobal(double day, string group, double deltaGev, ComerciantesConfig config)
    {
        if (!double.IsFinite(deltaGev) || deltaGev <= 0 || !double.IsFinite(day)) return;
        _globalVolumes[group] = GlobalVolume(day, group, config) + deltaGev;
        SetDeadline(group, _globalVolumes[group], _globalRates, config);
    }

    private static double Deadline(ComerciantesConfig config, string group) =>
        config.SaturationCaps.GetValueOrDefault(group)?.MaxDemandRecoveryDays ?? config.MaxDemandRecoveryDays;

    private static void SetDeadline(string group, double volume, Dictionary<string, double> rates, ComerciantesConfig config)
    {
        double days = Deadline(config, group);
        if (days > 0) rates[group] = volume / days;
        else rates.Remove(group);
    }

    private TraderSaturationState GetOrCreateState(long traderId, BlockPos pos, double currentTotalDays)
    {
        if (!_traders.TryGetValue(traderId, out TraderSaturationState? state))
        {
            state = new TraderSaturationState
            {
                LastPos = pos.Copy(),
                MarketDay = currentTotalDays
            };
            _traders[traderId] = state;
            Index(traderId, pos);
        }
        else if (!state.LastPos.Equals(pos))
        {
            _zones[Zone(state.LastPos)].Remove(traderId);
            state.LastPos = pos.Copy();
            Index(traderId, pos);
        }
        return state;
    }

    private static void ApplyDailyRecovery(
        Dictionary<string, double> volumes,
        Dictionary<string, double> rates,
        ref double lastUpdatedTotalDays,
        double currentTotalDays,
        ComerciantesConfig config)
    {
        double elapsedDays = currentTotalDays - lastUpdatedTotalDays;
        if (!double.IsFinite(elapsedDays) || elapsedDays <= 0) return;

        double ordinary = config.SaturationRecoveryPerDay * config.RecoveryMultiplier;
        foreach (string key in volumes.Keys.ToList())
        {
            if (!rates.ContainsKey(key)) SetDeadline(key, volumes[key], rates, config);
            double recovery = elapsedDays * Math.Max(ordinary, rates.GetValueOrDefault(key));
            double next = Math.Max(0.0, volumes[key] - recovery);
            if (next <= 0)
            {
                volumes.Remove(key);
                rates.Remove(key);
            }
            else
            {
                volumes[key] = next;
            }
        }
        lastUpdatedTotalDays = currentTotalDays;
    }
}
