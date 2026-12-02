# Unreleased

### Changed
- **UI dependency removed (`seraphui`)**: The `Seraph UI` library is no longer a runtime dependency. All UI components (`SystemUITheme`, `UiDialogBase`, `UiComposerExtensions`, etc.) are now compiled directly into `Traders Overhaul` from the shared `modules/ui` source module.
- **Shared debug logging (`ModDebug`)**: `QoLDebug` moved to the shared `modules/utils/src/Debug/ModDebug.cs`, compiled per-mod with independent state; in-game chat broadcast (`#ffb050`) and custom sink support preserved.
- **Release debug logging (`ComerciantesModSystem`, ConfigLib)**: Debug logging is now controlled exclusively by the ConfigLib "Debug and Diagnostics" option in both Debug and Release builds; the packager no longer toggles a separate Debug build.
- **Legacy `seraphui` warning (`LegacyModGuard`)**: A console warning now reminds players to remove the obsolete `seraphui` mod when it is still installed.

### Security
- **Trade cart integrity (`TradeCartPlanner`, `ComerciantesModSystem`)**: Buy cart lines are aggregated per selling slot, stock is validated cumulatively, line counts are capped and cost calculations use 64-bit totals.
- **Trader data hardening (`ComerciantesModSystem`, `KnownTradersRegistry`, `WorldSaturationRegistry`)**: Trader inspection requires a known trader or physical distance; malformed save/config data is sanitized and numeric settings are normalized.
- **Trader dialog fallback (`TraderDialogPatch`)**: The native trader dialog remains available when the custom network channel is not connected.
