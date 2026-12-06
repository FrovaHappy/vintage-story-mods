# Unreleased

### Fixed
- **False pickups/drops from internal inventory moves (`ItemActivityMonitor`, `WorldItemLedger`)**: Possession deltas are now corroborated against nearby world item entities. A drop is only recorded when a matching item entity appears and a pickup only when one was collected (`EnumDespawnReason.PickedUp`), so sorting, quick-swaps, refills and modded inventories no longer produce phantom history. Open-container transfers keep working as before.
- **Inventory sort item loss (`InventorySortPlanner`, `ServerInventoryExecutor`)**: Sorting now stops with a localized message when the inventory lacks room for the reshaped stacks, instead of deleting the excess items.
- **False pickup/drop during modded quick-swaps (`ItemActivityMonitor`)**: Modded player storages (hotbars, hunter bags, pouches) are tracked as possession, and emitted history waits ~100 ms for other mods to finish multi-step quick-swaps, so moving items between them no longer appears as a world pickup or drop.
- **False activity from creative/ground inventories (`ItemActivityMonitor`)**: The creative item catalogue and the transient `ground` drop-staging inventory are no longer treated as player possession. This removes the burst of phantom pickups/drops at login, cuts tracked slots from ~13k to a few hundred, and makes inventory scans sub-millisecond.
- **Slot identity collisions (`ItemActivitySlotKey`)**: Slot keys now use the unique inventory ID instead of the class name, so multiple bags or modded storages of the same type no longer overwrite each other's totals.
- **Resized modded inventories (`ItemActivityMonitor`)**: When a mod resizes a player inventory at runtime (e.g. xSkills Strong Back), the monitor silently re-baselines instead of reporting the resize as pickups or drops.
- **Sorting ruined containers (`ServerInventoryExecutor`, `SeraphQoLServerConfig`)**: Ruined, collapsed and other retrieve-only containers are no longer sorted. Sorting them is blocked by default with a localized message, and a new server setting (`AllowSortingRuinedContainers`) restores the old behavior when enabled.

### Added
- **Server policy setting (`AllowSortingRuinedContainers`)**: ConfigLib/json switch (off by default) that decides whether Seraph QoL may reorder retrieve-only containers.

