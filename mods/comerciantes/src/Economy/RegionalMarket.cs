using Vintagestory.API.MathTools;

namespace Comerciantes;

public sealed record ResaleLot(int Slot, string Code, string Family, byte[] Bytes, double Units,
    double Anchor, double Expires, int Stock, double ExcludedUnits = 0);

public sealed partial class TraderSaturationState
{
    public Dictionary<string, int> Credits { get; set; } = new();
    public List<ResaleLot> Shelf { get; set; } = [];
    public Dictionary<string, int> Counters { get; set; } = new();
    public Dictionary<string, double> Anchors { get; set; } = new();
    public double AnchorsUntil { get; set; }

    public int Display(ResaleLot template, int count, int stackSize)
    {
        int tally = count + Counters.GetValueOrDefault(template.Family, stackSize == 1 ? 3 : 0);
        Counters[template.Family] = tally % 4;
        int remaining = tally / 4;
        double exclude = Prosperity?.Enabled == false ? count * template.Units
            : Families.GetValueOrDefault(template.Family)?.Outstanding ?? 0;
        double Excluded(int added)
        {
            double amount = Math.Min(exclude, added * template.Units);
            exclude -= amount;
            return amount;
        }
        for (int i = 0; i < Shelf.Count && remaining > 0; i++)
        {
            var lot = Shelf[i];
            if (lot.Code != template.Code || lot.Family != template.Family || lot.Units != template.Units
                || lot.Expires != template.Expires || lot.Anchor != template.Anchor
                || !lot.Bytes.SequenceEqual(template.Bytes)) continue;
            int add = Math.Min(remaining, Math.Max(0, stackSize - lot.Stock));
            Shelf[i] = lot with { Stock = lot.Stock + add, ExcludedUnits = lot.ExcludedUnits + Excluded(add) };
            remaining -= add;
        }
        while (remaining > 0 && Shelf.Count < 4 && stackSize > 0)
        {
            int slot = Enumerable.Range(1000, 4).First(i => Shelf.All(lot => lot.Slot != i));
            int add = Math.Min(remaining, stackSize);
            Shelf.Add(template with { Slot = slot, Stock = add, ExcludedUnits = Excluded(add) });
            remaining -= add;
        }
        return tally / 4 - remaining;
    }
}

public sealed partial class WorldSaturationRegistry
{
    public TraderSaturationState Market(long id) => _traders[id];
    private readonly Dictionary<(int, int, int), HashSet<long>> _zones = new();
    private static (int, int, int) Zone(BlockPos p) => (p.dimension, p.X >> 11, p.Z >> 11);
    private void Index(long id, BlockPos pos)
    {
        var key = Zone(pos);
        if (!_zones.TryGetValue(key, out var ids)) _zones[key] = ids = [];
        ids.Add(id);
    }

    private void Reindex()
    {
        _zones.Clear();
        foreach (var (id, trader) in _traders) Index(id, trader.LastPos);
    }

    public double LowestAnchor(long id, string family, double day, ComerciantesConfig cfg)
    {
        var state = Market(id);
        double lowest = double.PositiveInfinity;
        void Include(TraderSaturationState other)
        {
            if (other.AnchorsUntil > day && other.Anchors.TryGetValue(family, out double price))
                lowest = Math.Min(lowest, price);
        }
        Include(state);
        double radius = cfg.SaturationSpilloverRadius;
        if (radius <= 0 || cfg.SaturationScope != SaturationScope.NearbyPartial) return lowest;
        var (dim, x, z) = Zone(state.LastPos);
        int span = (int)Math.Ceiling(radius / 2048);
        for (int a = x - span; a <= x + span; a++)
        for (int b = z - span; b <= z + span; b++)
            if (_zones.TryGetValue((dim, a, b), out var ids))
                foreach (var other in ids)
                    if (other != id && state.LastPos.DistanceTo(_traders[other].LastPos) < radius)
                        Include(_traders[other]);
        return lowest;
    }

    public double Region(long id, BlockPos pos, double day, string family, ComerciantesConfig cfg)
    {
        double radius = cfg.SaturationSpilloverRadius;
        if (cfg.SaturationScope != SaturationScope.NearbyPartial || radius <= 0) return 1;
        var (dim, x, z) = Zone(pos);
        int span = (int)Math.Ceiling(radius / 2048);
        double pressure = 0;
        for (int a = x - span; a <= x + span; a++)
        for (int b = z - span; b <= z + span; b++)
        {
            if (!_zones.TryGetValue((dim, a, b), out var ids)) continue;
            foreach (var other in ids)
            {
                if (other == id) continue;
                var state = _traders[other];
                if (!state.Families.TryGetValue(family, out var reserve) || reserve.Target <= 0) continue;
                double distance = pos.DistanceTo(state.LastPos);
                if (distance >= radius) continue;
                AdvanceMarket(state, day, cfg);
                pressure += reserve.Deviation / (reserve.Target * Capacity(other, day, cfg)) * (1 - distance / radius);
            }
        }
        return Math.Clamp(1 - pressure * cfg.SaturationSpilloverFactor, .4, 1.6);
    }

    public TraderProsperity Progress(long id, double day, ComerciantesConfig cfg)
    {
        var state = _traders[id];
        state.Prosperity ??= new();
        AdvanceMarket(state, day, cfg);
        return state.Prosperity;
    }

    public void Move(long id, BlockPos pos, double day, string archetype, string family,
        FamilyReserve initial, double units, double spent, double held, bool resale, ComerciantesConfig cfg,
        bool requested = false, double? recoveryDays = null)
    {
        var state = GetOrCreateState(id, pos, day);
        state.Capital = BaseCapital(archetype);
        var progress = Progress(id, day, cfg);
        if (!state.Families.TryGetValue(family, out var reserve))
            state.Families[family] = reserve = initial;
        double immediate = 0;
        if (progress.Enabled && units > 0)
        {
            double returned = Math.Min(reserve.Outstanding, units);
            reserve.Outstanding -= returned;
            double delivered = units - Math.Max(held, returned);
            double supplied = requested ? delivered : Math.Min(delivered, Math.Max(0, -reserve.Deviation - returned));
            reserve.Pending += delivered - supplied;
            double soldThisCycle = Math.Max(0, -progress.NetVolume.GetValueOrDefault(family));
            immediate = supplied + Math.Min(returned, soldThisCycle / reserve.Reference);
        }
        else if (progress.Enabled && !resale)
        {
            double cancelled = Math.Min(-units, reserve.Pending);
            reserve.Pending -= cancelled;
            immediate = units + cancelled;
            reserve.Outstanding -= immediate;
        }
        progress.Record(state.MarketDay, family, immediate * reserve.Reference, state.Capital, cfg);
        reserve.AutomaticFamilyOverride = recoveryDays == 0;
        reserve.Move(units, spent, progress.CapacityMultiplier * cfg.CapacityMultiplier, recoveryDays ?? Deadline(cfg, family));
    }
}
