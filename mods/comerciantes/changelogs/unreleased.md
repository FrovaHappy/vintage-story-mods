# Unreleased

## Added

- **Shared settings module and vanilla-styled settings dialog (`ComerciantesSettingsProvider`, `GuiDialogSettings`)**: All trader economy, saturation, rules and debug options now live in a shared SystemUI-based settings dialog opened with `Ctrl+Alt+O`, with per-setting help, individual reset, `Reset All`, `Save`, discard confirmation and a globe button that promotes a single-player world override into the global config.
- **Split configuration files with legacy migration (`tradersoverhaul.json`, `tradersoverhaul-server.json`)**: Client and server settings are stored separately through the shared settings library, preserving unknown JSON keys and complex structures (`ItemValueOverrides`, `SaturationGroups`, `SaturationCaps`) while automatically migrating the previous combined config. Multiplayer server rules are admin-only and stored per world; client preferences remain isolated per server/world.
- **Live economy refresh on save (`PriceCalculator`, `SaturationGroupRegistry`, `SaturationCapRegistry`)**: Committed settings immediately reapply item valuation overrides, saturation groups and caps, presets and debug logging, and refresh active trader sessions and connected clients.

## Changed

- **Vanilla interface (`SystemUI`)**: The trader directory and settings dialog now share the same vanilla styling without requiring a separate UI mod.
- **Trade diagnostics (`EnableDebugLogging`)**: Debug messages now go to the game logs instead of appearing in player chat.
