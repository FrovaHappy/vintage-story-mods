# Unreleased

## Fixed

- **Entity load crash (`WorldItemLedger`)**: Fixed the "Collection was modified" crash in entity loading when a second player joined a multiplayer server (reported by @Roflnomish and @Insufficnt).
- **Brand-new item durability indicator (`SlotIndicatorPlanner`)**: Brand-new items now show a completely filled green durability indicator instead of none (reported by @Insufficnt).
- **Sort keeps item variants (`InventorySortPlanner`)**: Stacks now merge only when class, collectible id, durability and attributes match, so differently typed crates, meal bowls, pies and tools with distinct wear no longer collapse into one stack; metal nuggets, ingots, plates and tool heads at different temperatures still merge and blend their temperature by quantity, while perishables keep ignoring durability, and differing freshness/temperature only merge with Force-Stack Perishables enabled (reported by the user in-game).
- **AutoLoot closes empty carcasses (`ServerAutoLootService`)**: Once a carcass is cut, interacting with it now closes it cleanly even when AutoLoot finds no loot, and the contents dialog no longer flashes open and closed, removing the camera jolt; unharvested corpses are never closed, so cutting still works, and leftover items still open the dialog (reported by the user in-game).
