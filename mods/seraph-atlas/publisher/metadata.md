# Seraph Atlas · Development preview

Automatic names identify resource families. Settings previews fixed names and effective colors. B opens a new waypoint at the player's position if no target matches. Client JSON rules support additional blocks and entities. See [marker rules](../docs/markers.md).

The compact settings picker shares the map's category strip, centered pagination and gold selection border. Short pages use less vertical space.

Seven groups share optional icon and color overrides. Reset either to `*` to restore individual choices. The picker floats above the settings cards. B marks a supported target and opens the native editor after synchronization.

The page indicator is centered below the category strip. Single-page groups have a divider in the same space.
The picker hides six duplicate symbols and the old resin drop. Their IDs remain available for saved markers.
Atlas suppresses the native shadow only when drawing a white background. Set background opacity to zero to keep native shadows on all markers.

Diagnostic waypoint preview: one row of category symbols, up to 24 icons per page, Presets and Mix tabs, six session colors and automatic black or white outlines. Edits use a draft until the native Save action. Visual checks in single-player and multiplayer are pending.

Before publication, verify redistribution rights for the 204 SVGs from Waypoints NextGen 2.1.2 by iSanax. Both builds include them. See `WAYPOINT-ICONS.txt` for provenance.

Layers has three icons: sepia, temperature and wind. Combine sepia with either weather overlay. Readings cover up to 16 × 16 loaded chunks around the player and use chunk centers. Atlas reuses recent terrain when changing filters or zoom. New foliage and soil colors require fresh observations. In-game verification of the revised controls is pending.

Client-side prototype for Vintage Story 1.22.7. Shared settings and diagnostics are bundled. Terrain replacement requires a diagnostic profile. Existing maps retain their format.

The local multiplayer Debug profile targets 127.0.0.1:42421. Consent, import and terrain activation were verified on reconnect. Restricted permissions, multiple profiles and marker synchronization still need in-game testing.

Debug waypoints: vanilla selection and synchronization, optional dialog positioning, adjustable icon backgrounds, eight original symbols and 45 marker profiles. Travel covers rafts and sailboats. Use B and saved suggestions for custom places. Single-player supports local overrides and global defaults. SP/MP playtesting of the new controls and compatibility with Auto Map Markers, More Waypoint Icons and Alternative Map Icon Renderer Continued is pending.

The diagnostic map has a centered search field, a pin and zoom controls, a north arrow, a scale and coordinates. Layers replaces the side tabs. The separate prospecting window and mineral filter are hidden. Multiplayer and control interaction still need retesting.

Atlas checks for incoming height maps while moving. Live terrain stays in memory until the standard server world save notification or normal exit. Modified or missing notifications can defer saving until exit. A crash can lose pending changes. Atlas retries interrupted terrain writes once on exit. If storage remains unavailable, the last successful save is preserved and recent changes may be lost.

Publication pending in-game validation and screenshots of the settings dialog.

The latest layout adjusts hotbar clearance, search contrast and the Layers heading based on a player screenshot. Visual verification is pending.

Isolated migration trials can recover an empty consent request and reject conflicting import states. Migrated Debug SP copies support `.atlasreturn` on the next visit. In-game validation and a screenshot of the confirmation dialog are pending.
