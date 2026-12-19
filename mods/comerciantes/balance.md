# Traders Overhaul: market rules and calibration

Prices and balances are in rusty gears. A **GEV** is one gear of reference value, before difficulty, demand and rounding. A **family** shares a reserve and spending limit across variants and players. An **equivalent unit** measures physical supply: a bundle of four singles can contribute four units at any price.

## Choosing a world profile

Open **Ctrl+Alt+O** and select the server economy settings. Buy and sell are from the player's perspective. Capital sets a target, capacity scales family targets and budgets, and recovery changes the daily rate. Margin is `1 − AntiArbitrageCapFactor`. Wear is the minimum fraction of durability remaining, inclusive.

| `EconomyMode` | Buy | Sell | Capital | Capacity | Recovery | Margin | Nearby influence | Wear |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| VeryEasy | .75 | 1.35 | 2 | 2 | 2 | 10% | 10% | 30% |
| Easy | .90 | 1.15 | 1.5 | 1.5 | 1.5 | 15% | 20% | 40% |
| Normal (default) | 1 | 1 | 1 | 1 | 1 | 25% | 35% | 50% |
| Hard | 1.20 | .80 | .80 | .75 | .75 | 35% | 50% | 65% |
| Extreme | 1.50 | .60 | .60 | .50 | .50 | 45% | 65% | 80% |

`Custom` preserves independent edits. `BuyPriceMultiplier` and `SellPayoutMultiplier` range from 0.1 to 20, and `CapitalMultiplier`, `CapacityMultiplier` and `RecoveryMultiplier` from 0.1 to 10. Profile changes settle elapsed time under the preceding rules. Stock, money, credit, outstanding demand and spending carry over.

Leave `MaxDemandRecoveryDays` at zero for automatic local recovery. From 4T with no further sales, unchanged capacity and no custom deadline, equilibrium takes at most 6/8/12/16/24 game days from Very Easy through Extreme. A positive deadline (up to 365 days) sets a minimum daily rate of `abs(deviation) / days` when the reserve changes. Set `SaturationCaps.luxuries_relics.MaxDemandRecoveryDays` to 5 for faster relic turnover. Physical inventory rotation, orders and cash recovery remain independent.

## Prices, reserves and settlement

The source tables are [markets.json](assets/tradersoverhaul/config/markets.json), [trader_affinities.json](assets/tradersoverhaul/config/trader_affinities.json) and [item_values.json](assets/tradersoverhaul/config/item_values.json). Capital, family budget and capacity scale before specialization:

| Trader | Capital target | Budget | Capacity |
|---|---:|---:|---:|
| agriculture | 20 | 12 | 1.25 |
| artisan | 40 | 24 | 1.2 |
| buildmaterials | 25 | 16 | 1.5 |
| clothing | 35 | 22 | 1 |
| commodities | 30 | 18 | 1.3 |
| furniture | 25 | 16 | 1 |
| luxuries | 50 | 32 | 1 |
| survivalgoods | 25 | 16 | 1 |
| treasurehunter | 25 | 16 | 1 |

Food, grain and fuel are general goods. Other families need a relevant trade or an active order. Affinities above one scale the target and budget as well as the bid. Unrecognized traders accept verified general goods. Seasons change farming by +25% in spring, grain by −20% in fall and food, fuel, pelts and work clothing by +10%, +25%, +15% and +20% in winter respectively. `SeasonStrength` defaults to 1 (0–2).

1. At equilibrium the reserve equals target **T**. Player deliveries increase it and purchases reduce it down to zero. At reserve/T of `0, .25, .5, 1, 1.5, 2, 3, 4`, demand is `1.60, 1.35, 1.20, 1, .70, .40, .15, 0`. Prices integrate the intervening line segments over each shipment. At 4T the trader stops buying that family.
2. `NearbyPartial` applies each neighbor's own deviation once, with weight `SaturationSpilloverFactor × (1 − distance/radius)` inside the same dimension. The result is bounded to 0.4–1.6. `SaturationSpilloverRadius` defaults to 1,500 blocks; zero disables diffusion. `LocalOnly` isolates markets. `Global` uses shared GEV pressure.
3. Original offers use the physical price per unit. The default bid reference is half the cheapest original unit price for that code and material at the trader, including remote offers. Server overrides, integrations and exclusions take precedence. Secondhand goods start at twice the reference value and cannot set a new base bid. The retail market factor stays between 0.6 and 1.6, before condition and buy difficulty. Bids include condition, specialization, demand, region, season, requests and sell difficulty. The ceiling accounts for the cheapest comparable offer, including purchased offers through refresh and the resale price of incoming goods. Automatic categories share demand while price limits compare like products. Explicit economic families still share a price limit per equivalent unit.
4. On Normal, Easy and Very Easy, the nine professions have a family budget of at least 90% of base capital before capacity scaling. Default orders use the full target and family budget. Other modes keep half shares except for luxury orders. Changing either share applies the configured pair directly. `Requests.OrderDays` can shorten this period. Regional events (`EnableRegionalEvents`) rotate fuel, food, grain and farming by dimension and 2,048-block zone, with 160 units and 24 gears shared for seven days. Both are on. Bonus defaults are +20% and +50%, with a combined seasonal/request ceiling of ×1.6.
5. Five sale slots are grouped by reproducible item identity. A new sale needs at least one gear of payable goods. Fractional settlements persist in millionths per player, trader, identity and direction. Unpaid fractions count against shared funds. Purchases and sales settle their net difference; the review shows accepted quantities, change, freight and remaining credit. Changing the cart requires a new review. Each confirmation is single use, valid for at most 0.01 game days and subject to revalidation.
6. Eligible goods enter a separate four-stack shelf at one in four by family. Non-stackables start with the first piece. A full shelf sends overflow to consumption. Lots expire one economic cycle after acquisition. The reserve already includes them. Bound items, unverifiable contents and spoiled goods cannot be sold; perishables without reliable preservation stay off the shelf.

### Recovery and prosperity

At each recorded inventory rotation, the excess above target is capped at 0%, 5%, 10%, 20% or 30% of the family target from Very Easy to Extreme (10% for Custom). Spent allowance uses the same ceiling relative to capacity-scaled base capital. Scarcity, cash, personal credit, rolling caps and physical items are preserved. A short order expiration does not trigger rotation. Older saves recover the next rotation from pending order resets when available.

When an older reserve has a missing deadline rate, settlement restores the effective deadline from the remaining deviation before applying elapsed days. A family with an explicit zero deadline keeps automatic recovery. Clearing a surplus releases its entire spent budget.

Only elapsed calendar days count, including sleep. Automatic recovery uses `T × max(0.25, daily rate) × RecoveryMultiplier` per day. Consuming surplus releases the corresponding budget. The wallet recovers only its deficit at `target capital × RecoveryMultiplier / CycleDays` per day. Fractions carry forward; earned surpluses remain. At a target of 28 in Normal, an empty wallet has 2 gears in half a day, 4 after one day and 28 after seven. Offer refresh adds no second payment.

`ProsperityEnabled` and `PreserveProsperityOnInactivity` default to true. `Prosperity` sets seven-day cycles. Each family needs net activity worth 10% of base capital. Count useful supplies, filled orders, absorbed surplus and original purchases, offsetting returns. Unsold shelf stock waits until expiry before entering the consumption queue. Two or three qualifying families earn two or three points across all players. One family alone earns zero. At 6/18/36 points, target capital rises to ×1.25/1.5/2 and capacity and budgets to ×1.15/1.30/1.50. Higher targets fill gradually. With preservation off, each complete empty cycle under that rule costs one point. Disabling prosperity freezes points and removes the multipliers.

### Freight and directory

**K** opens personal discoveries. `LastVisitedSnapshot` shows the last visit; `LiveKnownTraders` updates available records. Only verified shared stock can be traded. Within `MaxPhysicalTradeDistance` (6 blocks) delivery is free. `EnableInstantTrade` defaults off. Remote confirmations require a known, valid trader in the same dimension.

Freight is `max(1, ceil(sum(equivalent units × weight) × distance / 1000 × TransportRate))` across **both** shipments. Default `TransportRate` is 0.01. Metals and furniture weigh 2, building materials and weapons/mining 1.5, pelts/textiles and luxuries/relics 0.5, everything else 1. Example: 64 charcoal out and 8 metal units back over 3,000 blocks cost 3 gears. Freight leaves circulation. Hotbar and bags must hold the complete delivery.

## Integration and migration

Install a data file under `assets/<domain>/config/traderseconomy/<name>.json`. The [working example](examples/economy.json) covers products, costs, affinities, grouping and limits. Use `domain:code` or a trailing `*`. Currency, internal items and mandatory exclusions remain blocked. Priority is server override, integration, built-in table, verified trade list, then verifiable recipe. Exact matches precede the longest prefix within a layer. Tied packs resolve by ordinal source path and report the conflict. The sale tooltip identifies the source, rule and confidence.

Use `BaseValue` per physical unit, `Category` from the market table, a stable `EconomicGroup` and `EquivalentUnits` per item. Optional `DemandCapacity` and `DailyConsumption` set the target and daily fraction. Set `Tradeable` to false for an exclusion. `PreviousGroup` keeps an earlier reserve key across a rename. Removing a mod suspends unavailable offers until reconciliation or expiry. Restore the compatible definition and item attributes to resume.

`AllowInferredValues` defaults on. Grid and smelting adapters read resolved game data. Supply explicit `Processes` for cooking, forging and custom processes. Declare inputs, outputs, returns, fractional wear and verified fuel/work costs. The cheapest complete nonrecursive route divides net cost across outputs. Reversible packing conversions share a budget. An item name alone never establishes value. Unresolved goods have no payout.

### Upgrading an existing world

1. Stop the world and copy the whole save, both settings files and matching mod versions. Upgrade clients and server together (trade protocol 2). Test on a copy first.
2. Startup preserves the original saturation, cap and discovery records plus effective settings in `tradersoverhaul_before_economy`. It recovers elapsed legacy GEV, converts remaining local volume to equivalent units, falls back to unit history when needed and regroups the limits. Global pressure is retained for `Global`. Prior activity grants no prosperity. Old visits remain visible; visit again to establish reliable shared stock.
3. A validated `tradersoverhaul_economy` record (schema 3) completes migration. An interrupted conversion can resume from the original backup. Invalid or newer records lock trade. Keep those files for diagnosis. To roll back, stop the world, restore the complete pre-upgrade save, settings and matching mod versions together, then reopen. The embedded backup covers market data only; restoring just that record could separate stock from player inventories.

| Previous setting | Current meaning |
|---|---|
| `EconomyMode`, `BuyPriceMultiplier`, `SellPayoutMultiplier` | Five difficulty profiles plus `Custom`. Retired names default to Normal. Explicit values are retained and independent changes select `Custom`. |
| `MinDurabilityRatio`, `AntiArbitrageCapFactor` | Minimum condition and maximum buyback fraction, both 0–1. |
| `DailyDemandMinPct`, `DailyDemandMaxPct` | Order and regional bonuses respectively, 0–60 each. |
| `SaturationScope`, `SaturationSpilloverRadius`, `SaturationSpilloverFactor` | Local, nearby or global pressure; nearby distance and strength. |
| `SaturationS50`, `SaturationCurvePower`, `SaturationMinFloor`, `SaturationRecoveryPerDay` | Server file only: global curve midpoint (15 GEV), exponent (1.6), floor (.1) and base recovery (8 GEV/day). The last also settles legacy pressure. |
| `SaturationMaxUnits`, `SaturationCapWindowDays` | The old general value of 2 becomes 0 (unlimited), including a manually chosen 2. Reapply it after migration if desired. Default window: three days. |
| `SaturationGroups`, `SaturationCaps`, `ItemValueOverrides` | Existing maps remain. `MaxUnits` limits local units; `MaxVolumeGev` independently limits worldwide volume. Explicit family limits take precedence. |
| `DirectorySyncMode`, `EnableInstantTrade`, `MaxPhysicalTradeDistance` | History mode, remote permission and free local range. Remote trades now incur freight. |
| `ShowValuationInInventoryTooltip`, `EnableDebugLogging` | Client base hints and server log diagnostics remain optional and default off. |

Server defaults live in `ModConfig/tradersoverhaul-server.json`, client preferences in `ModConfig/tradersoverhaul.json`. The settings dialog preserves world overrides and multiplayer permissions.

## Reproducing the measurements

From the repository root, run:

```powershell
dotnet test tests/Comerciantes.Tests -c Release --no-restore --filter FullyQualifiedName~EconomySimulation --logger 'console;verbosity=detailed'
```

These are deterministic model scenarios, not playtime measurements. The benchmark varies with machine load. [EconomySimulation.cs](../../tests/Comerciantes.Tests/Pricing/EconomySimulation.cs) emits `SP`, `BASKET`, `LOAD`, `YEAR`, `PRICES` and `AFTER`. [SettlementMatrixTests.cs](../../tests/Comerciantes.Tests/Pricing/SettlementMatrixTests.cs) separately exercises mixed carts, fractional ceilings, returns, stock and cash conservation.

### Automatic recovery: isolated luxury market

Starting at 4T with an empty wallet and exhausted budget, the isolated trader simulation measured these times in game days:

| Profile | Next payable lot | Equilibrium | Full wallet |
|---|---:|---:|---:|
| Very Easy | 2.481 | 6 | 3.500 |
| Easy | 3.741 | 8 | 4.667 |
| Normal | 6.400 | 12 | 7.000 |
| Hard | 10.222 | 16 | 9.333 |
| Extreme | 18.847 | 24 | 14.000 |

The Hard artisan regression also checks two stacks of 128 rough gems after reloading and advancing 18 days. An open trade requests updated offers on day and rotation boundaries, except during confirmation.

### Historical baseline: isolated trader

The remaining simulation tables below record the earlier family rates before automatic recovery.

No neighbors, travel, purchases, deadlines or special orders. Base capital 28, budget 16, affinity and condition 1, two units offered at a base value of 2 each. Every cell reports **days to next payable sale / reserve equilibrium / full wallet**. The first table starts after a normal sale. The second starts at 4T, spent budget 16 and an empty wallet. All 160 scenarios reached a payable sale. The test compares actual settlement just before and after the projected instant (±0.000001 day where applicable). Figures below are rounded to three decimals.

| Family (base T, rate/day) | VeryEasy | Easy | Normal | Hard | Extreme |
|---|---|---|---|---|---|
| artisan_raw (512, 15%) | 0/.007/.312 | 0/.012/.444 | 0/.026/.750 | 0/.046/1.217 | 0/.104/1.647 |
| base_metals (32, 15%) | 0/.104/.312 | 0/.185/.444 | 0/.417/.750 | 0/.741/1.217 | 0/1.667/1.647 |
| building_materials (256, 15%) | 0/.013/.312 | 0/.023/.444 | 0/.052/.750 | 0/.093/1.217 | 0/.208/1.647 |
| crafting_tools, field_gear (12, 7%) | 0/.595/.312 | 0/1.058/.444 | 0/2.381/.750 | 0/4.233/.812 | 0/9.524/1.647 |
| farming (96, 15%) | 0/.035/.312 | 0/.062/.444 | 0/.139/.750 | 0/.247/1.217 | 0/.556/1.647 |
| food, grain (100, 30%) | 0/.017/.312 | 0/.030/.444 | 0/.067/.750 | 0/.119/1.217 | 0/.267/1.647 |
| fuel (160, 20%) | 0/.016/.312 | 0/.028/.444 | 0/.062/.750 | 0/.111/1.217 | 0/.250/1.647 |
| furniture_glass (8, 3%) | 0/2.083/.312 | 0/3.704/.444 | 0/8.333/.750 | 0/14.815/.812 | 0/33.333/1.647 |
| jewelry (6, 2%) | 0/4.167/.312 | 0/7.407/.444 | 0/16.667/.750 | 0/29.630/.812 | 0/66.667/.824 |
| luxuries_relics (5, 1%) | 0/10/.312 | 0/17.778/.444 | 0/40/.750 | 0/71.111/.812 | 31.172/160/.824 |
| noble_clothing (8, 10%) | 0/.625/.312 | 0/1.111/.444 | 0/2.500/.750 | 0/4.444/.812 | 0/10/1.647 |
| pelts_textiles (48, 10%) | 0/.104/.312 | 0/.185/.444 | 0/.417/.750 | 0/.741/1.217 | 0/1.667/1.647 |
| weapons_mining (8, 5%) | 0/1.250/.312 | 0/2.222/.444 | 0/5/.750 | 0/8.889/.812 | 0/20/1.647 |
| work_clothing (12, 10%) | 0/.417/.312 | 0/.741/.444 | 0/1.667/.750 | 0/2.963/.812 | 0/6.667/1.647 |

| Fully saturated family | VeryEasy | Easy | Normal | Hard | Extreme |
|---|---|---|---|---|---|
| artisan_raw | 3.806/10/3.5 | 5.648/13.333/4.667 | 9.346/20/7 | 14.690/26.667/9.333 | 27.089/40/14 |
| base_metals | 3.855/10/3.5 | 5.735/13.333/4.667 | 9.542/20/7 | 15.037/26.667/9.333 | 27.825/40/14 |
| building_materials | 3.809/10/3.5 | 5.654/13.333/4.667 | 9.359/20/7 | 14.713/26.667/9.333 | 27.141/40/14 |
| crafting_tools, field_gear | 8.446/21.429/3.5 | 12.620/28.571/4.667 | 21.190/42.857/7 | 33.545/57.143/9.333 | 62.044/85.714/14 |
| farming | 3.820/10/3.5 | 5.673/13.333/4.667 | 9.403/20/7 | 14.790/26.667/9.333 | 27.315/40/14 |
| food, grain | 1.910/5/3.5 | 2.836/6.667/4.667 | 4.700/10/7 | 7.393/13.333/9.333 | 13.652/20/14 |
| fuel | 2.860/7.5/3.5 | 4.246/10/4.667 | 7.031/15/7 | 11.056/20/9.333 | 20.403/30/14 |
| furniture_glass | 20.054/50/3.5 | 30.064/66.667/4.667 | 50.833/100/7 | 80.741/133.333/9.333 | 149.175/200/14 |
| jewelry | 30.602/75/3.5 | 46.023/100/4.667 | 78.333/150/7 | 124.815/200/9.333 | 230.337/300/14 |
| luxuries_relics | 62.037/150/3.5 | 93.527/200/4.667 | 160/300/7 | 255.555/400/9.333 | 471.172/600/14 |
| noble_clothing | 6.016/15/3.5 | 9.019/20/4.667 | 15.250/30/7 | 24.222/40/9.333 | 44.752/60/14 |
| pelts_textiles | 5.756/15/3.5 | 8.556/20/4.667 | 14.208/30/7 | 22.370/40/9.333 | 41.374/60/14 |
| weapons_mining | 12.032/30/3.5 | 18.039/40/4.667 | 30.500/60/7 | 48.444/80/9.333 | 89.505/120/14 |
| work_clothing | 5.912/15/3.5 | 8.834/20/4.667 | 14.833/30/7 | 23.481/40/9.333 | 43.431/60/14 |

### Basket and industrial shipments

Basket: median net gears across nine traders for selling 64 charcoal at base .125 while buying two single-unit packs anchored at 2 each, opening wallet 28. Loads: 10,000 blue clay to an artisan or 500 black bronze pickaxes to a survival goods trader, one fresh market each, wallet 40, no elapsed time. Batches rotate between 1 or 20 players. Accepted quantities were identical. The payout columns show **one player / twenty players**; separate fractional credits explain different whole-gear totals.

| Profile | Basket | Clay accepted | Clay payout | Picks accepted | Pick payout |
|---|---:|---:|---:|---:|---:|
| VeryEasy | +6 | 3,840 | 40/36 | 4 | 32/32 |
| Easy | +4 | 2,560 | 29/25 | 3 | 24/24 |
| Normal | +2 | 1,600 | 16/14 | 2 | 13/13 |
| Hard | 0 | 1,280 | 10/8 | 2 | 10/10 |
| Extreme | −4 | 640 | 4/4 | 2 | 7/7 |

### Metal progression

Base bids in gears before demand and rounding:

| Item | Copper | Tin bronze | Bismuth bronze | Black bronze | Iron | Meteoric iron | Steel |
|---|---:|---:|---:|---:|---:|---:|---:|
| Ingot | 1 | 2 | 2.25 | 2.75 | 4 | 5.5 | 7 |
| Pickaxe | 3.5 | 5.5 | 6 | 6.5 | 8 | 9.25 | 12 |
| Felling axe | 3 | 5 | 5.5 | 6 | 8 | 9.25 | 11 |
| Falx | 3 | 5 | 5.5 | 6 | 9 | 9.25 | 11 |

Listed goods use half the lowest average vanilla retail price per unit as a baseline. For example, eight charcoal sell for two gears, giving a reference bid of 0.125 each. A physical offer takes precedence over that average. Twenty nuggets consume one ingot of demand. Their reference value is 75% of the corresponding ingot, or 50% for iron ores to allow for bloom processing. Twenty malachite give 0.75 gears of base value; twenty hematite, limonite or magnetite give 2. Individual payments still require a payable lot and available funds.

### Ore and material coverage

The table covers all 17 nugget variants in the base game's `ore-nugget` list, plus a stibnite reference for the graded ore files. Wolframite, rhodochrosite and stibnite have direct unit prices. Rarity, typical depth, required mining tier and industrial uses inform these estimates. The server does not track where a stack was mined.

| Ore | Poor | Medium | Rich | Bountiful |
|---|---:|---:|---:|---:|
| Cassiterite, gold in quartz | 1 | 2 | 3 | 4 |
| Silver in quartz | 2 | 3 | 4 | 5 |
| Hematite | 4 | 5 | 6 | 8 |
| Other graded ores | 3 | 4 | 5 | 7 |

Numbers are nugget equivalents. Crystallized ore doubles them. Unbroken ore is priced at 90% of its nugget yield to leave room for crushing. For example, rich hematite gives a reference bid of 0.54 gears per piece, or 1.08 for crystallized ore. Coal uses fuel demand. Industrial minerals, crushed minerals and powders use raw material demand.

`metalWork` rows contain `[ingot equivalents, labor units]`. Base price is metal cost plus `labor × (0.25 + 0.125 × ingot price)` for heating, wear and assembly. These are balance estimates. Exact `values` entries take priority. Plates use two ingots, rods half and bits one twentieth. Finished tools and armor count by piece, with condition applied separately. Shields use the stack's metal attribute. `materialPrices` lists exact paths with finite brace alternatives, including stone tools, hides, planks, textiles and ceramics.

On world load, the server checks registered `game:` items in the catalog's known families after applying integrations, server rules, trade lists and recipes. The log lists missing variants in groups of 25. Entirely new families require a catalog review. Exclusions, unfinished work pieces and other domains are outside this check. To repeat the automated checks, run `dotnet test tests/Comerciantes.Tests --filter FullyQualifiedName~MaterialCoverageTests`.

### One simulated year

Seed 24601 per run, days 0–364, no deliveries on days 100–129. Nine traders in catalog order: five spaced 300 blocks apart, four at x = 20,000/24,000/28,000/32,000. The last is unavailable until day 180. Each player tries one randomly selected trader per active day. Seasons rotate every 24 days. Professions rotate by `(day + player index) % 7`:

1. Farmer: 48 fat. 2. Miner: 8 copper ingots. 3. Smith: 1 black bronze pickaxe. 4. Hunter: 12 plain leather. 5. Artisan: 320 blue or fire clay, randomly selected. 6. Explorer: 1 rough peridot. 7. Carrier: 64 charcoal; remote over 3,000 blocks on even days.

Each attempt costs one hour plus travel: 0.1 hour and gear locally, 0.5 for the physical carrier, zero for remote delivery. Successful sales cost 25% of delivered base value plus 0.05 gear of wear. Net deducts inputs, travel, wear and freight. Net/day divides by 365 and player count; net/hour and net/investment use total hours and modeled expenses. Receipts are after freight and before modeled costs. Issued counts wallet replenishment. Each accepted operation reconciles opening money plus issuance with wallets, receipts and fees; a second confirmation must fail.

| Profile | Players | Accepted | Net/day | Net/hour | Net/investment | Receipts | Issued | Freight |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| VeryEasy | 1 | 223 | 7.75 | 7.53 | 3.82 | 3,571 | 4,027 | 48 |
| VeryEasy | 20 | 4,138 | 6.49 | 6.31 | 3.71 | 60,153 | 61,679 | 877 |
| Easy | 1 | 223 | 7.18 | 6.98 | 3.58 | 3,354 | 3,660 | 48 |
| Easy | 20 | 3,425 | 4.17 | 4.05 | 3.27 | 39,735 | 40,753 | 777 |
| Normal | 1 | 223 | 5.54 | 5.38 | 2.90 | 2,720 | 2,853 | 48 |
| Normal | 20 | 2,561 | 1.72 | 1.67 | 2.26 | 18,126 | 18,757 | 629 |
| Hard | 1 | 223 | 3.78 | 3.67 | 2.02 | 2,060 | 2,126 | 48 |
| Hard | 20 | 2,339 | .80 | .78 | 1.22 | 10,676 | 11,130 | 477 |
| Extreme | 1 | 218 | 1.93 | 1.88 | 1.09 | 1,351 | 1,314 | 44 |
| Extreme | 20 | 1,992 | .08 | .08 | .12 | 5,379 | 5,511 | 210 |

Vectors use the seven professions in the order above. Prices are gross gears per delivered unit. Annual net is rounded by profession. Declines include skipping sales with a nonpositive return after freight.

| Profile / players | Unit prices | Annual net by profession | Declines |
|---|---|---|---|
| VeryEasy / 1 | .4446/1.3036/8.5333/2.7215/.0457/13.1154/.1546 | 652/230/98/871/392/270/317 | interest 112 |
| VeryEasy / 20 | .4369/1.3055/8.5616/2.7149/.0464/12.7255/.1523 | 9314/4481/2308/15135/6639/4168/5343 | interest 2134, budget 10, cash 413, fee 5 |
| Easy / 1 | .4223/1.2366/7.8000/2.6090/.0437/12.9231/.1452 | 610/215/87/787/371/265/288 | interest 112 |
| Easy / 20 | .4128/1.2774/7.9283/2.5691/.0405/11.7741/.1386 | 5825/3428/1474/9230/4165/2395/3913 | interest 2134, budget 58, cash 1069, fee 14 |
| Normal / 1 | .3665/1.0536/6.8000/2.2563/.0362/11.0769/.1243 | 494/174/72/556/287/217/224 | interest 112 |
| Normal / 20 | .3410/1.0871/6.6718/2.2764/.0281/9.6552/.1121 | 2189/1760/559/3891/1722/522/1924 | interest 2134, budget 104, cash 1871, fee 30 |
| Hard / 1 | .2873/.8235/5.4000/1.7763/.0272/8.6538/.0980 | 342/121/51/382/187/154/143 | interest 112 |
| Hard / 20 | .2080/.8494/5.2716/1.8015/.0168/6.6744/.0830 | 987/1041/196/2098/698/82/771 | interest 2134, budget 91, capacity 1, cash 2053, fee 77, lot 3, order 2 |
| Extreme / 1 | .2006/.5890/3.8000/1.3037/.0175/5.9565/.0703 | 184/68/27/211/84/74/57 | interest 112, budget 3, fee 2 |
| Extreme / 20 | .0592/.5812/3.5741/1.2500/.0077/3.5909/.0494 | −429/508/7/999/−371/−50/−84 | interest 2134, budget 177, capacity 125, cash 1870, fee 202, lot 195, order 5 |

The fixed basket gets less profitable at every step. In Normal with 20 players, 2,134 attempts lack demand and 1,871 run out of cash. In Extreme only the miner, hunter and smith earn positive aggregate profits with 20 players. The simulation assumes continued trips even after losses.

### Cost of a local quote

Release, 2,000 warm-up calls followed by 10,000 measured calls. Day 1, 64 charcoal at an artisan, 40 gears, no unit cap, 1,000 traders spaced 3,000 blocks apart, 2 GEV of unrelated food per trader. The current run disables regional events. Results are one local run, with allocations measured on the quoting thread and UTF-8 size for the world registry alone.

| Implementation | µs/quote | Allocated bytes/quote | Saved bytes | Payout |
|---|---:|---:|---:|---:|
| `18bcdca` legacy valuation | 3.888 | 688 | 112,607 | 5 |
| `MarketSession` | 4.875 | 6,112 | 672,633 | 10 |

The full quote costs about 1 µs more in this run. Allocation grew 8.9× and the saved registry about 6×. The new measurement includes session and response construction, wallets, reserves and progression. It excludes rendering, network transfer, player history and disk I/O. The regional lookup uses dimension and zone buckets. The pruning check advances to day 365, verifies removal of the recovered reserve and preserves the 40-gear balance.
