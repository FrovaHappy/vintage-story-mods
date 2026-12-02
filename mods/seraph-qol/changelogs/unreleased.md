# Unreleased

### Added
- **Server AutoLoot (`ServerAutoLootService`, `AutoLootPlanner`)**: Opt-in, server-authoritative looting of harvestable carcasses into backpack and hotbar, with maximum distance, optional sneak requirement, player-corpse protection, wildcard blacklist, and locked-slot awareness. Disabled automatically when `autolootreforged` is enabled.
- **Beehive HUD (`BeehiveAlertRenderer`, `BeehiveAlertPlanner`, `BeehiveHudAnimator`)**: Silent top-center blue bee icon with a transparent fade, a filled pulse circle that expands from the center and becomes fully transparent at full scale, a smooth continuous animation, a fixed shadowed distance number disabled by default, and configurable radius, vertical range, icon size (20 px default), distance font size and auto-hide delay. Disabled automatically when `buzzwords` is enabled.
- **Loot profile presets (`LootProfileService`, `LootProfilePlanner`, `LootProfileLoader`)**: Disabled-by-default, data-driven harvest presets with entity/tier wildcard matching: `betterloot-inspired` (balanced), `low-tier-resources` (surface/normal only) and `high-tier-resources` (high tiers with metals and gems). Skips missing items and duplicates, resolves unqualified codes to `game:`, and is skipped when `betterloot` is enabled.
- **Item Activity Notifier & History (`ItemActivityMonitor`, `ItemActivityOverlayRenderer`, `GuiDialogItemActivityHistory`)**: Floating on-screen HUD notifications for picked up and dropped items with a scrollable history dialog (Ctrl+H), debounce reconciliation, and full ConfigLib integration.
- **Diagnostics & Debug Logging Framework (`ModDebug`)**: Reusable, isolated debugging system with in-game chat broadcasts (`[SeraphQoL Debug]`), client logger synchronization, and dynamic ConfigLib runtime toggle. Now lives in the shared `modules/utils/src/Debug/ModDebug.cs` and is compiled per-mod with independent state.
- **Item Activity diagnostic records (`ItemActivityLogFormatter`)**: Structured scan, delta, history, overlay-cache and performance logs with throttled summaries and no repeated scan/render chat echo.
- **UI dependency removed (`seraphui`)**: The `Seraph UI` library is no longer a runtime dependency. All UI components (`SystemUITheme`, `UiDialogBase`, `UiComposerExtensions`, etc.) are now compiled directly into `Seraph QoL` from the shared `modules/ui` source module.

### Changed
- **Loot and accessibility settings (`SeraphQoLServerConfig`, `SeraphQoLClientConfig`, `EffectiveServerPolicy`, `ServerPolicySyncPacket`)**: Added AutoLoot and loot-profile server settings plus beehive HUD client settings, with live policy synchronization and ConfigLib entries in all supported languages.
- **Beehive HUD placement (`BeehiveAlertRenderer`, `SeraphQoLClientConfig`)**: Replaced the configurable corner card with a fixed top-center blue bee; removed color and opacity settings in favor of a configurable icon size (20 px default), and anchored the distance number independently from the pulse.
- **Item Activity controls (`SeraphQoLClientConfig`)**: Added configurable card count, screen offsets and scan interval; the master switch now controls monitoring, history and overlay together while container transfers remain automatically tracked.
- **Legacy `seraphui` warning (`LegacyModGuard`)**: A console warning now reminds players to remove the obsolete `seraphui` mod when it is still installed.

### Fixed
- **Beehive HUD animation (`BeehiveHudAnimator`)**: The pulse now accumulates its phase continuously, so movement and distance changes never restart or freeze the animation; the proximity period is also faster.
- **AutoLoot carcass dialog (`AutoLootCompletedPacket`, `SeraphQoLModSystem`)**: The harvest contents dialog now closes automatically when AutoLoot empties the carcass; it stays open when loot remains.
- **Backpack capacity synchronization (`BackpackAssetsService`)**: Share original slot counts across client and server instances so the 2x preset cannot double-apply and create ghost slots.
- **Inventory cursor false positives (`ItemActivityReconciler`)**: Neutralized false pickup and drop notifications when lifting, moving, splitting, or swapping items inside player inventory.
- **HUD notification rendering (`ItemActivityOverlayRenderer`)**: Transitioned overlay to an `IRenderer` (`EnumRenderStage.Ortho`) with premultiplied alpha texture caching to ensure continuous rendering independent of `GuiDialog` open lifecycle.
- **Variant item names and icons in activity history (`ItemIdentity`, `ItemStackResolver`)**: Lanterns and other attribute-based variants now preserve non-transient stack attributes so their real display name and icon render instead of collapsing into a generic block/item.

### Security
- **Alloy automation validation (`ServerInventoryExecutor`, `AlloyInteractionGuard`)**: Alloy scan and deposit requests now require the server inventory policy, an existing firepit, interaction distance, an open firepit session, bounded metal/fuel lists and per-player throttling.
- **Client inventory metadata limits (`FavoritesManager`, `LockedSlotsService`, `ClientInputLimits`)**: Favorite item codes and locked-slot packets are validated and capped to prevent unbounded persisted or in-memory player data.
- **Inventory request validation (`ServerInventoryExecutor`, `ServerRequestLimits`)**: Sort and quick-store only accept player-owned or currently opened nearby inventories; handbook fill caps candidates and ingredient hints and throttles expensive scans.
- **External data robustness (`LootProfileLoader`, `ConfigValueParser`)**: Malformed loot profiles are ignored safely, and numeric config parsing clamps overflow and rejects NaN/Infinity.
