using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Vintagestory.API.MathTools;

namespace Comerciantes;

public sealed class KnownTraderRecord
{
    public long EntityId { get; set; }
    public string TraderName { get; set; } = string.Empty;
    public string Archetype { get; set; } = string.Empty;
    public BlockPos Position { get; set; } = new(0, 0, 0);
    public double[]? ExactPosition { get; set; }
    public double LastSeenTotalDays { get; set; }
    public double NextRefreshTotalDays { get; set; }
    public int TraderMoney { get; set; }
    public MarketProgress? Progress { get; set; }
    public double TraderRewardBonusPct { get; set; }
    public List<WantedItemEntry> WantedItems { get; set; } = [];
    public List<StockOfferEntry> SellingOffers { get; set; } = [];
}

/// <summary>
/// Persistencia en servidor de comerciantes descubiertos por jugador para el menu global.
/// </summary>
public sealed class KnownTradersRegistry
{
    private Dictionary<string, Dictionary<long, KnownTraderRecord>> _byPlayer = new();
    private readonly Dictionary<long, KnownTraderRecord> _markets = new();

    public string ExportStateJson() => JsonConvert.SerializeObject(new { SchemaVersion = 2, Players = _byPlayer, Markets = _markets });

    public void ImportStateJson(string? json)
    {
        _markets.Clear();
        _byPlayer = new();
        if (string.IsNullOrWhiteSpace(json)) return;

        try
        {
            var root = JObject.Parse(json);
            if (root["SchemaVersion"] == null)
            {
                // A legacy visit is evidence of discovery only. Reconcile with the entity before trading.
                _byPlayer = Sanitize(root.ToObject<Dictionary<string, Dictionary<long, KnownTraderRecord>>>());
                return;
            }
            if (root.Value<int>("SchemaVersion") != 2) return;
            _byPlayer = Sanitize(root["Players"]?.ToObject<Dictionary<string, Dictionary<long, KnownTraderRecord>>>());
            var markets = root["Markets"]?.ToObject<Dictionary<long, KnownTraderRecord>>();
            if (markets != null)
                foreach (var record in Sanitize(new() { ["shared"] = markets }).Values.SelectMany(m => m.Values))
                    _markets[record.EntityId] = record;
        }
        catch (Exception)
        {
            // Save data is external input: keep an empty directory instead of failing world load.
            _markets.Clear();
            _byPlayer = new();
        }
    }

    private static Dictionary<string, Dictionary<long, KnownTraderRecord>> Sanitize(
        Dictionary<string, Dictionary<long, KnownTraderRecord>>? source)
    {
        var result = new Dictionary<string, Dictionary<long, KnownTraderRecord>>();
        if (source == null) return result;

        foreach ((string playerUid, Dictionary<long, KnownTraderRecord>? records) in source)
        {
            if (string.IsNullOrWhiteSpace(playerUid) || records == null) continue;

            var cleanRecords = new Dictionary<long, KnownTraderRecord>();
            foreach ((long entityId, KnownTraderRecord record) in records)
            {
                if (record == null) continue;
                record.EntityId = entityId;

                record.TraderName ??= string.Empty;
                record.Archetype ??= string.Empty;
                record.Position ??= new BlockPos(0);
                record.WantedItems = (record.WantedItems ?? [])
                    .Where(item => item != null)
                    .Take(256)
                    .ToList();
                record.SellingOffers = (record.SellingOffers ?? [])
                    .Where(offer => offer != null)
                    .Take(256)
                    .ToList();

                foreach (WantedItemEntry item in record.WantedItems)
                {
                    item.ItemCode ??= string.Empty;
                    item.DisplayName ??= string.Empty;
                    item.StackBytes = LimitStackBytes(item.StackBytes);
                }

                foreach (StockOfferEntry offer in record.SellingOffers)
                {
                    offer.ItemCode ??= string.Empty;
                    offer.DisplayName ??= string.Empty;
                    offer.StackSize = Math.Max(0, offer.StackSize);
                    offer.Stock = Math.Max(0, offer.Stock);
                    offer.PriceGears = Math.Max(0, offer.PriceGears);
                    offer.RawUnitPrice = NormalizeFinite(offer.RawUnitPrice);
                    if (offer.RawUnitPrice < 0) offer.RawUnitPrice = 0;
                    offer.StackBytes = LimitStackBytes(offer.StackBytes);
                }

                record.TraderMoney = Math.Max(0, record.TraderMoney);
                record.LastSeenTotalDays = NormalizeDays(record.LastSeenTotalDays);
                record.NextRefreshTotalDays = NormalizeDays(record.NextRefreshTotalDays);
                record.TraderRewardBonusPct = NormalizeFinite(record.TraderRewardBonusPct);

                cleanRecords[entityId] = record;
            }

            if (cleanRecords.Count > 0)
            {
                result[playerUid] = cleanRecords;
            }
        }

        return result;
    }

    private static double NormalizeDays(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;

    private static double NormalizeFinite(double value) =>
        double.IsNaN(value) || double.IsInfinity(value) ? 0.0 : value;

    private static byte[]? LimitStackBytes(byte[]? bytes) =>
        bytes == null || bytes.Length <= 65_536 ? bytes : null;

    public void RecordVisit(string playerUid, KnownTraderRecord snapshot)
    {
        if (!_byPlayer.TryGetValue(playerUid, out Dictionary<long, KnownTraderRecord>? map))
        {
            map = new Dictionary<long, KnownTraderRecord>();
            _byPlayer[playerUid] = map;
        }
        IndexMarket(snapshot);
        map[snapshot.EntityId] = JObject.FromObject(snapshot).ToObject<KnownTraderRecord>()!;
    }

    public void Retire(long id) => _markets.Remove(id);
    public bool HasMarket(long id) => _markets.ContainsKey(id);

    public void RefreshMarket(KnownTraderRecord record) => IndexMarket(record);

    private void IndexMarket(KnownTraderRecord snapshot)
    {
        foreach (var offer in snapshot.SellingOffers.Where(o => o.SellingSlotIndex < 1000))
            offer.Stock = ReconcileStock(snapshot.EntityId, snapshot.LastSeenTotalDays,
                offer.SellingSlotIndex, offer.ItemCode, offer.StackSize, offer.Stock);
        _markets[snapshot.EntityId] = snapshot;
    }

    public KnownTraderRecord? MarketFor(string uid, long id) =>
        GetKnownTrader(uid, id) == null ? null : _markets.GetValueOrDefault(id);

    public int ReconcileStock(long id, double day, int slot, string code, int size, int physical)
    {
        if (!_markets.TryGetValue(id, out var market) || day >= market.NextRefreshTotalDays) return physical;
        var offer = market.SellingOffers.FirstOrDefault(o =>
            o.SellingSlotIndex == slot && o.ItemCode == code && o.StackSize == size);
        return offer == null ? physical : Math.Min(physical, offer.Stock);
    }

    public IReadOnlyCollection<KnownTraderRecord> GetKnownTraders(string playerUid)
    {
        if (_byPlayer.TryGetValue(playerUid, out Dictionary<long, KnownTraderRecord>? map))
        {
            return map.Values;
        }
        return Array.Empty<KnownTraderRecord>();
    }

    public KnownTraderRecord? GetKnownTrader(string playerUid, long entityId)
    {
        if (_byPlayer.TryGetValue(playerUid, out Dictionary<long, KnownTraderRecord>? map)
            && map.TryGetValue(entityId, out KnownTraderRecord? record))
        {
            return record;
        }
        return null;
    }

    public static bool HasUpdatedList(double lastSeenTotalDays, double nextRefreshTotalDays, double currentTotalDays, bool isLiveSyncMode)
    {
        if (isLiveSyncMode) return false;
        return nextRefreshTotalDays < lastSeenTotalDays
            || (nextRefreshTotalDays - currentTotalDays) <= 0.05;
    }

    public static List<KnownTraderDto> FilterAndSortByLastVisited(IEnumerable<KnownTraderDto> traders, string? archetypeFilter)
    {
        IEnumerable<KnownTraderDto> query = traders;
        if (!string.IsNullOrWhiteSpace(archetypeFilter))
        {
            query = query.Where(t => string.Equals(t.Archetype, archetypeFilter, StringComparison.OrdinalIgnoreCase));
        }

        return query
            .OrderByDescending(t => t.LastSeenTotalDays)
            .ThenBy(t => t.TraderName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
