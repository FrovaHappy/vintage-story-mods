using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Comerciantes;

public sealed class MarketSession(WorldSaturationRegistry world, ItemValuationRegistry values,
    TraderAffinityMatrix affinities, SaturationGroupRegistry groups, SaturationCapRegistry caps,
    SaturationCapLedger ledger, ComerciantesConfig cfg, string uid, BlockPos pos, string season,
    TraderStateSyncPacket packet)
{
    private sealed record Product(MarketItem Item, FamilyReserve Reserve, ItemStack Stack, double Weight,
        string CreditKey, MarketRequest? Order, MarketRequest? Region, bool Display, Appraisal Appraisal);

    private readonly Dictionary<int, (StockOfferEntry Entry, Product Product)> _offers = [];
    private readonly Dictionary<int, Product> _sales = [];
    private readonly Dictionary<(string Code, string? Material), double> _retail = [];
    private readonly List<(WantedItemEntry Entry, Product Product)> _wanted = [];
    private readonly HashSet<string> _requested = [];
    private MarketPlan? _plan;
    private long Id => packet.EntityId;
    private TraderSaturationState State => world.Market(Id);
    private double Day => State.MarketDay;
    private TraderProsperity Progress => State.Prosperity!;
    private double Capacity => cfg.CapacityMultiplier * Progress.CapacityMultiplier;

    private Product Describe(ItemStack stack, double freshness, bool retail, bool display, double anchor = 0)
    {
        string code = stack.Collectible.Code.ToString();
        var appraisal = values.Resolve(code, ItemValuationRegistry.Material(stack));
        var definition = appraisal.Definition;
        string category = definition?.Category ?? TraderAffinityMatrix.ClassifyItemCategory(stack.Collectible);
        var policy = world.Catalog.Resolve(affinities, packet.Archetype, category);
        string family = groups.Resolve(code);
        // Automatic categories share demand, but an arrow cannot set the price of a pickaxe.
        string priceKey = family != code ? family : definition?.PreviousGroup ?? definition?.EconomicGroup
            ?? code + (ItemValuationRegistry.Material(stack) is { } metal ? "@" + metal : "");
        if (family == code) family = definition?.PreviousGroup ?? definition?.EconomicGroup ?? category;
        double value = appraisal.Value;
        if (retail && appraisal.Source == "unknown") value = anchor * .5;
        double units = definition?.EquivalentUnits ?? 1;
        var reserve = State.Families.GetValueOrDefault(family)
            ?? new FamilyReserve(definition?.DemandCapacity ?? policy.Target,
                definition?.DailyConsumption ?? policy.Rate, value / units);
        double condition = freshness * values.GetConditionMultiplier(stack, cfg);
        var single = stack.Clone();
        single.StackSize = 1;
        byte[] bytes = single.ToBytes();
        if (bytes.Length > 65536) condition = 0;
        string identity = code + "|" + Convert.ToBase64String(bytes);
        string key = $"{uid.Length}:{uid}:{(retail ? 'b' : 's')}:{identity}";
        var limits = caps.Resolve(code, cfg);
        var shared = caps.Resolve(family, cfg);
        double pressure = cfg.SaturationScope == SaturationScope.Global
            ? world.EvaluateMultiplier(world.GlobalVolume(Day, family, cfg), cfg)
            : world.Region(Id, pos, Day, family, cfg);
        bool generous = cfg.EconomyMode is EconomyMode.Normal or EconomyMode.Easy or EconomyMode.VeryEasy
            && world.Catalog.Traders.ContainsKey(packet.Archetype);
        double budget = generous ? Math.Max(policy.Budget, .9 * State.Capital) : policy.Budget;
        var view = new MarketView(reserve.Target * Capacity, reserve.Deviation, budget * Capacity,
            pressure, world.Catalog.Season(category, season, cfg.SeasonStrength), reserve.Spent,
            world.LowestAnchor(Id, priceKey, Day, cfg));
        var terms = cfg.Requests;
        var order = !retail && cfg.EnableOrders && _requested.Contains(code)
            ? world.Request(Id, family, Day, packet.NextRefreshTotalDays, view.Target * terms.OrderTargetShare,
                Math.Max(1, view.Budget * terms.OrderBudgetShare), false, terms.OrderDays,
                fullFamily: (generous || family == "luxuries_relics") && terms.OrderTargetShare == .5 && terms.OrderBudgetShare == .5) : null;
        var region = retail ? null : world.RegionalRequest(Id, category, cfg);
        if (region?.Active != true) region = null;
        if (order?.Active != true || order.Expires <= Day) order = null;
        double bonus = 1 + (order == null ? 0 : cfg.DailyDemandMinPct / 100)
            + (region == null ? 0 : cfg.DailyDemandMaxPct / 100);
        var item = new MarketItem(identity, family, value, units, condition,
            order == null ? policy.Affinity : Math.Max(1, policy.Affinity), view,
            State.Credits.GetValueOrDefault(key),
            shared.HasExplicitUnits ? shared.MaxUnits : limits.MaxUnits,
            shared.HasExplicitVolumeCap ? shared.MaxVolumeGev : limits.MaxVolumeGev,
            ledger.GetUnits(Id, family, Day, cfg.SaturationCapWindowDays),
            ledger.GetGev(family, Day, cfg.SaturationCapWindowDays), Math.Clamp(bonus, .1, 1.6),
            order?.Units ?? double.PositiveInfinity, order?.Funds ?? double.PositiveInfinity,
            region != null, region?.Units ?? 0, region?.Funds ?? 0, priceKey);
        return new(item, reserve, stack.Clone(), TradeProduct.CargoWeight(category) * units, key, order, region,
            display && policy.Affinity > 0, appraisal);
    }

    public void Want(WantedItemEntry entry, ItemStack stack, double freshness)
    {
        _requested.Add(entry.ItemCode);
        _wanted.Add((entry, Describe(stack, freshness, false, false)));
    }

    public void Sell(int index, ItemStack stack, double freshness, bool display) =>
        _sales[index] = Describe(stack, freshness, false, display);

    public void Offer(StockOfferEntry entry, ItemStack stack, double freshness)
    {
        var product = Describe(stack, freshness, true, false, entry.RawUnitPrice);
        if (entry.SellingSlotIndex >= 1000 && !State.Shelf.Any(l =>
            l.Slot == entry.SellingSlotIndex && l.Code == stack.Collectible.Code.ToString() &&
            l.Family == product.Item.Family && l.Units == product.Item.Units && l.Stock == entry.Stock &&
            l.Expires > Day && product.Appraisal.Value > 0)) return;
        _offers[entry.SellingSlotIndex] = (entry, product);
        if (entry.SellingSlotIndex < 1000 && entry.RawUnitPrice is > 0 and <= 1e6 && product.Item.Valid)
        {
            var key = (stack.Collectible.Code.ToString(), ItemValuationRegistry.Material(stack));
            _retail[key] = Math.Min(entry.RawUnitPrice, _retail.GetValueOrDefault(key, double.PositiveInfinity));
        }
    }

    private Product WithRetailReference(Product product)
    {
        if (product.Appraisal.Source is "admin" or "integration" or "excluded") return product;
        var key = (product.Stack.Collectible.Code.ToString(), ItemValuationRegistry.Material(product.Stack));
        if (!_retail.TryGetValue(key, out double price)) return product;
        return product with
        {
            Item = product.Item with { Value = price / 2 },
            Appraisal = new(price / 2, "list", product.Appraisal.Definition, key.Item1)
        };
    }

    public TradeProduct Line(int slot, bool retail, int size, int stock, int price, int credit, int? total = null)
    {
        var p = retail ? _offers[slot].Product : _sales[slot];
        return new(slot, p.Stack.Collectible.Code.ToString(), Convert.ToBase64String(p.Stack.ToBytes()),
            size, 1, stock, price, p.Weight, total, credit, Progress.Level, Progress.Closes,
            retail ? 0 : _plan!.Sales.Single(s => s.Index == slot).Spent, p.Item.Condition, p.Item.Request,
            p.Item.View.Season, retail ? _offers[slot].Entry.RawUnitPrice : 0, p.Order?.Expires ?? 0,
            p.Region?.Expires ?? 0, retail ? _offers[slot].Entry.Expires : 0);
    }

    public TraderStateSyncPacket Quote(IReadOnlyList<BuyCartLine> cart)
    {
        if (_retail.Count > 0)
            foreach (int index in _sales.Keys) _sales[index] = WithRetailReference(_sales[index]);
        var packs = TradeCartPlanner.Build(cart.Select(l => new TradeCartRequestLine(l.SellingSlotIndex, l.PackCount)).ToArray(),
            _offers.ToDictionary(o => o.Key, o => new TradeCartOffer(o.Key, o.Value.Entry.Stock, 1)));
        var offers = _offers.Select(o => new MarketOffer(o.Key, o.Value.Product.Item, o.Value.Entry.StackSize,
            packs.Lines.FirstOrDefault(l => l.SellingSlotIndex == o.Key).PackCount, o.Value.Entry.RawUnitPrice)).ToArray();
        long held = TraderCash.Remaining(State.Cash?.Reserved ?? 0, 0);
        _plan = PriceCalculator.Plan(_sales.Select(s => new MarketSlot(s.Key, s.Value.Item, s.Value.Stack.StackSize))
            .ToArray(), offers, packet.TraderMoney, cfg, held);
        packet.SellingOffers.Clear();
        packet.SellSlotQuotes.Clear();
        packet.WantedItems.Clear();
        foreach (var purchase in _plan.Purchases)
        {
            var entry = _offers[purchase.Index].Entry;
            entry.PriceGears = purchase.PackPrice;
            entry.Total = purchase.Total;
            entry.Credit = purchase.Credit;
            packet.SellingOffers.Add(entry);
        }
        foreach (var (entry, wanted) in _wanted)
        {
            var p = WithRetailReference(wanted);
            var result = PriceCalculator.Plan([new(0, p.Item, 1_000_000)], offers, packet.TraderMoney, cfg, held).Sales.Single();
            entry.MinLotSize = result.Minimum;
            entry.LotGearPayout = result.Quantity == 0 ? 0 : result.LotPayout;
            entry.SaturationPct = 100 * (1 - Need(p.Item));
            entry.DeltaPct = Trend(p.Item);
            entry.Remaining = p.Order?.Units ?? 0;
            entry.Until = p.Order?.Expires ?? 0;
            packet.WantedItems.Add(entry);
        }
        foreach (var sale in _plan.Sales.OrderBy(s => s.Index))
        {
            var p = _sales[sale.Index];
            var item = p.Item;
            double daily = p.Reserve.Daily(Capacity, cfg);
            double next = sale.Quantity > 0 ? 0 : -1;
            if (sale.Quantity == 0 && item.Valid && item.Affinity > 0 && State.Cash is { } cash)
            {
                int target = cash.Target(Progress, cfg);
                int count = _sales.Values.Where(s => s.Item.Identity == item.Identity).Sum(s => s.Stack.StackSize);
                next = Availability.Estimate(item, count, offers, cash.Balance + cash.Fraction, target,
                    target * cfg.RecoveryMultiplier / Progress.Rules.CycleDays, daily, cfg,
                    Math.Min(p.Order?.Expires ?? double.PositiveInfinity, p.Region?.Expires ?? double.PositiveInfinity) - Day,
                    ledger.Project(Id, item.Family, Day, cfg.SaturationCapWindowDays), p.Reserve.Reference, cash.Reserved);
            }
            packet.SellSlotQuotes.Add(new()
            {
                SellSlotIndex = sale.Index, ItemCode = p.Stack.Collectible.Code.ToString(), DisplayName = p.Stack.GetName(),
                QuantityInSlot = p.Stack.StackSize, MinLotSize = sale.Minimum, CurrentLotSize = sale.Minimum,
                GroupQuantity = _sales.Values.Where(s => s.Item.Identity == item.Identity).Sum(s => s.Stack.StackSize),
                LotGearPayout = sale.LotPayout, TotalPayoutGears = sale.Payout, ConsumedUnits = sale.Quantity,
                ConsumedLots = sale.Minimum > 0 ? sale.Quantity / sale.Minimum : 0,
                BaseValue = item.Value, AffinityMod = item.Affinity, DemandMod = item.Request,
                SaturationMod = Need(item), DeltaPct = Trend(item), Credit = sale.Credit, Reason = sale.Reason,
                IsTradeable = sale.Quantity > 0 || sale.Reason == "lot", SaturationKey = item.Family,
                VolumeCapGev = item.MaxGev, MaxUnits = item.MaxUnits, CapWindowDays = cfg.SaturationCapWindowDays,
                SaturationUnits = item.Sold, SaturationVolumeGev = item.Volume,
                IsUnitCapped = sale.Reason == "units", IsVolumeCapped = sale.Reason == "volume",
                IsOverstocked = sale.Reason == "capacity", EventDays = p.Region == null ? 0 : p.Region.Expires - Day,
                EquilibriumDays = Math.Abs(p.Reserve.Deviation) / Math.Max(1e-9, daily),
                NextSaleDays = next, Source = p.Appraisal.Source, Confidence = p.Appraisal.Confidence, Rule = p.Appraisal.Rule
            });
        }
        packet.TraderRewardBonusPct = _wanted.Any(w => w.Product.Order != null) ? Math.Min(60, cfg.DailyDemandMinPct) : 0;
        if (Progress.Enabled) packet.Progress = new()
        {
            Points = Progress.Points, Qualified = Progress.Qualified, Required = Progress.Rules.RequiredFamilies,
            Level = Progress.Level, Closes = Progress.Closes, Capacity = Progress.CapacityMultiplier,
            Capital = Progress.CapitalMultiplier, Pending = State.Families.Values.Sum(f => f.Pending * f.Reference)
        };
        return packet;
    }

    private static double Need(MarketItem item) => item.View.Target > 0 ? MarketCurve.Need(item.View.Reserve / item.View.Target) : 0;
    private static double Trend(MarketItem item) =>
        100 * (Need(item) * item.View.Region * Math.Min(1.6, item.View.Season * item.Request) - 1);

    public bool Fits(TradeReview reviewed)
    {
        if (reviewed.Sales.Length > 0 && reviewed.Sales.Sum(s => s.Spent) * PriceCalculator.Scale +
                TraderCash.Remaining(State.Cash?.Reserved ?? 0, 0) >=
                ((long)packet.TraderMoney + _plan!.Cost + 1) * PriceCalculator.Scale) return false;
        foreach (var group in reviewed.Sales.GroupBy(s => _sales[s.Slot].Item.Family))
        {
            var product = _sales[group.First().Slot];
            var view = product.Item.View;
            if (group.Sum(s => s.Spent) + view.Spent > view.Budget + 1e-7) return false;
        }
        return reviewed.Sales.GroupBy(s => _sales[s.Slot].Order)
                .All(g => g.Key == null || g.Sum(s => s.Spent) <= g.Key.Funds + 1e-7)
            && reviewed.Sales.GroupBy(s => _sales[s.Slot].Region)
                .All(g => g.Key == null || g.Sum(s => s.Spent) <= g.Key.Funds + 1e-7);
    }

    public void Commit(TradeReview? reviewed = null)
    {
        var plan = _plan ?? throw new InvalidOperationException("Missing market plan");
        _plan = null;
        double accrued = 0;
        foreach (var sale in plan.Sales.Where(s => s.Quantity > 0))
        {
            var p = _sales[sale.Index];
            var item = p.Item;
            double units = sale.Quantity * item.Units;
            var locked = reviewed?.Sales.Single(line => line.Slot == sale.Index);
            double spent = locked?.Spent ?? sale.Spent;
            accrued += spent;
            p.Order?.Fill(units, spent);
            p.Region?.Fill(units, spent);
            double held = 0;
            if (p.Display)
            {
                var single = p.Stack.Clone();
                single.StackSize = 1;
                held = State.Display(new(0, single.Collectible.Code.ToString(), item.Family, single.ToBytes(),
                    item.Units, item.Value * 2, Day + Progress.Rules.CycleDays, 0),
                    sale.Quantity, single.Collectible.MaxStackSize) * item.Units;
            }
            world.Move(Id, pos, Day, packet.Archetype, item.Family, p.Reserve, units, spent, held, false, cfg,
                p.Order != null, caps.Resolve(item.Family, cfg).RecoveryDays);
            double gev = item.Value * sale.Quantity;
            if (cfg.SaturationScope == SaturationScope.Global) world.RecordGlobal(Day, item.Family, gev, cfg);
            ledger.Record(Id, item.Family, Day, sale.Quantity, gev, cfg.SaturationCapWindowDays);
            Store(p, locked?.Credit ?? sale.Credit);
        }
        if (State.Cash is { } cash)
            cash.Reserved = Math.Max(0, cash.Reserved + Math.Round((accrued - plan.Payout) * PriceCalculator.Scale));
        foreach (var purchase in plan.Purchases.Where(b => b.Total > 0))
        {
            var (entry, p) = _offers[purchase.Index];
            int count = purchase.Packs * entry.StackSize;
            // A discarded cart must never lower the buyback price of a neighboring market.
            if (State.AnchorsUntil <= Day)
            {
                State.Anchors.Clear();
                State.AnchorsUntil = packet.NextRefreshTotalDays;
            }
            var family = p.Item.PriceKey;
            double cheapest = Math.Min(purchase.PackPrice / (entry.StackSize * p.Item.Units),
                purchase.Total / (count * p.Item.Units));
            State.Anchors[family] = Math.Min(cheapest, State.Anchors.GetValueOrDefault(family, double.PositiveInfinity));
            if (purchase.Index >= 1000)
            {
                int index = State.Shelf.FindIndex(l => l.Slot == purchase.Index);
                var lot = State.Shelf[index];
                if (lot.Stock < count) throw new InvalidOperationException("Missing resale stock");
                if (lot.Stock == count) State.Shelf.RemoveAt(index);
                else State.Shelf[index] = lot with { Stock = lot.Stock - count,
                    ExcludedUnits = Math.Min(lot.ExcludedUnits, (lot.Stock - count) * lot.Units) };
            }
            world.Move(Id, pos, Day, packet.Archetype, p.Item.Family, p.Reserve, -count * p.Item.Units,
                0, 0, purchase.Index >= 1000, cfg, recoveryDays: caps.Resolve(p.Item.Family, cfg).RecoveryDays);
            Store(p, reviewed?.Purchases.Single(line => line.Slot == purchase.Index).Credit ?? purchase.Credit);
        }
        void Store(Product p, int credit)
        {
            if (credit == 0) State.Credits.Remove(p.CreditKey);
            else State.Credits[p.CreditKey] = credit;
        }
    }
}
