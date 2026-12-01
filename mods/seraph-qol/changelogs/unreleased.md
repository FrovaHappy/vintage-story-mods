# Unreleased

### Added
- **Item Activity Notifier & History (`ItemActivityMonitor`, `ItemActivityOverlayRenderer`, `GuiDialogItemActivityHistory`)**: Floating on-screen HUD notifications for picked up and dropped items with a scrollable history dialog (Ctrl+H), debounce reconciliation, and full ConfigLib integration.
- **Diagnostics & Debug Logging Framework (`ModDebug`)**: Reusable, isolated debugging system with in-game chat broadcasts (`[SeraphQoL Debug]`), client logger synchronization, and dynamic ConfigLib runtime toggle. Now lives in the shared `modules/utils/src/Debug/ModDebug.cs` and is compiled per-mod with independent state.
- **Item Activity diagnostic records (`ItemActivityLogFormatter`)**: Structured scan, delta, history, overlay-cache and performance logs with throttled summaries and no repeated scan/render chat echo.
- **UI dependency removed (`seraphui`)**: The `Seraph UI` library is no longer a runtime dependency. All UI components (`SystemUITheme`, `UiDialogBase`, `UiComposerExtensions`, etc.) are now compiled directly into `Seraph QoL` from the shared `modules/ui` source module.

### Changed
- **Item Activity controls (`SeraphQoLClientConfig`)**: Added configurable card count, screen offsets and scan interval; the master switch now controls monitoring, history and overlay together while container transfers remain automatically tracked.
- **Legacy `seraphui` warning (`LegacyModGuard`)**: A console warning now reminds players to remove the obsolete `seraphui` mod when it is still installed.

### Fixed
- **Backpack capacity synchronization (`BackpackAssetsService`)**: Share original slot counts across client and server instances so the 2x preset cannot double-apply and create ghost slots.
- **Inventory cursor false positives (`ItemActivityReconciler`)**: Neutralized false pickup and drop notifications when lifting, moving, splitting, or swapping items inside player inventory.
- **HUD notification rendering (`ItemActivityOverlayRenderer`)**: Transitioned overlay to an `IRenderer` (`EnumRenderStage.Ortho`) with premultiplied alpha texture caching to ensure continuous rendering independent of `GuiDialog` open lifecycle.
- **Variant item names and icons in activity history (`ItemIdentity`, `ItemStackResolver`)**: Lanterns and other attribute-based variants now preserve non-transient stack attributes so their real display name and icon render instead of collapsing into a generic block/item.
