# Unreleased

- Settings 1.8.1 supports nested styles in translations. Save confirmations and pending counts follow localized word order. Global previews keep values literal.

- Show the active Settings version and host mod in the selector. Render search results above icons and scrollbars.

- Settings 1.8.0: add local favorites, basic and advanced views and clipboard JSON import/export by mod and authority. Review imports before applying them as one undoable draft edit.
- Add an opt-in item and block picker to JSON maps and grouped lists, with held items and local prefix previews.

- Review changes now groups pending settings in a collapsible tree with configured and pending values side by side. JSON paths appear under their setting.

- Fixed a crash when moving the pointer over Review changes. Row tooltips now use the bounds of the rendered text.

- Disabled settings retain their controls. Click a blocked label to find its prerequisite. Rich tooltips distinguish requirements, property names and values.

- Settings 1.7.0: providers can declare a boolean prerequisite, units, application timing and a numeric example. Help follows draft values and links blocked fields to their prerequisite.
- Review pending edits by section and JSON path, jump to a field or revert it. Undo and redo track up to 64 actions within an estimated 4 MiB per history. The JSON editor keeps separate history until Apply.

- Fixed JSON wrapping before layout. The editor uses larger text, line numbers, live syntax colors, short inline arrays and a `{ }` formatting button.

- **1.6.0: JSON editor.** Providers can describe complex settings with `SettingDescriptor.Editor`. Hover over a JSON key to highlight its TypeScript declaration. Both panes show localized help and limits in tooltips. Settings validates a private copy and previews provider adjustments before applying to the draft. Clients without permission and fields without compatible metadata get a read-only view. Server commits check declared schemas before conversion.

- **Inline icons (`SystemUI`)**: rich text supports named icons, SVGs, items and blocks. Pending markers, color previews, navigation arrows and the saved checkmark use graphics independent of font coverage.

- **1.5.0: Settings search.** Type at least two characters to open a dropdown over the current settings. Each result shows the setting and its location. Use the wheel or arrow keys to navigate, Tab to cycle filters and Enter to open a setting. Clear filters to return to the original position.

- **1.4.2: Automatic values.** Providers can show localized hints and color swatches that reflect a shared override while editing a draft.

- **1.4.1: Floating icon picker.** The settings card stays visible behind the picker. Closing it restores focus to Settings. Applying a choice updates the draft.

- **Icon grid dialog:** The reusable picker sizes itself to the visible rows. Its grid, search controls and draft confirmation are independent of the settings card layout.

- **1.4.0: Settings cards and icon grids.** Providers can group adjacent controls with `CardRow` and attach a searchable, paginated `Grid` to string settings. Matching `GridKey` values share one catalog per panel composition. Other fields keep their existing layout.

- **1.3.0: Local world overrides.** Client-only providers can opt into single-player inheritance and global promotion with `LocalWorldOverrides`. Overrides use the local client file, separate from multiplayer settings and the savegame.

- **1.2.2: Client-only providers** can save local preferences without a server replica, including when another mod hosts the dialog. Single-player uses global client settings; multiplayer preferences remain isolated per world.

- **Shared settings module (`modules/setting`, `Setting.props`)**: Integrated by source into each consumer mod, providing schema-driven typed settings descriptors, modular primitives and codecs, versioned provider handshake, normalization hooks, unknown-key preservation and legacy combined-file migration for both supported mods.
- **Layered persistence and multiplayer authority (`SettingManager`, `VsSettingsStorage`, `SettingModuleRuntime`)**: Single-player uses defaults, global `ModConfig` JSON and sparse save-game world overrides with atomic global promotion; multiplayer keeps server rules canonical in save-game storage with monotonic versioned snapshots and `Privilege.controlserver` admin checks, while client preferences stay isolated per server/world.
- **Vanilla-styled SystemUI settings dialog (`GuiDialogSettings`)**: Shared interface built on `SystemUI` (`UiDialogBase`), with centered mod selection cards with aspect-ratio-preserving logos, grouped sub-tabs in a sidebar, scrollable bordered sections, localizable help tooltips, boolean/enum/range/text controls, codec-only complex rows, per-setting reset, globe promotion indicator, `Reset All`, `Save`, read-only indicators and discard confirmation, localized in `en`, `es-es`, `es-419` and `ru`.
- **Dominant-version runtime hub (`SettingModuleHub`, `RemoteProviderAdapter`, `SettingModuleRuntime`)**: Each mod compiles its copy of the module and registers it; the highest implementation version per API side (then highest mod version) becomes the single host for dialog, network and persistence while lower-version copies expose providers through a JSON bridge and receive forwarded commit events. No separate `seraphsettinglib` mod or external UI mod dependency is required. The previous external config UI integration and its patch assets were removed in favor of the shared JSON-backed settings flow.
