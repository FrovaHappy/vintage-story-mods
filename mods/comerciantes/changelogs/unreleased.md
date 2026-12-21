# Unreleased

## Added

<!-- change: TO-001; action: add -->
- **Settings review (`Settings`)**: Track unsaved changes by section, discard edits, check server permissions and choose whether to inherit or promote single-player values.
<!-- change: TO-002; action: add -->
- **Settings (`Settings`)**: Hover over a name for help. A gold globe indicates a global match, gold ≈ marks a non-default value, and a dot marks unsaved changes. In single-player, click a section globe to link the entire group to global values on save.

<!-- change: TO-003; action: add -->
- **Inventory rotation (`WorldSaturationRegistry`)**: Reduce excess stock and release family budgets once per recorded rotation. Normal and easier presets use full default orders across all nine professions, with a family allowance of at least 90% of base capital before capacity scaling.

<!-- change: TO-004; action: add -->
- **Luxury orders (`MarketRequest`)**: Default gem orders can use the full family allowance. Existing active orders scale their remaining share once. Valuation logs include the family and limiting rule.

<!-- change: TO-005; action: add -->
- **Existing family budgets (`WorldSaturationRegistry`)**: Restore missing recovery rates from the world deadline before settling elapsed time. Explicit automatic family overrides survive reloads.

<!-- change: TO-006; action: add -->
- **Calendar recovery (`FamilyReserve`)**: Local demand now recovers automatically by difficulty, including slow luxury markets. Open trades refresh on calendar changes and distinguish cart limits from existing surplus. Advanced settings group custom rules and diagnostics; four global curve controls remain available in the server file.

<!-- change: TO-007; action: add -->
- **Regional markets (`MarketSession`)**: Both buying and selling prices respond to local supply, neighboring traders, seasonal demand, limited orders and regional events.
<!-- change: TO-008; action: add -->
- **Difficulty profiles (`EconomyMode`)**: Choose Very Easy through Extreme or tune capital, capacity, recovery, prices, margin, durability and nearby influence independently.
<!-- change: TO-009; action: add -->
- **Trader prosperity (`Prosperity`)**: Trade across several families to grow a trader's target capital and capacity for everyone, with idle progress preserved by default.
<!-- change: TO-010; action: add -->
- **Secondhand goods (`ResaleLot`)**: Traders put some eligible purchases on a four-stack shelf for one economic cycle, preserving item condition.
<!-- change: TO-011; action: add -->
- **Trade review (`TradeReview`)**: Check accepted quantities, fractional credit, freight and net payment before confirming the entire delivery.
<!-- change: TO-012; action: add -->
- **Recovery estimates (`Availability`)**: See why a sale is limited and when the next lot may be payable, with optional recovery deadlines per family.
<!-- change: TO-013; action: add -->
- **Mod integration (`EconomyPack`)**: Define values, equivalent goods, affinities, processes and limits in data files and inspect the valuation source in the sale tooltip.
<!-- change: TO-014; action: add -->
- **World migration (`EconomySave`)**: Existing worlds preserve an automatic backup of market records and settings before conversion.
<!-- change: TO-015; action: add -->
- **Shared settings module and vanilla-styled settings dialog (`ComerciantesSettingsProvider`, `GuiDialogSettings`)**: All trader economy, saturation, rules and debug options now live in a shared SystemUI-based settings dialog opened with `Ctrl+Alt+O`, with per-setting help, individual reset, `Reset All`, `Save`, discard confirmation and a globe button that promotes a single-player world override into the global config.
<!-- change: TO-016; action: add -->
- **Split configuration files with legacy migration (`tradersoverhaul.json`, `tradersoverhaul-server.json`)**: Client and server settings are stored separately through the shared settings library, preserving unknown JSON keys and complex structures (`ItemValueOverrides`, `SaturationGroups`, `SaturationCaps`) while automatically migrating the previous combined config. Multiplayer server rules are admin-only and stored per world; client preferences remain isolated per server/world.
<!-- change: TO-017; action: add -->
- **Live economy refresh on save (`PriceCalculator`, `SaturationGroupRegistry`, `SaturationCapRegistry`)**: Committed settings immediately reapply item valuation overrides, saturation groups and caps, presets and debug logging, and refresh active trader sessions and connected clients.

## Changed

<!-- change: TO-018; action: add -->
- **Trading profiles (`EconomyMode`)**: Retired Stingy, Balanced and Businessman. Old mode names fall back to Normal; explicit parameters can still produce a Custom profile.
<!-- change: TO-019; action: add -->
- **Prices (`MarketSession`)**: Default buyback starts at half the original retail pack price before market adjustments. A cheap tool no longer caps unrelated tools in the same demand category.
<!-- change: TO-020; action: add -->
- **Material prices (`Trading`)**: Traders value all 17 vanilla nugget types, graded and crystallized ores, fuels, minerals, powders, alloys, components, hides, textiles and equipment by material.
<!-- change: TO-021; action: add -->
- **Coverage check (`Server`)**: The server reports unpriced variants in known vanilla material families when a world loads.

<!-- change: TO-022; action: add -->
- **Shared funds (`TraderCash`)**: Calendar time including sleep restores a trader's deficit, while earned surpluses remain available to local and remote customers.
<!-- change: TO-023; action: add -->
- **Directory trading (`KnownTradersRegistry`)**: Historical visits remain available for reference, and remote orders use verified shared stock with freight charged on both shipments.
<!-- change: TO-024; action: add -->
- **Multiplayer compatibility (`TradeReview`)**: Update the server and all clients together to use the new trade confirmation protocol.
<!-- change: TO-025; action: add -->
- **Sale eligibility (`ItemValuationRegistry`)**: Traders accept useful goods and active orders with a reliable value and reject spoiled, bound or unverifiable items.
<!-- change: TO-026; action: add -->
- **Vanilla interface (`SystemUI`)**: The trader directory and settings dialog now share the same vanilla styling without requiring a separate UI mod.
<!-- change: TO-027; action: add -->
- **Trade diagnostics (`EnableDebugLogging`)**: Debug messages now go to the game logs instead of appearing in player chat.

## Fixed

<!-- change: TO-028; action: fix -->
- **Settings recovery (`SeraphSettingLib`)**: Report module errors through the settings dialog and block further writes when recovery fails.

<!-- change: TO-029; action: fix -->
- **Multiplayer settings (`SeraphSettingLib`)**: Show rule sources and pending values on hover to keep rows as compact as in single-player.

<!-- change: TO-030; action: fix -->
- **Settings diagnostics (`SeraphSettingLib`)**: Debug logs now link each settings request to its server result and client refresh by request ID and revision.

<!-- change: TO-031; action: fix -->
- **Live economy settings (`SeraphSettingLib`)**: Saving world rules now refreshes server pricing and active trading sessions. Concurrent edits are checked against the current world revision.

<!-- change: TO-032; action: fix -->
- **Missing trade values (`ItemValuationRegistry`)**: Assign base values to flint chisels, Crimson King maple seeds and 19 numbered pig tusk variants.
<!-- change: TO-033; action: fix -->
- **Single-player startup (`SeraphSettingLib`)**: Keep settings local in single-player and register the sync channel only in multiplayer.

<!-- change: TO-034; action: fix -->
- **Supply limits (`SaturationCapRegistry`)**: New settings default to no unit cap and local unit limits no longer create implicit global volume limits.
<!-- change: TO-035; action: fix -->
- **Lot payments (`PriceCalculator`)**: Check limits before accepting each lot, apply payout multipliers before rounding and enforce fractional buyback ceilings using the cheapest effective offer.
<!-- change: TO-036; action: fix -->
- **Unknown items (`ItemValuationRegistry`)**: Remove flat payments for unidentified goods and unresolved recipe ingredients.
<!-- change: TO-037; action: fix -->
- **Shared limits (`SaturationCapLedger`)**: Large sales histories survive reloads and partial expirations count toward the earliest available sale.
<!-- change: TO-038; action: fix -->
- **Delivery failures (`TradeDelivery`)**: A full inventory or changed stack cancels the exchange without leaving a partial payment or dropping items.
