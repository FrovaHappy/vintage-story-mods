using System.Diagnostics;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Xunit;
using Xunit.Abstractions;

namespace Comerciantes.Tests;

public class EconomySimulation(ITestOutputHelper output)
{
    private readonly MarketCatalog _catalog = JsonConvert.DeserializeObject<MarketCatalog>(
        File.ReadAllText(Path.Combine(TestRepoPaths.ComerciantesAssetsDir, "config", "markets.json")))!;
    private static readonly EconomyMode[] Modes =
        [EconomyMode.VeryEasy, EconomyMode.Easy, EconomyMode.Normal, EconomyMode.Hard, EconomyMode.Extreme];
    private readonly TraderAffinityMatrix _matrix = new();
    private readonly ItemValuationRegistry _values = new();
    private readonly SaturationCapRegistry _caps = new();
    private readonly SaturationGroupRegistry _groups = new();

    [Fact]
    public void NormalRotationLeavesRoomAcrossEveryProfessionAndCategory()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        var cfg = new ComerciantesConfig();
        var pos = new BlockPos(0);
        int cases = 0;
        foreach (var (job, policy) in _catalog.Traders)
        foreach (var category in _catalog.Categories.Keys)
        {
            var world = new WorldSaturationRegistry { Catalog = _catalog };
            var rule = _catalog.Resolve(_matrix, job, category);
            world.Cash(1, pos, 1, job, policy.Capital, cfg);
            world.ScheduleRotation(1, 7);
            world.Move(1, pos, 6.99, job, category, new(rule.Target, rule.Rate, 1),
                3 * rule.Target, policy.Capital, 0, false, cfg);
            world.ImportStateJson(world.ExportStateJson());
            var cash = world.Cash(1, pos, 7, job, policy.Capital, cfg);
            var family = world.Market(1).Families[category];
            Assert.InRange(family.Deviation, 0, .1 * rule.Target);
            Assert.InRange(family.Spent, 0, policy.Capital * .1);
            Assert.Equal(0, cash.Issued);
            var values = new ItemValuationRegistry();
            values.Index([KeyValuePair.Create("sample", new EconomyPack { Products =
                [new ProductDefinition { Pattern = "sample:item", Category = category, BaseValue = 2 }] })], Assert.Fail);
            var session = new MarketSession(world, values, _matrix, _groups, _caps, new(), cfg, "p", pos, "",
                new() { EntityId = 1, CurrentTotalDays = 7, TraderMoney = policy.Capital, Archetype = job, NextRefreshTotalDays = 14 });
            var stack = new ItemStack(new TestItem("sample:item", 128), 4);
            session.Want(new() { ItemCode = "sample:item" }, stack, 1);
            session.Sell(0, stack, 1, true);
            Assert.Equal(4, session.Quote([]).SellSlotQuotes.Single().ConsumedUnits);
            Assert.True(world.Market(1).Orders[category].Funds >= .9 * policy.Capital);
            session.Commit();
            double spent = family.Spent;
            world.ScheduleRotation(1, 14);
            world.Cash(1, pos, 7, job, policy.Capital, cfg);
            Assert.Equal(spent, family.Spent);
            cases++;
        }
        Assert.Equal(144, cases);
    }

    [Fact]
    public void NormalArtisanBuysFourRequestedGemsWithoutRefillingSavedOrder()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        foreach (var (diamonds, emeralds) in new[] { (2, 1), (2, 2), (4, 0), (0, 4) })
        foreach (bool reverse in new[] { true, false })
        foreach (bool legacy in new[] { true, false })
        {
            var world = new WorldSaturationRegistry { Catalog = _catalog };
            var cfg = new ComerciantesConfig();
            var pos = new BlockPos(0);
            world.Cash(1, pos, 1, "artisan", 40, cfg);
            const string family = "luxuries_relics";
            if (legacy) world.Market(1).Orders[family] = new() { Category = family, Units = 2.5, Funds = 13.8, Expires = 6, Resets = 6 };
            var lines = new[] { ("diamond", diamonds), ("emerald", emeralds) };
            if (reverse) Array.Reverse(lines);
            for (int pass = 0; pass < 2; pass++)
            {
                var session = new MarketSession(world, _values, _matrix, _groups, _caps, new(), cfg, "p", pos, "",
                    new() { EntityId = 1, CurrentTotalDays = 1, TraderMoney = 40, Archetype = "artisan", NextRefreshTotalDays = 6 });
                int i = 0;
                foreach (var (gem, count) in lines)
                {
                    string code = $"game:gem-{gem}-rough";
                    var stack = new ItemStack(new TestItem(code, 128), Math.Max(1, count));
                    session.Want(new() { ItemCode = code }, stack, 1);
                    if (count > 0) session.Sell(i++, stack, 1, true);
                }
                var quote = session.Quote([]);
                if (pass == 0)
                {
                    Assert.Equal(diamonds + emeralds, quote.SellSlotQuotes.Sum(q => q.ConsumedUnits));
                    session.Commit();
                    world.ImportStateJson(world.ExportStateJson());
                }
                Assert.Equal((legacy ? 5 : 6.9) - diamonds - emeralds, world.Market(1).Orders[family].Units, 6);
            }
        }
    }

    [Fact]
    public void NormalArtisanRestoresLegacyBudgetWithWorldDeadlineBeforeQuotingMixedCart()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        var cfg = new ComerciantesConfig { MaxDemandRecoveryDays = 1 };
        var world = new WorldSaturationRegistry { Catalog = _catalog };
        var pos = new BlockPos(0);
        world.Cash(1, pos, 212, "artisan", 40, cfg);
        world.Market(1).Families["luxuries_relics"] = new(5, .01, 4.5)
            { Deviation = 11.341986757896915, Spent = 53.50956896484371 };
        world.ImportStateJson(world.ExportStateJson());
        foreach (double day in new[] { 212.5, 213, 230 })
        {
            world.Cash(1, pos, day, "artisan", 40, cfg);
            var reserve = world.Market(1).Families["luxuries_relics"];
            Assert.Equal(day < 213 ? 26.754784482421855 : 0, reserve.Spent, 6);
            if (day < 213) continue;
            var session = new MarketSession(world, _values, _matrix, _groups, _caps, new(), cfg, "p", pos, "Fall",
                new() { EntityId = 1, CurrentTotalDays = day, TraderMoney = 40, Archetype = "artisan", NextRefreshTotalDays = day + 1 });
            int index = 0;
            foreach (string code in new[] { "gem-emerald-rough", "gem-diamond-rough", "ore-lapislazuli", "rosequartz" })
            {
                var stack = new ItemStack(new TestItem("game:" + code, 128), index == 3 ? 11 : 128);
                if (index < 3) session.Want(new() { ItemCode = "game:" + code }, stack, 1);
                session.Sell(index++, stack, 1, true);
            }
            var quotes = session.Quote([]).SellSlotQuotes;
            Assert.True(quotes.Take(2).Sum(q => q.TotalPayoutGears) > 0);
            Assert.DoesNotContain(quotes.Take(2), q => q.Reason == "budget" && q.ConsumedUnits == 0);
        }
    }

    [Fact]
    public void HardArtisanAcceptsGemsAgainAfterTwoNineDayMonths()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        var cfg = new ComerciantesConfig { EconomyMode = EconomyMode.Hard };
        var world = new WorldSaturationRegistry { Catalog = _catalog };
        var pos = new BlockPos(0);
        var policy = _catalog.Resolve(_matrix, "artisan", "luxuries_relics");
        world.Move(1, pos, 1, "artisan", "luxuries_relics", new(policy.Target, policy.Rate, 5),
            3 * policy.Target * cfg.CapacityMultiplier, 10, 0, false, cfg);
        world.ImportStateJson(world.ExportStateJson());
        foreach (int day in new[] { 1, 19 })
        {
            world.Cash(1, pos, day, "artisan", 37, cfg);
            var session = new MarketSession(world, _values, _matrix, _groups, _caps, new(), cfg, "p", pos, "",
                new() { EntityId = 1, CurrentTotalDays = day, TraderMoney = 37, Archetype = "artisan", NextRefreshTotalDays = day + 5 });
            int i = 0;
            foreach (string gem in new[] { "diamond", "emerald" })
            {
                var stack = new ItemStack(new TestItem($"game:gem-{gem}-rough", 128), 128);
                session.Want(new() { ItemCode = stack.Collectible.Code.ToString() }, stack, 1);
                session.Sell(i++, stack, 1, true);
            }
            var sale = session.Quote([]).SellSlotQuotes;
            if (day == 1) Assert.All(sale, q => Assert.True(q.IsOverstocked));
            else
            {
                Assert.Equal(0, sale[0].EquilibriumDays);
                Assert.True(sale.Sum(q => q.TotalPayoutGears) > 0);
            }
        }
    }

    [Fact]
    public void SurvivalTraderRecognizesMixedHardModeOreShipment()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        var cfg = new ComerciantesConfig { EconomyMode = EconomyMode.Hard };
        var world = new WorldSaturationRegistry { Catalog = _catalog };
        var pos = new BlockPos(0);
        world.Cash(1, pos, 2, "survivalgoods", 32, cfg);
        var session = new MarketSession(world, _values, _matrix, _groups, _caps, new(), cfg, "p", pos, "",
            new() { EntityId = 1, TraderMoney = 32, Archetype = "survivalgoods", NextRefreshTotalDays = 5 });
        string[] codes = ["nugget-malachite", "nugget-limonite", "nugget-cassiterite", "ingot-iron", "nugget-hematite"];
        for (int i = 0; i < codes.Length; i++)
            session.Sell(i, new ItemStack(new TestItem("game:" + codes[i], 256), i == 3 ? 1 : 256), 1, true);
        var quotes = session.Quote([]).SellSlotQuotes;
        Assert.Equal(5, quotes.Count);
        Assert.All(quotes, q => Assert.True(q.BaseValue > 0 && q.Reason != "unknown"));
        Assert.Equal(quotes[1].BaseValue, quotes[4].BaseValue);
        Assert.True(quotes[1].BaseValue > quotes[0].BaseValue);
        session.Commit();
        Assert.Equal(quotes.Sum(q => q.ConsumedUnits * (q.SellSlotIndex == 3 ? 1 : .05)),
            world.Market(1).Families["base_metals"].Deviation, 6);
    }

    [Fact]
    public void IsolatedRecovery()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        var jobs = _catalog.Traders.Keys.ToArray();
        Assert.Equal(9, jobs.Length);
        foreach (string job in jobs)
            Assert.True(_catalog.Categories.Keys.Count(f => _catalog.Resolve(_matrix, job, f).Affinity > 0) >= 2);
        foreach (var mode in Modes)
        {
            var cfg = new ComerciantesConfig { EconomyMode = mode };
            foreach (var (family, policy) in _catalog.Categories)
            {
                var target = policy.Target * cfg.CapacityMultiplier;
                double rate = new FamilyReserve(policy.Target, policy.Rate, 2).Daily(cfg.CapacityMultiplier, cfg);
                int capital = (int)Math.Ceiling(28 * cfg.CapitalMultiplier);
                double mint = capital * cfg.RecoveryMultiplier / 7;
                var item = new MarketItem(family, family, 2, 1, 1, 1, new(target, 0, 16, 1, 1, 0));
                var typical = PriceCalculator.Plan([new(0, item, 2)], [], capital, cfg).Sales.Single();
                Assert.True(typical.Payout > 0);
                foreach (bool full in new[] { false, true })
                {
                    var initial = item with
                    {
                        Credit = full ? 0 : typical.Credit,
                        View = item.View with { Deviation = full ? 3 * target : typical.Quantity, Spent = full ? 16 : typical.Spent }
                    };
                    int funds = full ? 0 : capital - typical.Payout;
                    var estimated = Availability.Estimate(initial, 2, [], funds, capital, mint, rate, cfg);
                    Assert.True(estimated >= 0, $"{family} {mode}");
                    bool Actual(double day)
                    {
                        var reserve = new FamilyReserve(policy.Target, policy.Rate, 2)
                            { Deviation = initial.View.Deviation, Spent = initial.View.Spent };
                        reserve.Recover(day, cfg.CapacityMultiplier, cfg);
                        var cash = new TraderCash { Balance = funds, BaseCapital = 28 };
                        cash.Recover(day, new(), cfg);
                        var p = initial with { View = item.View with { Deviation = reserve.Deviation, Spent = reserve.Spent } };
                        return PriceCalculator.Plan([new(0, p, 2)], [], cash.Balance, cfg).Payout >= 1;
                    }
                    Assert.True(Actual(estimated + 1e-6), $"{family} {mode} {estimated}");
                    if (estimated > 1e-6) Assert.False(Actual(estimated - 1e-6));
                    output.WriteLine(FormattableString.Invariant(
                        $"SP {mode} {family} {full} {estimated:F3} {initial.View.Deviation / rate:F3} {(capital - funds) / mint:F3}"));
                }
            }
        }
    }

    [Fact]
    public void FixedBasket()
    {
        double coal = TestRepoPaths.LoadItemValuesFile().Values["game:charcoal"];
        int previous = int.MaxValue;
        foreach (var mode in Modes)
        {
            var cfg = new ComerciantesConfig { EconomyMode = mode };
            var returns = new List<int>();
            foreach (var job in _catalog.Traders.Keys)
            {
                _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
                var policy = _catalog.Resolve(_matrix, job, "fuel");
                var fuel = new MarketItem("coal", "fuel", coal, 1, 1, policy.Affinity,
                    new(policy.Target * cfg.CapacityMultiplier, 0, policy.Budget * cfg.CapacityMultiplier, 1, 1, 0));
                var food = fuel with { Identity = "food", Family = "food", Value = 1 };
                var sale = PriceCalculator.Plan([new(0, fuel, 64)], [new(0, food, 2, 1, 2)], 28, cfg);
                returns.Add(sale.Payout - sale.Cost);
            }
            int median = returns.Order().ElementAt(4);
            Assert.True(previous >= median);
            previous = median;
            output.WriteLine($"BASKET {mode} {median}");
        }
    }

    [Fact]
    public void IndustrialLoads()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        foreach (var mode in Modes)
        foreach (bool tools in new[] { false, true })
        {
            var cfg = new ComerciantesConfig { EconomyMode = mode };
            int limit = tools ? 500 : 10000;
            var pos = new BlockPos(0);
            int Run(int players)
            {
                var world = new WorldSaturationRegistry { Catalog = _catalog };
                var ledger = new SaturationCapLedger();
                int moved = 0, earned = 0, batch = 0;
                var participants = new HashSet<string>();
                string code = tools ? "game:pickaxe-blackbronze" : "game:clay-blue";
                string job = tools ? "survivalgoods" : "artisan";
                var stack = new ItemStack(new TestItem(code, tools ? 1 : 64), tools ? 1 : 64);
                for (int sent = 0; sent < limit;)
                {
                    var cash = world.Cash(1, pos, 0, job, 40, cfg);
                    string uid = $"p{batch++ % players}";
                    participants.Add(uid);
                    var session = new MarketSession(world, _values, _matrix, _groups, _caps, ledger, cfg,
                        uid, pos, "", new() { EntityId = 1, Archetype = job, TraderMoney = cash.Balance });
                    for (int slot = 0; slot < 5 && sent < limit; slot++)
                    {
                        stack.StackSize = Math.Min(limit - sent, tools ? 1 : 64);
                        session.Sell(slot, stack, 1, true);
                        sent += stack.StackSize;
                    }
                    var result = session.Quote([]).SellSlotQuotes;
                    int payout = result.Sum(s => s.TotalPayoutGears);
                    if (payout == 0) continue;
                    cash.Transfer(-payout);
                    session.Commit();
                    earned += payout;
                    moved += result.Sum(s => s.ConsumedUnits);
                }
                Assert.Equal(players, participants.Count);
                Assert.InRange(moved, 1, limit - 1);
                var state = world.Market(1);
                var reserve = Assert.Single(state.Families).Value;
                Assert.Equal(moved, reserve.Deviation);
                Assert.InRange(Math.Abs(reserve.Spent - earned - state.Credits.Values.Sum(c => c / 1e6)), 0, 1e-7);
                Assert.InRange(state.Shelf.Count, 0, 4);
                Assert.Equal(40, state.Cash!.Balance + earned);
                output.WriteLine($"LOAD {mode} {players} {code} {moved}/{limit} {earned}");
                return moved;
            }
            int single = Run(1);
            Assert.Equal(single, Run(20));
        }
    }

    [Fact]
    public void AnnualMarkets()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        string[] products = ["fat", "ingot-copper", "pickaxe-blackbronze", "leather-normal-plain",
            "clay-blue", "gem-peridot-rough", "charcoal"];
        int[] quantities = [48, 8, 1, 12, 320, 1, 64];
        string[] jobs = _catalog.Traders.Keys.ToArray();
        foreach (var mode in Modes)
        foreach (int players in new[] { 1, 20 })
        {
            var world = new WorldSaturationRegistry { Catalog = _catalog };
            var cfg = new ComerciantesConfig { EconomyMode = mode, EnableInstantTrade = true };
            var random = new Random(24601);
            var ledger = new SaturationCapLedger();
            var book = new TradeReviewBook();
            var reasons = new Dictionary<string, int>();
            var profit = new double[7];
            var gross = new long[7];
            var delivered = new long[7];
            var wallets = new TraderCash[9];
            var positions = new BlockPos[9];
            int opening = 0, fees = 0, receipts = 0, confirmed = 0;
            double hours = 0, invested = 0;
            for (int i = 0; i < 9; i++)
            {
                positions[i] = new BlockPos(i < 5 ? i * 300 : i * 4000, 0, 0, 0);
                int initial = _catalog.Trader(jobs[i]).Capital;
                wallets[i] = world.Cash(i + 1, positions[i], 0, jobs[i], initial, cfg);
                opening += initial;
            }
            for (int day = 0; day < 365; day++)
            {
                if (day is >= 100 and < 130) continue;
                for (int player = 0; player < players; player++)
                {
                    int role = (day + player) % 7;
                    int index = random.Next(day < 180 ? 8 : 9);
                    int id = index + 1;
                    var pos = positions[index];
                    string job = jobs[index], uid = $"player-{player}";
                    string code = "game:" + (role == 4 && random.Next(2) == 0 ? "clay-fire" : products[role]);
                    var cash = world.Cash(id, pos, day, job, 0, cfg);
                    var session = new MarketSession(world, _values, _matrix, _groups, _caps, ledger, cfg, uid, pos,
                        (day / 24 % 4) switch { 0 => "Spring", 2 => "Fall", 3 => "Winter", _ => "Summer" },
                        new() { EntityId = id, Archetype = job, TraderMoney = cash.Balance, NextRefreshTotalDays = day + 7 });
                    var stack = new ItemStack(new TestItem(code, role == 2 ? 1 : 64), Math.Min(64, quantities[role]));
                    for (int slot = 0; slot * 64 < quantities[role]; slot++) session.Sell(slot, stack, 1, true);
                    var quote = session.Quote([]).SellSlotQuotes;
                    var lines = quote.Where(s => s.ConsumedUnits > 0)
                        .Select(s => session.Line(s.SellSlotIndex, false, s.ConsumedUnits, 1, s.TotalPayoutGears, s.Credit)).ToArray();
                    int sold = lines.Sum(l => l.Size);
                    Assert.InRange(sold, 0, quantities[role]);
                    bool remote = role == 6 && day % 2 == 0;
                    var trade = TradeReview.Create(id, day, new(remote ? 3000 : 1, true, true, true), cfg, lines, [], []);
                    double travel = remote ? 0 : role == 6 ? .5 : .1;
                    hours += 1 + travel;
                    invested += travel;
                    profit[role] -= travel;
                    if (!trade.Success || trade.PlayerDelta <= 0)
                    {
                        string reason = trade.Success ? "fee" : quote[0].Reason;
                        reasons[reason] = reasons.GetValueOrDefault(reason) + 1;
                        continue;
                    }
                    long token = book.Issue(uid, trade);
                    Assert.True(book.Confirm(uid, token, trade, out _));
                    Assert.False(book.Confirm(uid, token, trade, out _));
                    session.Commit();
                    cash.Transfer(trade.TraderDelta);
                    fees += trade.Fee;
                    receipts += trade.PlayerDelta;
                    gross[role] += trade.PlayerDelta + trade.Fee;
                    delivered[role] += sold;
                    confirmed++;
                    double inputs = sold * quote[0].BaseValue * .25 + .05;
                    invested += inputs;
                    profit[role] += trade.PlayerDelta - inputs;
                    var state = world.Market(id);
                    var reserve = state.Families[quote[0].SaturationKey];
                    Assert.InRange(reserve.Deviation, 0, 3 * reserve.Target * cfg.CapacityMultiplier
                        * state.Prosperity!.CapacityMultiplier + 1e-7);
                    Assert.Equal(opening + wallets.Sum(w => w.Issued), receipts + fees + wallets.Sum(w => w.Balance));
                }
            }
            world.Prune(365, cfg);
            double net = profit.Sum();
            Assert.Equal(opening + wallets.Sum(w => w.Issued), receipts + fees + wallets.Sum(w => w.Balance));
            Assert.InRange(Math.Abs(receipts - invested - net), 0, 1e-7);
            var causes = string.Join(",", reasons.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value}"));
            var roles = string.Join("/", profit.Select(x => Math.Round(x)));
            var prices = string.Join("/", gross.Select((value, i) => delivered[i] == 0 ? "-" :
                FormattableString.Invariant($"{(double)value / delivered[i]:F4}")));
            Assert.Equal(confirmed + reasons.Values.Sum(), players * 335);
            Assert.Equal(receipts + fees, gross.Sum());
            output.WriteLine($"PRICES {mode} {players} {prices}");
            output.WriteLine(FormattableString.Invariant(
                $"YEAR {mode} {players} {confirmed} {net / 365 / players:F2} {net / hours:F2} {net / invested:F2} {receipts} {wallets.Sum(w => w.Issued)} {fees} {roles} {causes}"));
        }
    }

    [Fact]
    public void LocalBenchmark()
    {
        _matrix.Load(TestRepoPaths.LoadTraderAffinitiesFile());
        _values.ApplyExplicitConfig(TestRepoPaths.LoadItemValuesFile());
        var world = new WorldSaturationRegistry { Catalog = _catalog };
        var cfg = new ComerciantesConfig { EnableRegionalEvents = false };
        var ledger = new SaturationCapLedger();
        var stack = new ItemStack(new TestItem("game:charcoal"), 64);
        var pos = new BlockPos(0);
        for (int i = 1; i <= 1000; i++)
        {
            var location = new BlockPos(i * 3000, 0, 0, 0);
            world.Cash(i, location, 1, "artisan", 40, cfg);
            world.Move(i, location, 1, "artisan", "food", new(100, .3, .125), 16, 2, 0, false, cfg);
        }
        world.Cash(1, pos, 1, "artisan", 40, cfg);
        int Quote()
        {
            var session = new MarketSession(world, _values, _matrix, _groups, _caps, ledger, cfg, "a", pos, "",
                new() { EntityId = 1, TraderMoney = 40, Archetype = "artisan", NextRefreshTotalDays = 7 });
            session.Sell(0, stack, 1, false);
            return session.Quote([]).SellSlotQuotes.Single().TotalPayoutGears;
        }
        for (int i = 0; i < 2000; i++) Quote();
        var timer = Stopwatch.StartNew();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10000; i++) Quote();
        timer.Stop();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"AFTER {timer.Elapsed.TotalMilliseconds / 10} us {bytes / 10000} B {System.Text.Encoding.UTF8.GetByteCount(world.ExportStateJson())} saved {Quote()} gears");
        world.Prune(365, cfg);
        Assert.Empty(world.Market(1).Families);
        Assert.Equal(40, world.Market(1).Cash!.Balance);
    }
}
