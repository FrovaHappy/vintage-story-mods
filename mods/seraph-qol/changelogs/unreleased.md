# Unreleased

## Fixed

- **Stack limits stay stable across live policy reapplications (`Stack Sizes`)**: the original max stack size is now captured once per collectible, so the client cannot derive a doubled limit and show temporary over-stacked merges after shift-clicking items into an inventory.
- **Single-player keeps client and server stack limits identical (`Stack Sizes`, `Backpack Sizes`)**: the integrated server owns the shared collectible definitions, so the client no longer reapplies stack or backpack policies in single-player and can no longer re-base already-modified values into a doubled limit.
- **Hotbar refill now restocks any backpack item (`Hotbar Refill`)**: depleted tools and generic items such as firewood are refilled from unlocked backpack slots, not only blocks and consumables. Ground items still never participate.
- **Buried loot particles capped at 1.5 blocks (`Resource Particles`)**: ruined chest, loot vessel and bony soil plumes now stay within 1.5 blocks of the emitting block.
