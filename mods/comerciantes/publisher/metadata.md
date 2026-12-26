# Traders Overhaul (`tradersoverhaul`)

Trade and directory translations control value order and emphasis. Currency icons and trend arrows scale with the text.

The selector shows the Settings version and host mod. Star favorites, switch to basic view and export settings to the clipboard. Review imported JSON before applying changes. In advanced settings, pick items and blocks for saturation groups and price overrides, or preview codes ending in `*` against your local catalog.

Hover over a blocked label to see its highlighted prerequisite. Click the label to reach that setting.

Preview a base price, check prosperity requirements and expand rules in the review tree to compare JSON changes by path. Undo and redo work separately inside the JSON editor.

Settings: Ctrl+Alt+O → Search. Find a rule by translated text or JSON key and filter by server authority, pending edits or saved customizations.

Advanced: edit prosperity, requests, saturation groups, caps and item values as highlighted JSON. Hover over a field in either pane for descriptions and limits. Use `{ }` to format JSON. Apply updates the draft. Save commits it.
Gold dots mark unsaved settings and a checkmark confirms a successful save. Gold gears mark currency, triangles show price trends and a bent arrow marks returned units.

## ModDB listing

- **Author:** FrovaHappy · AI-Assisted · Made in Argentina
- **Manifest version:** `0.3.0` · Early development
- **Side:** Universal. Install the same release on clients and server.
- **Dependencies:** Vintage Story `game` and `survival` 1.22.0. See [moddb.json](moddb.json) for the publishing targets.
- **Category:** Economy / Gameplay
- **Title, tagline, tags and links:** [moddb.json](moddb.json)
- **Languages:** English (`en`), Spanish (`es-es`), Latin American Spanish (`es-419`), Russian (`ru`)

## Player guide

Visit a trader, put up to five stacks in the sale area and choose up to five purchase lines. Review the accepted quantities and final payment. Leave room for every purchased item and any change. Confirm while the quote is current. Trader funds and inventory are shared, so another sale may require a new review.

- **Markets:** Nine professions, seasonal prices, nearby supply, finite orders and regional events. On Normal and easier presets, default orders can use the full family allowance. Rotation clears excess stock down to at most 10% above target on Normal. Hover over a quote for limits and recovery.
- **Recovery:** Sleep and calendar advances restore demand and funds even when the trader is unloaded. Automatic local demand recovery takes at most 16 game days on Hard after sales stop. The open trade refreshes at day and rotation boundaries outside confirmation. Custom rules and diagnostics are under Advanced.
- **Prosperity:** Two or three qualifying families can earn up to three points per seven days. At 6, 18 and 36 points, target capital and capacity increase, up to ×2 and ×1.5. `PreserveProsperityOnInactivity` starts on. Turn it off to deduct one point per complete idle cycle from the next cycle onward.
- **Resale:** Eligible items retain their attributes on a separate four-stack shelf for one cycle. The shelf takes one unit in four, beginning with the first non-stackable item.
- **Directory:** Press `K` or use the trade window. `LastVisitedSnapshot` is historical; `LiveKnownTraders` shows available current records. Reliable shared stock is required to buy remotely.
- **Transport:** Physical delivery within six blocks is free. `EnableInstantTrade` starts off. When enabled, remote orders require a known trader in the same dimension. Freight counts both directions at 0.01 gear per weighted unit per 1,000 blocks, rounded up to at least one gear.

## Configuration and compatibility

- Hover over a setting to see its source and any pending value.
- Failed server updates trigger recovery. If recovery fails, further writes are blocked for that workspace.
- The integrated server applies single-player world settings. Multiplayer admins can change economy rules live through the shared settings channel. Confirmed changes refresh active trading sessions. Review conflicts before saving again.
- To trace a save, match the `[SeraphSettingLib:Sync]` request ID and revision in the client and server debug logs.
- The base value table includes flint chisels, Crimson King maple seeds and numbered pig tusks. Trader eligibility rules still apply.

Open `Ctrl+Alt+O` for the built-in settings dialog. Multiplayer administrators set world rules. Client options are stored separately from server defaults. Use `ModConfig/tradersoverhaul.json` and `ModConfig/tradersoverhaul-server.json` for direct edits. Optional base-value inventory hints and server diagnostics are off by default. Diagnostics go to the game log.

Hover over a name for saved values and permissions. A gold dot marks unsaved changes. Reset (≈) turns gold for non-default values. In single-player, globes turn gold when values match global settings. Click a section globe to inherit global values for the entire group, then Save or Discard. Individual globes also allow confirmed global changes.

Select Very Easy, Easy, Normal (default), Hard, Extreme or Custom. Change prices, margin, durability, capital, capacity, regional influence and recovery independently. `MaxDemandRecoveryDays` sets an optional world or family deadline. The extra unit cap defaults to zero. Orders, events, prosperity and verified recipe inference start enabled.

The default buyback reference is half the trader's original price for the same pack before market adjustments. Copper, bronze, iron and steel have distinct tiers. Twenty raw nuggets count as one ingot of supply and earn less than the processed metal.

The catalog covers the 17 vanilla nugget variants, graded and crystallized ores, fuels, minerals, powders, alloys, wood, hides, textiles, metal parts and equipment. Ore prices follow recoverable metal. Material, workmanship and condition affect equipment prices. The server logs unpriced variants in known vanilla material families when the world loads.

For mod integration, use [the sample definition](../examples/economy.json) under `assets/<domain>/config/traderseconomy/`. Server overrides take precedence. Unverified goods, currency, bound items and containers with unverifiable contents cannot generate payouts. See [market rules, simulation results and migration details](../balance.md).

**Before upgrading:** stop the world and back up the entire save, settings and matching mod versions. Update all clients and the server for trade protocol 2. The first load backs up original market records and converts them to schema 3. Old visits remain available. Revisit the trader if shared stock is unavailable. The old general two-unit limit is reset; reapply it if desired. A damaged or unsupported snapshot locks trading. To restore, stop the world and restore the complete matching backup together.

## Publishing assets

- [Public description](description.html) and [unreleased changes](../changelogs/unreleased.md)
- `images/modicon.png` (256×256, linked to the package root), `images/moddb-logo.jpg` (480×480), `images/external-logo.jpg` (480×320), `images/icon.jpg` (1024×1024), `images/cover.jpg` (1376×768)
- The four existing screenshots predate the updated interface. Replace them during the [manual game check](screenshots/README.md) before publishing.
