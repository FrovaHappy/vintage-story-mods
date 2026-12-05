# Unreleased

### Fixed
- **Inventory sort item loss (`InventorySortPlanner`, `ServerInventoryExecutor`)**: Sorting now stops with a localized message when the inventory lacks room for the reshaped stacks, instead of deleting the excess items.
- **False pickup/drop during modded quick-swaps (`ItemActivityMonitor`)**: All player-owned inventories, including modded hotbars, pockets and reserved slots, are tracked as possession, so swapping items in and out of them no longer appears as a world pickup or drop.

