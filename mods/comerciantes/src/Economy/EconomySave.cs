using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Comerciantes;

public sealed record LegacyProduct(string Family, double Units, double Reference, double Target, double Rate);

// A single record publishes all three registries and serves as the migration marker.
public static class EconomySave
{
    private sealed class LegacyMarket
    {
        public double LastUpdatedTotalDays { get; set; }
        public Dictionary<string, double> VolumesByGroup { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }
    public const string Current = "tradersoverhaul_economy";
    public const string Backup = "tradersoverhaul_before_economy";
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly string[] Keys =
        ["tradersoverhaul_world_saturation", "tradersoverhaul_saturation_caps", "tradersoverhaul_known_traders"];

    private static JObject Read(byte[] bytes) => JObject.Parse(Utf8.GetString(bytes),
        new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

    private static void Require(bool ok)
    {
        if (!ok) throw new InvalidDataException("Invalid trader economy snapshot or unsupported version.");
    }

    public static bool Open(Func<string, byte[]?> get, Action<string, byte[]> put, ComerciantesConfig cfg,
        double day, Func<string, LegacyProduct> resolve, WorldSaturationRegistry world, SaturationCapLedger caps,
        KnownTradersRegistry directory, Func<bool> removeDefaultCap, Action<string> error)
    {
        try
        {
            if (get(Current) is { } current)
            {
                var data = Read(current);
                Require(data.Value<int>("SchemaVersion") == 3);
                Restore((JObject)data["World"]!, (JObject)data["Caps"]!, (JObject)data["Directory"]!);
                return true;
            }
            if (get(Backup) is not { } backup)
            {
                backup = Utf8.GetBytes(JsonConvert.SerializeObject(new { Config = cfg, Original = Keys.ToDictionary(k => k, get) }));
                put(Backup, backup);
            }
            var saved = Read(backup);
            var source = saved["Original"]!.ToObject<Dictionary<string, byte[]?>>()!;
            var old = saved["Config"]!.ToObject<ComerciantesConfig>()!;
            JObject File(int i) => source[Keys[i]] is { } bytes ? Read(bytes) : new();
            var markets = File(0);
            var ledger = File(1);
            var visits = File(2);
            Require(double.IsFinite(day) && day >= 0 && (markets.Value<int?>("SchemaVersion") ?? 0) is >= 0 and <= 2);
            Require((ledger.Value<int?>("SchemaVersion") ?? 0) is 0 or 1);
            if (!markets.ContainsKey("Traders") && !markets.ContainsKey("GlobalVolumes"))
                markets = new JObject { ["Traders"] = markets };
            if (!visits.ContainsKey("SchemaVersion"))
                visits = new JObject { ["SchemaVersion"] = 2, ["Players"] = visits, ["Markets"] = new JObject() };
            var snapshot = markets.ToObject<WorldSaturationSnapshot>()!;
            var sales = ledger.ToObject<SaturationCapSnapshot>()!;
            Validate(snapshot, sales, visits);
            Migrate(snapshot, sales, day, old, resolve, markets["Traders"]?.ToObject<Dictionary<long, LegacyMarket>>() ?? []);
            snapshot.SchemaVersion = 3;
            sales.SchemaVersion = 1;
            Restore(JObject.FromObject(snapshot), JObject.FromObject(sales), visits);
            var result = Encode(world, caps, directory);
            if (old.SaturationMaxUnits == 2 && cfg.SaturationMaxUnits == 2) Require(removeDefaultCap());
            put(Current, result);
            return true;
        }
        catch (Exception ex)
        {
            error($"[TradersOverhaul] Economy locked; restore the matching world and settings. {ex.GetType().Name}: {ex.Message}");
            return false;
        }

        void Restore(JObject market, JObject ledger, JObject visits)
        {
            Require(market.Value<int>("SchemaVersion") == 3 && ledger.Value<int>("SchemaVersion") == 1
                && market["Traders"] is JObject && ledger["LocalUnits"] is JObject && ledger["GlobalGev"] is JObject);
            var snapshot = market.ToObject<WorldSaturationSnapshot>()!;
            Validate(snapshot, ledger.ToObject<SaturationCapSnapshot>()!, visits);
            world.ImportStateJson(JsonConvert.SerializeObject(market));
            caps.ImportStateJson(JsonConvert.SerializeObject(ledger));
            directory.ImportStateJson(JsonConvert.SerializeObject(visits));
            Require(world.Count == snapshot.Traders.Count);
        }
    }

    public static byte[] Encode(WorldSaturationRegistry world, SaturationCapLedger caps, KnownTradersRegistry directory) =>
        Utf8.GetBytes($"{{\"SchemaVersion\":3,\"World\":{world.ExportStateJson()}," +
            $"\"Caps\":{caps.ExportStateJson()},\"Directory\":{directory.ExportStateJson()}}}");

    private static void Validate(WorldSaturationSnapshot snapshot, SaturationCapSnapshot sales, JObject visits)
    {
        static bool Amount(double value) => double.IsFinite(value) && value >= 0;
        static bool Request(MarketRequest r) => Amount(r.Funds) && Amount(r.Units) && Amount(r.Expires)
            && Amount(r.Resets) && r.Resets >= r.Expires && !string.IsNullOrWhiteSpace(r.Category);
        Require(snapshot.Events.Values.All(Request) && snapshot.GlobalVolumes.Values.All(Amount)
            && snapshot.GlobalRates.Values.All(Amount)
            && Amount(snapshot.GlobalLastUpdatedTotalDays));
        foreach (var (id, s) in snapshot.Traders)
        {
            Require(id > 0 && Amount(s.MarketDay) && Amount(s.NextRotation) && s.LastPos != null
                && Amount(s.AnchorsUntil) && s.Capital is > 0 and <= 100000
                && s.Credits.Values.All(c => c is >= 0 and < PriceCalculator.Scale)
                && s.Counters.Values.All(c => c is >= 0 and < 4) && s.Anchors.Values.All(Amount)
                && s.Orders.Values.All(Request) && s.Shelf.Count <= 4
                && s.Shelf.Select(l => l.Slot).Distinct().Count() == s.Shelf.Count
                && s.Shelf.All(l => l.Slot is >= 1000 and <= 1003 && l.Stock > 0 && l.Bytes.Length is > 0 and <= 65536
                    && !string.IsNullOrWhiteSpace(l.Code) && !string.IsNullOrWhiteSpace(l.Family)
                    && Amount(l.ExcludedUnits) && l.ExcludedUnits <= l.Stock * l.Units + 1e-7
                    && Amount(l.Expires) && l.Units is > 0 and <= 1e6 && l.Anchor is > 0 and <= 2e6)
                && (s.Cash == null || s.Cash.Balance >= 0 && Amount(s.Cash.LastDay) && s.Cash.Fraction is >= 0 and < 1
                    && s.Cash.Reserved is >= 0 and <= 2.15e15 && s.Cash.Issued >= 0 && s.Cash.BaseCapital is > 0 and <= 100000)
                && (s.Prosperity == null || s.Prosperity.Rules.Valid && Amount(s.Prosperity.CycleStart ?? 0)
                    && s.Prosperity.Points is >= 0 and <= 1000 && Amount(s.Prosperity.Threshold)
                    && s.Prosperity.NetVolume.Values.All(double.IsFinite))
                && s.Families.All(p => p.Key.Length > 0 && Amount(p.Value.Target) && Amount(p.Value.Rate)
                    && double.IsFinite(p.Value.Deviation) && Amount(p.Value.Spent) && Amount(p.Value.DeadlineRate)
                    && Amount(p.Value.Reference) && Amount(p.Value.Pending) && Amount(p.Value.Outstanding)));
        }
        Require(sales.LocalUnits.Keys.All(id => id > 0));
        foreach (var list in sales.LocalUnits.Values.SelectMany(m => m.Values).Concat(sales.GlobalGev.Values))
            Require(list.All(e => Amount(e.TotalDays) && e.Units >= 0 && Amount(e.Gev))
                && list.Sum(e => (long)e.Units) <= int.MaxValue && Amount(list.Sum(e => e.Gev)));
        Require(visits.Value<int>("SchemaVersion") == 2);
        var players = visits["Players"]!.ToObject<Dictionary<string, Dictionary<long, KnownTraderRecord>>>()!;
        Require(players.Keys.All(k => !string.IsNullOrWhiteSpace(k)));
        foreach (var records in players.Values.Append(visits["Markets"]!.ToObject<Dictionary<long, KnownTraderRecord>>()!))
            foreach (var (id, record) in records)
                Require(id > 0 && (record.EntityId == id || record.EntityId == 0) && Amount(record.LastSeenTotalDays)
                    && record.TraderMoney >= 0 && Amount(record.NextRefreshTotalDays)
                    && (record.ExactPosition == null || record.ExactPosition is { Length: 3 } && record.ExactPosition.All(double.IsFinite))
                    && record.SellingOffers.Count <= 256 && record.WantedItems.Count <= 256
                    && record.SellingOffers.All(o => o.Stock >= 0 && o.StackSize >= 0 && Amount(o.RawUnitPrice)));
    }

    private static void Migrate(WorldSaturationSnapshot snapshot, SaturationCapSnapshot sales, double day,
        ComerciantesConfig cfg, Func<string, LegacyProduct> resolve, Dictionary<long, LegacyMarket> legacy)
    {
        Dictionary<string, List<SaturationCapSale>> Regroup(Dictionary<string, List<SaturationCapSale>> entries) =>
            entries.GroupBy(e => resolve(e.Key).Family).ToDictionary(g => g.Key, g => g.SelectMany(e => e.Value)
                .Where(s => day - s.TotalDays <= cfg.SaturationCapWindowDays).ToList());
        foreach (long id in snapshot.Traders.Keys.Union(sales.LocalUnits.Keys).ToArray())
        {
            if (!snapshot.Traders.TryGetValue(id, out var state))
                snapshot.Traders[id] = state = new();
            var old = legacy.GetValueOrDefault(id) ?? new();
            Require(double.IsFinite(old.LastUpdatedTotalDays) && old.LastUpdatedTotalDays >= 0
                && old.VolumesByGroup.Values.All(v => double.IsFinite(v) && v >= 0));
            state.MarketDay = Math.Max(day, old.LastUpdatedTotalDays);
            state.Prosperity = new();
            state.Prosperity.Advance(state.MarketDay, cfg);
            void Add(string key, double count)
            {
                if (count <= 0) return;
                var p = resolve(key);
                if (!state.Families.TryGetValue(p.Family, out var family))
                    state.Families[p.Family] = family = new(p.Target, p.Rate, p.Reference);
                double quantity = Math.Min(count * p.Units, Math.Max(0, 3 * p.Target * cfg.CapacityMultiplier - family.Deviation));
                family.Move(quantity, quantity * p.Reference, cfg.CapacityMultiplier,
                    cfg.SaturationCaps.GetValueOrDefault(p.Family)?.MaxDemandRecoveryDays ?? cfg.MaxDemandRecoveryDays);
            }
            foreach (var (key, gev) in old.VolumesByGroup)
            {
                var p = resolve(key);
                double left = gev - (state.MarketDay - old.LastUpdatedTotalDays) * cfg.SaturationRecoveryPerDay;
                Add(key, left / (p.Reference * p.Units));
            }
            if (sales.LocalUnits.TryGetValue(id, out var local))
            {
                foreach (var (key, entries) in local)
                    if (!old.VolumesByGroup.ContainsKey(key))
                        Add(key, entries.Where(e => day - e.TotalDays <= cfg.SaturationCapWindowDays).Sum(e => e.Units));
                sales.LocalUnits[id] = Regroup(local);
            }
        }
        sales.GlobalGev = Regroup(sales.GlobalGev);
        snapshot.GlobalVolumes = cfg.SaturationScope == SaturationScope.Global
            ? snapshot.GlobalVolumes.GroupBy(p => resolve(p.Key).Family).ToDictionary(g => g.Key, g => g.Sum(p => p.Value)) : [];
    }
}
