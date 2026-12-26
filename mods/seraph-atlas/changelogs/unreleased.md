# Unreleased

- The mod selector identifies the Settings host and version. Search results render above icons and scrollbars.

- Add local favorites, basic and advanced views and client settings import/export with JSON preview and undo.

- Review changes now groups pending edits in a collapsible tree with saved and proposed values side by side.

- Fixed a crash when moving the pointer in Review changes.

- Settings tooltips highlight property names, active values and pending changes.

- Review pending Atlas settings by section, revert individual options and undo or redo edits before saving. Shared Settings also supports contextual examples and prerequisites for compatible mods.

- **Interface icons**: the prospecting legend, navigation arrows, color previews, pending changes and save confirmation use graphics independent of font coverage.

- When Atlas hosts Settings, compatible mods can open a JSON editor with larger text, syntax highlighting and a TypeScript reference. Hover over a key to see help and highlight its declaration.
- Search Atlas settings by name, help, category or JSON key and jump to a result without losing draft edits.

## Changed

- Shared Settings translations control pending counts, emphasis and save icon placement.

<!-- change: SA-042; action: change; summary: Use the game's spiral waypoint icon for translocators. -->
- **Translocators** now use the spiral waypoint icon with your marker size, outline width and opacity.

<!-- change: SA-038; action: add; summary: Remember surveyed chunk visibility and opacity across sessions. -->
- **Surveyed chunks (`Prospecting`)**: Atlas remembers whether to show chunk borders and fills and restores the selected opacity when you return.

<!-- change: SA-037; action: fix; summary: Render sharper waypoints with adjustable outlines. -->
- **Waypoints**: Atlas draws higher-resolution icons and replaces the offset shadow with a black or white outline that scales with the icon on hover. Adjust its width (0–4 px) and opacity in Waypoints.

<!-- change: SA-036; action: fix; summary: Trace waypoint silhouettes without a dark disc. -->
- **Waypoint contrast**: The outline follows the icon shape, leaving the surrounding terrain visible.

<!-- change: SA-035; action: fix; summary: Show native switches for ore selection. -->
- **Map readability**: Click a mineral row to check its switch, or click it again to show all ores.

<!-- change: SA-034; action: fix; summary: Match surveyed chunk fills and borders to marker colors. -->
- **Map contrast**: Surveyed chunks now use the reading’s color for both fill and border. Map controls draw above markers, with an opaque prospecting panel and a visible opacity percentage.

<!-- change: SA-033; action: add; summary: Filter prospecting readings and display surveyed chunks with optional ProspectTogether data. -->
- **Prospecting**: Open the dots beside Prospecting in Layers to search ores, adjust chunk opacity and read densities in ‰. Optionally include visible ProspectTogether chunks without changing sharing preferences.

<!-- change: SA-032; action: remove; summary: Remove the three numbered waypoint profiles and hotkeys. -->
- **Travel settings**: Only raft and sailboat profiles remain. Use B and the game's saved suggestions for custom places. Existing waypoints are unchanged.

<!-- change: SA-031; action: add; summary: Show family names and color previews, support custom marker rules and add places with B. -->
- **Waypoint names**: Grass cover and tree parts no longer change the name. Settings shows the automatic name or “By variety” and a swatch of the effective color.
- **Custom places**: Press B without a matching target to open a new waypoint at your position. Save to create it or cancel to discard it.
- **Mod support**: Add custom block and entity rules in `ModConfig/seraphatlas-markers.json` on the client.

<!-- change: SA-030; action: add; summary: Add shared waypoint styles and a mark-and-edit shortcut. -->
- **Waypoint groups**: Choose a shared icon or color for any of seven groups. Use `*` to restore individual choices. All 45 profiles have default icons, including trader professions and 12 fruit tree varieties. Hover over an option for help. The icon picker floats over Settings.
- **Mark and edit**: Press B while looking at a supported target to mark it and open the editor. A matching nearby marker opens directly. Editing the nearest waypoint now keeps the Atlas picker active.

<!-- change: SA-029; action: add; summary: Match the settings grid to the Atlas waypoint picker. -->
- **Icon dialog**: Settings now uses the same category strip, centered page controls and gold selection border as the map. The dialog shrinks on shorter pages.

<!-- change: SA-028; action: add; summary: Organize automatic marker settings into cards with an icon grid. -->
- **Automatic markers**: Configure each profile in a two-column card. Choose an icon by category, search by ID or enter a custom code. Use Default to restore automatic selection.

<!-- change: SA-025; action: add; summary: Center icon pagination beneath waypoint categories. -->
- **Waypoint picker**: Page arrows and the page number now sit between the category strip and the icons. Single-page categories show a divider.

<!-- change: SA-023; action: add; summary: Compact waypoint categories and adapt icon contrast. -->
- **Waypoint icons**: Switch groups using a single row of symbols. Dark markers get a white backing and light markers get a black backing.

- Test waypoint selection across zoom levels and compare partial and full redraws at tile boundaries.

- Allow the shared debug client profile for singleplayer Atlas sessions.

## Fixed

<!-- change: SA-040; action: fix; summary: Correct the reversed player arrow. -->
- **Direction (`Player`)**: Fixed the arrow pointing 180° away from the player's heading on both maps.

<!-- change: SA-027; action: add; summary: Keep white waypoint outlines clear. -->
- **Waypoint contrast**: Hide the game's offset black shadow when Atlas draws a white background behind a dark icon.

<!-- change: SA-026; action: add; summary: Align waypoint outlines and remove redundant picker entries. -->
- **Waypoints**: Match the native icon center and zoom scaling. Hide six repeated symbols and the malformed resin icon while keeping saved marker IDs available.

<!-- change: SA-022; action: add; summary: Discard unsaved marker changes and align waypoint controls. -->
- **Edit waypoint**: Closing without saving discards the draft icon and color. Pick a group directly in the two-column grid. The Presets and Mix tabs share the top color section, so icons remain available while mixing.

<!-- change: SA-016; action: add; summary: Show terrain before saving and follow world save notifications. -->
- **Minimap and world map**: Atlas checks for missing height maps while you move, without the three-second delay before the first retry. New terrain appears from memory. Atlas saves changes on the standard world save notification and when leaving the world. Servers that suppress this notification defer saving until exit.

<!-- change: SA-015; action: add; summary: Reuse recent terrain during filter changes and simplify weather overlays. -->
- **World map (`Layers`)**: After a report of slow loading in single-player, Atlas reuses recent terrain when switching filters or zoom. Temperature and wind now draw one pixel per chunk. Removed the snow, exposed rock and elevation selectors.

<!-- change: SA-013; action: add; summary: Keep the Layers heading inside the panel and improve map contrast. -->
- **World map (`Layers`)**: Added a solid header, deposit color samples and a darker search field. Coordinates have a stronger outline, and the map leaves more room above the hotbar.

<!-- change: SA-011; action: add; summary: Fix toolbar crashes when opening the full map. -->
- **Navigation (`World map`)**: Fixed two crashes when opening the map with M, reported in single-player and multiplayer. The toolbar now uses an unshaded background and draws while the GUI shader is active.

<!-- change: SA-010; action: add; summary: Defer navigation setup until the full map opens. -->
- **Navigation (`World map`)**: After a reported fatal error on entry, Atlas skips toolbar setup during minimap initialization and logs toolbar composition errors.

<!-- change: SA-008; action: add; summary: Enable the local multiplayer diagnostic profile. -->
- **Local multiplayer (`World map`)**: Fixed the Debug launcher leaving Atlas terrain inactive on the local test server (reported by the multiplayer tester). Atlas asks before importing the player's map and checks server permissions on reconnect.

<!-- change: SA-006; action: add; summary: Recover interrupted migration consent. -->
- **Map migration (`Storage`)**: An interrupted consent request that left an empty folder can be confirmed again. Atlas keeps the vanilla map in use if pending and active imports conflict.

<!-- change: SA-005; action: add; summary: Retry interrupted terrain saves on exit. -->
- **Map saving (`Storage`)**: Atlas retries an interrupted terrain save once on exit and logs how many snapshots remain unsaved if the error persists.

<!-- change: SA-004; action: add; summary: Shorten SQLite paths for migrated maps. -->
- **Map migration (`Storage`)**: New imports use a shorter database name to avoid Windows path limits in benchmark folders. Existing imports retain their original filenames.

## Added

<!-- change: SA-041; action: add; summary: Map discovered static translocators and their connections. -->
- **Translocators**: Look at a static translocator or stand on it to mark it in amber. Once you discover both ends of a confirmed route, Atlas connects them in turquoise. Hover over an endpoint for its height and destination coordinates.

<!-- change: SA-039; action: add; summary: Customize the local player indicator on both maps. -->
- **Player indicator (`Player`)**: Choose the classic shape or a directional arrow, adjust size, color and outline width, and optionally keep your indicator visible at the map edge.

<!-- change: SA-024; action: add; summary: Include the waypoint SVG collection in both builds. -->
- **Waypoint library**: Added 204 SVGs from Waypoints NextGen 2.1.2 by iSanax alongside the eight Atlas icons. Existing waypoint IDs are preserved.

<!-- change: SA-021; action: add; summary: Browse waypoint icons and mix colors in native dialogs. -->
- **Waypoint dialogs**: Browse registered icons by category, preview your marker and mix HSV colors. Keep up to six colors until you leave the world. Atlas uses cached dark outlines on the map and minimap. More Waypoint Icons and Waypoints NextGen keep their own pickers.

<!-- change: SA-020; action: add; summary: Add resource presets, native waypoint backgrounds and local world overrides. -->
- **Waypoints (Debug)**: Configure profiles for plants, minerals, traders and boats. Mark a target or open the nearest waypoint for editing with assignable keys. Adjust the dark background behind icons and choose from eight new icons. Single-player settings can now inherit global values or vary by world.

<!-- change: SA-019; action: add; summary: Add optional automatic waypoints, icon scaling and mod compatibility. -->
- **Waypoints (Debug)**: Adjust icon size and dialog placement under Client → Waypoints. Enable automatic waypoints to mark selected resources and traders when sneaking or right-clicking. Atlas uses registered icons and yields overlapping controls to Auto Map Markers, More Waypoint Icons and Alternative Map Icon Renderer Continued.

<!-- change: SA-018; action: add; summary: Keep vanilla waypoint handling and position its dialogs near the cursor. -->
- **World map (Debug)**: The game's waypoint dialogs open beside the cursor when space allows. Vanilla handles selection, icon rendering and all waypoint actions.

<!-- change: SA-014; action: add; summary: Add sepia and local data overlays to the Layers grid. -->
- **World map (`Layers`)**: Combine sepia with temperature or wind near your player. Hover to read values. New terrain observations soften fruit tree foliage and blend peat and terra preta into nearby soil colors.

<!-- change: SA-012; action: add; summary: Move world map controls onto the map. -->
- **Navigation (`World map`)**: Replaced the side tabs and prospecting window with a Layers button. Adjust clay, peat and deposit opacity there. Search at the top, use the pin and zoom buttons on the right and read the scale and coordinates along the bottom. The mineral filter is unavailable in this preview.

<!-- change: SA-009; action: add; summary: Navigate the diagnostic map by waypoint or coordinates. -->
- **Navigation (`World map`)**: Find visible waypoint names or enter relative X, Z coordinates. Repeat a search to cycle through matches, center on your player or zoom around the map center.

<!-- change: SA-007; action: add; summary: Confirm a return to vanilla in isolated trials. -->
- **Map migration (`Storage`)**: In isolated single-player trials, `.atlasreturn` schedules a confirmed return to the original map on the next visit. Atlas keeps later exploration in an archive and retries interrupted restores without overwriting external changes.

- **Benchmarks**: Recorded a vanilla baseline and verified lossless LZ4 import across 4,849 map chunks.
- **Storage**: New maps and imports use lossless LZ4 by default. Existing databases retain their original format.
- **Client diagnostics**: Toggle logging in the shared Ctrl+Alt+O settings dialog. Development profiles force logging on without enabling terrain outside the diagnostic profile.

<!-- change: SA-001; action: add; summary: Local terrain rendering preview. -->
- **Terrain preview (`World map`)**: A local diagnostic build can display terrain with relief and highlight visible clay and peat deposits.
- **Terrain recovery (diagnostic build)**: Atlas checks empty and damaged map records in the background and rebuilds them when terrain is available locally. Grouped reads and refreshed mipmaps improve zoomed-out terrain display.
- **Partial terrain capture**: Atlas accepts chunks with at least 90% valid pixels and displays unresolved pixels in dark gray. Lower coverage preserves the previous map. Once heights are available, each loaded chunk gets up to five attempts, with delays of 3, 6, 12 and 24 seconds.
- **Map zoom**: Returning to a previous zoom level reuses recent terrain textures and skips repeated reads of empty areas. All scales share the same 128-page limit.
- **First overview**: The startup integrity check prepares nearby explored terrain for the first zoomed-out view. Diagnostic logs report page buffer sizes separately from process memory.
- **Storage trial**: The isolated single-player diagnostic profile can load separate lossless PNG and LZ4 databases for comparison with uncompressed terrain. Changes during each trial stay in that copy.
