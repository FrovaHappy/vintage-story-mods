# Unreleased

## Added

<!-- change: SQ-001; action: add; summary: Interaction indicator: See the current action, progress and off-hand temporal gear warnings. -->
- **Interaction indicator:** A monochrome knife, action name and optional progress bar appear above the animated torso without a background. Holding the knife with an off-hand temporal gear shows a warning below the crosshair, even without a target.

<!-- change: SQ-002; action: add; summary: Item Activity: Keep transfer history even with notifications hidden and group bursts on screen. -->
- **Item Activity**: Hide on-screen notifications while keeping history enabled. Each confirmed transfer gets its own history row. Notifications group bursts and wait for a free slot before their display timer starts. Unknown possession totals are omitted.
<!-- change: SQ-003; action: add; summary: Rapid pickups: Nearby items count when inventory gains confirm the transfer. -->
- **Rapid pickups**: In single-player and multiplayer, count nearby tracked items reported as out of range when a matching inventory gain remains after other transfers and no other player is nearby.
<!-- change: SQ-004; action: add; summary: Troughs and bloomeries: Track deposits even when stack attributes differ. -->
- **Troughs and bloomeries**: Match feed accepted by vanilla troughs even when the stored stack has different attributes. Track cursor quantity changes during container deposits, including creative-mode clicks.
<!-- change: SQ-005; action: add; summary: Item Activity: Track transfers across multiple open containers and ground storage. -->
- **Item Activity containers**: Record matching player and block inventory changes during direct interactions with troughs, bloomeries, crates and ground storage. Track multiple open inventories and exclude temporary Comerciantes slots and the bloomery result preview.

<!-- change: SQ-006; action: add; summary: Settings: Review or discard pending edits, check permissions and manage inherited values. -->
- **Settings review (`Settings`)**: Track unsaved changes by section, discard edits, check server permissions and choose whether to inherit or promote single-player values.
<!-- change: SQ-007; action: add; summary: Settings: Hover for help and see which values are global, customized or unsaved. -->
- **Settings (`Settings`)**: Hover over a name for help. A gold globe indicates a global match, gold ≈ marks a non-default value, and a dot marks unsaved changes. In single-player, click a section globe to link the entire group to global values on save.

<!-- change: SQ-008; action: add; summary: Alloy Calculator: Preview slot requirements and prevent deposits that exceed capacity. -->
- **Crucible capacity preview (`Alloy Calculator`)**: The calculator shows how many slots a batch needs at current stack limits and blocks metal and combined deposits if the full batch won't fit.
<!-- change: SQ-009; action: add; summary: Server admins can enable diagnostics independently of player logging. -->
- **Server diagnostics (`EnableServerDebugLogging`)**: Server admins can enable server logs independently of each player's client debug setting.
<!-- change: SQ-010; action: add; summary: Bloomery: Load compatible ores and mixed fuels in a dedicated menu with a result preview. -->
- **Bloomery preparation menu**: Right-clicking a bloomery now opens a dialog with real inventory slots: three ore tiles and one or two fuel tiles that support vanilla drag-and-drop and mouse clicks (click with an empty cursor does nothing, clicking a filled tile takes the stack, clicking with a cursor stack adds it). A non-interactive preview shows the expected smelted result and a message appears when the bloomery is ready to ignite. Fuel keeps the shared vanilla capacity of `6 × multiplier` and can be loaded before ore. All three ore tiles accept equivalent materials that yield the same result with the same ratio (for example quartz and clear quartz, or different rocks/grades of the same ore) and share the total ore capacity, but each tile keeps its own type and amount: closing the menu never merges them. Different equivalent stacks are only combined when combustion finishes, and reopening the menu while burning shows the original stacks intact. Non-equivalent ore is rejected inside the menu. Mixed fuel (enabled by default) adds a second fuel slot and a fourth internal block slot so different fuel types can be combined. The player inventory opens alongside for dragging, and server-side sessions drain back into the block on close, disconnect or world save.
<!-- change: SQ-011; action: add; summary: Bloomery: Servers can enable progress checks, early extinguishing and faster ignition. -->
- **Bloomery advanced options**: New server settings add read-only access to the bloomery menu while burning (`BloomeryAllowMenuWhileBurning`, off by default) with live combustion progress, an early `Extinguish` action (`BloomeryAllowEarlyExtinguish`, off by default) that stops burning and keeps ore and fuel in the block, and faster ignition (`BloomeryFastIgnition`, off by default) that lowers the hold threshold from 4 s to 1 s. Finished output still blocks the menu, and vanilla behaviour is untouched when these options are off.

<!-- change: SQ-012; action: add; summary: Open client and server settings with Ctrl+Alt+O, with world-specific overrides and admin controls. -->
- **Shared settings module and vanilla-styled settings dialog (`SeraphQoLSettingsProvider`, `GuiDialogSettings`)**: Settings now open with `Ctrl+Alt+O` in a SystemUI-based dialog grouped by client and server sub-tabs, with per-setting help, individual reset, `Reset All`, `Save`, discard confirmation and a globe button that promotes a single-player world override into the global config. Multiplayer server rules remain admin-only and are stored per world, while client preferences stay isolated per server/world.
<!-- change: SQ-013; action: add; summary: Client and server settings migrate automatically into separate files. -->
- **Split configuration files and legacy migration (`seraphqol.json`, `seraphqol-server.json`)**: Client preferences and server rules are saved separately via the shared settings library, which preserves unknown JSON keys, validates incoming values and automatically migrates the previous combined configuration without data loss.
<!-- change: SQ-014; action: add; summary: Settings take effect immediately and server rules sync to connected players. -->
- **Live policy updates without restart (`SharedPolicy`, `SeraphQoLSettingsProvider`)**: Saving settings now applies valid changes immediately to fauna, stack sizes, backpacks, AutoLoot, compass, item activity and related services, and synchronizes server policy to connected clients.
<!-- change: SQ-015; action: add; summary: Favorites and slot locks persist per player on the server and migrate automatically. -->
- **Per-player favorites and locked slots (`PlayerStateService`, `PlayerStateRegistry`)**: Favorites and slot locks are now owned and persisted by the server, synchronized per player through versioned snapshots, and survive reconnects. Existing local locks are migrated once.

## Changed

<!-- change: SQ-016; action: add; summary: Settings now group 21 sections under ten topics. -->
- **Settings navigation (`Ctrl+Alt+O`)**: The sidebar now groups 21 sections under ten topics with shorter, unnumbered headings.

<!-- change: SQ-017; action: add; summary: Settings, HUD, inventory controls and radial menus share a vanilla-style interface. -->
- **Vanilla interface (`SystemUI`)**: Settings, inventory controls, radial menus and HUD indicators share a consistent visual theme without requiring a separate UI mod.
<!-- change: SQ-018; action: add; summary: Client and server diagnostics go to separate logs instead of chat. -->
- **Debug output (`ModDebug`)**: Client and server diagnostics now go to their respective debug logs without cluttering chat.

## Fixed

<!-- change: SQ-019; action: fix; summary: Failed settings updates restore previous values before applying inventory changes. -->
- **Settings recovery (`SeraphSettingLib`)**: Modules validate their own changes. A failed update restores started modules in reverse order. Backpack overflow drops only after the server confirms the save.

<!-- change: SQ-020; action: fix; summary: Stack presets preserve larger limits and report blocked reductions. -->
- **Stack presets (`StackSizeAssetsService`)**: Applying an expansion preset preserves larger base limits and external increases. The server logs the first item blocking a live reduction.

<!-- change: SQ-021; action: fix; summary: Smaller backpacks safely return overflow after saving. -->
- **Backpack resizing (`BackpackAssetsService`)**: Save smaller bags alongside other world settings. After saving, items from removed slots drop at the player's feet with a chat notice. Bags retain overflow until a drop location is available.
<!-- change: SQ-022; action: fix; summary: Single-player bag capacities and live settings now recover after failed refreshes. -->
- **Live settings (`SeraphSettingLib`)**: Single-player clients now receive exact bag capacities from the integrated server. Failed policy refreshes can retry the same revision. Fixed markup errors in animal settings help.

<!-- change: SQ-023; action: fix; summary: AutoLoot and other rules use confirmed world settings in single-player and multiplayer. -->
- **Live world settings (`SeraphSettingLib`)**: AutoLoot and other server rules now use the confirmed world settings in single-player and multiplayer. Multiplayer rows show pending values and rule sources on hover.
<!-- change: SQ-024; action: fix; summary: Lowering stack limits checks inventories, cursors and open containers. -->
- **Stack reductions (`StackSizeAssetsService`)**: Check actual amounts in online players' inventories, cursors and open containers before lowering limits. Closed storage is left untouched.

<!-- change: SQ-034; action: fix -->
- **AutoLoot**: Restore compatibility with Vintage Story 1.22.0 while checking carcass reach on the server.
<!-- change: SQ-025; action: fix; summary: AutoLoot preserves manual carcass access and handles partial transfers. Update client and server. -->
- **Carcass access (`AutoLoot V2`)**: Keep vanilla inventory registration and delay only the dialog. Match each request to a server opening, report partial transfers and ignore stale replies when displaying leftovers. Interact again or wait 1.5 seconds for manual access. Update both client and server.
<!-- change: SQ-026; action: fix; summary: Single-player settings start without a multiplayer sync channel. -->
- **Single-player startup (`SeraphSettingLib`)**: Keep settings local in single-player and register the sync channel only in multiplayer.

<!-- change: SQ-027; action: fix; summary: Interrupted slot lock imports resume safely on reconnect. -->
- **Legacy slot locks (`Locked Slots`)**: Interrupted imports resume on reconnect, preserving existing server locks and waiting for confirmation before clearing local data.

<!-- change: SQ-028; action: fix; summary: Crucible deposits use all four slots and return excess materials. -->
- **Crucible deposits (`Alloy Calculator`)**: Large batches now split across all four slots as needed, and excess or replaced materials return to your inventory or drop at the firepit if they do not fit (reported by the user in-game).
<!-- change: SQ-029; action: fix; summary: Inventory actions skip restricted modded bag slots when compatibility settings are unavailable. -->
- **Modded bag slots (`SlotProtectionPolicy`)**: Inventory actions now skip restricted bag slots safely when their compatibility settings cannot be read.
<!-- change: SQ-030; action: fix; summary: Item Activity avoids phantom transfers and keeps separate pickup records. -->
- **Fixed item activity history and notifications**: The item tracker was rebuilt on canonical transfer events. Opening creative or a vendor no longer creates phantom pickups/drops, backpack content rewrites no longer appear as remove/add pairs, and repeated pickups keep separate ledger entries with correct possession totals instead of being merged.
<!-- change: SQ-031; action: fix; summary: Expired item records are removed while preserving accurate totals. -->
- **Item activity records now expire completely**: Records older than the configured notification display duration are fully deleted from history instead of lingering until the history capacity is reached. Repeated transfers of the same item restart the accumulated group's lifetime and expire together, and their possession totals are folded into the baseline so remaining totals stay correct — including after moving items through secondary hotbar slots (XLevel/xSkills).
<!-- change: SQ-032; action: fix; summary: Rapid ground pickups now count the full quantity without duplicate drops. -->
- **Fixed ground pickups collected between inventory scans**: Picking up several ground items in quick succession now sums their full quantity instead of counting only one, because per-entity world legs and aggregated inventory gains are now matched as a group within the same flush, with no retention delay. Drops also no longer leave a shadow inventory leg that blocks the following pickup of the same item from being recorded and shown. Ground pickups are additionally captured from the world-despawn event itself, so inventory gains synchronized without a readable slot notification are no longer missed. All legs produced during a frame are reconciled in a single flush at frame end, so world and inventory counterparts generated by different subsystems still pair.
<!-- change: SQ-033; action: fix; summary: Item notifications now react immediately to inventory changes. -->
- **Item activity now reacts instantly to changes**: Inventory changes are processed from the changed slot instead of periodic inventory scans, events are emitted as soon as their transfer pair completes, and the overlay shapes notifications directly from those events — so mass pickups show up immediately instead of being delayed or missed. The tracker and overlay now act purely as observers of game events: no per-tick inventory analysis and no periodic idle logging. Notification totals and grouping are computed by the tracker as events are recorded, so the overlay only formats ready notifications and their sums stay correct in bursts.
