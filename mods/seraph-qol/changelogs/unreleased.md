# Unreleased

- **Per-player favorites and locked slots (`PlayerStateService`, `PlayerStateRegistry`)**: Favorites and slot locks are now owned and persisted by the server, synchronized per player through versioned snapshots, and survive reconnects. Existing local locks are migrated once.
- **Fixed ConfigLib startup sync overwriting server policy**: ConfigLib now receives the canonical server settings once at startup. This prevents its initial client sync from resetting backpack/stack policies to vanilla and causing inventory slot desync.
- **ConfigLib edits are staged until save**: Admin server-setting changes, including preset expansion and backpack capacity, now preview in ConfigLib without changing the running game. They are committed once when ConfigLib saves or closes, preventing stale unit values and live inventory desync.
- **Singleplayer restart notice in ConfigLib**: The server-policy section now warns that, in singleplayer, saved policy changes may not appear in the current world until it is restarted.
