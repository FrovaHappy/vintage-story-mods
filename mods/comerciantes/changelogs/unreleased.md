# Unreleased

### Added
- **Saturation caps by units and value (`PriceCalculator`, `SaturationCapRegistry`, `SaturationCapLedger`)**: Each item/group now has a local unit cap and a global GEV cap over a rolling window (3 days by default), whichever is reached first; inspired by community feedback from **Mr_Posey**.
- **Configurable saturation groups (`SaturationGroupRegistry`)**: Items can share saturation and volume caps through JSON patterns such as `"planks": ["game:planks-*"]`, with config overrides merged by group id.
- **Independent buy/sell multipliers (`ComerciantesConfig`, ConfigLib)**: `BuyPriceMultiplier` and `SellPayoutMultiplier` can be tuned separately, including ×5 values, with live preset-linked updates.
- **Custom economy preset (`EconomyMode.Custom`)**: Presets now update linked multipliers in ConfigLib and switch to `Custom` when a value is edited manually.

### Changed
- **Anti-arbitrage pricing (`PriceCalculator`, `ComerciantesModSystem`)**: Buyback caps now use the raw unit price normalized by pack `StackSize`, the most restrictive offer for duplicate items, and the effective purchase price after `BuyPriceMultiplier`.
- **Sell payout flow (`PriceCalculator`)**: `SellPayoutMultiplier` is applied to the final slot payout after lot rounding instead of modifying the unit price.
- **Saturation save migration (`WorldSaturationRegistry`)**: The saturation snapshot now carries a schema version; older snapshots reset once because group keys change the meaning of saved volume entries.
- **Saturation caps configuration (`ComerciantesConfig`)**: `SaturationVolumeCapMultiplier` was replaced by `SaturationMaxUnits`, `SaturationCapWindowDays` and per-item `SaturationCaps` overrides.
- **UI dependency removed (`seraphui`)**: The `Seraph UI` library is no longer a runtime dependency. All UI components (`SystemUITheme`, `UiDialogBase`, `UiComposerExtensions`, etc.) are now compiled directly into `Traders Overhaul` from the shared `modules/ui` source module.
- **Shared debug logging (`ModDebug`)**: `QoLDebug` moved to the shared `modules/utils/src/Debug/ModDebug.cs`, compiled per-mod with independent state; in-game chat broadcast (`#ffb050`) and custom sink support preserved.
- **Release debug logging (`ComerciantesModSystem`, ConfigLib)**: Debug logging is now controlled exclusively by the ConfigLib "Debug and Diagnostics" option in both Debug and Release builds; the packager no longer toggles a separate Debug build.
- **Legacy `seraphui` warning (`LegacyModGuard`)**: A console warning now reminds players to remove the obsolete `seraphui` mod when it is still installed.

### Security
- **Trade cart integrity (`TradeCartPlanner`, `ComerciantesModSystem`)**: Buy cart lines are aggregated per selling slot, stock is validated cumulatively, line counts are capped and cost calculations use 64-bit totals.
- **Trader data hardening (`ComerciantesModSystem`, `KnownTradersRegistry`, `WorldSaturationRegistry`)**: Trader inspection requires a known trader or physical distance; malformed save/config data is sanitized and numeric settings are normalized.
- **Trader dialog fallback (`TraderDialogPatch`)**: The native trader dialog remains available when the custom network channel is not connected.
- **Config refresh throttling (`ComerciantesModSystem`)**: Live ConfigLib changes are coalesced before rebuilding active trader sessions and broadcasting synchronization packets.
