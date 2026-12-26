# Publisher Metadata — Seraph QoL (`seraphqol`)

Activity history and shared Settings support localized rich text.

The selector shows the Settings version and host mod. Star favorites and switch to basic view. Import and export client settings and server rules separately via the clipboard. Review changes before applying them. Exports exclude private inventory data.

Disabled controls keep their values visible. Hover over the label for a highlighted prerequisite or click it to open that setting.

Follow prerequisites from disabled settings, preview alloy quantities and compare changes in a collapsible tree before saving.

Settings: Ctrl+Alt+O → Search. Find a setting by translated text or JSON key and filter by server authority, pending edits or saved customizations.

The shared Settings window shows highlighted JSON and field types for compatible mods. Hover over a field in either pane for help. QoL keeps its existing field visibility.
Gold dots mark unsaved settings and a checkmark confirms a successful save. Animal sex badges are drawn independently of the selected font.

## Ficha ModDB

- **Nombre público:** Seraph QoL
- **`modid`:** `seraphqol`
- **Autor:** `FrovaHappy`
- **Origen / Desarrollo:** Impulsado con IA · Hecho en Argentina
- **Versión actual:** `0.5.4`
- **Estado de desarrollo:** Etapa temprana de desarrollo (puede contener bugs)
- **Lado (`Side`):** `Universal`
- **Versión de Vintage Story:** `1.22.0`
- **Categoría sugerida:** Quality of Life / Utility
- **Título, descripción corta, etiquetas y enlaces:** [moddb.json](moddb.json)
- **Dependencias obligatorias:** `game` (`1.22.0`), `survival` (`1.22.0`)
- **Idiomas soportados:** `en`, `es-es`, `es-419`, `ru`
- **Canales de configuración:** `ModConfig/seraphqol.json` (cliente), `ModConfig/seraphqol-server.json` (servidor), overrides de partida en `SaveGame.StoreData` y ajustes locales aislados por servidor/mundo en modo multijugador mediante el diálogo de settings compartido (`Ctrl+Alt+O`)

## Vanilla-First Defaults

- Fauna starts on the `Vanilla` preset: `EnableFaunaRebalance` is off and all health/drop multipliers are `1.0`. Animal balance only changes after selecting another preset or editing multipliers manually.
- Each module validates its own changes. Failed server updates restore started modules in reverse order. Failed recovery blocks further writes. Equipped backpacks retain their original contents for rollback until the save succeeds.
- Stack expansion caps preserve higher base limits. Live reductions check online players' inventories, cursors and open containers. The server debug log identifies the first oversized stack. Closed storage and offline inventories are not scanned or rewritten.
- Stack sizes, backpack capacity, AutoLoot and loot profiles remain opt-in and disabled by default, so a fresh install keeps vanilla inventory and loot behavior until those modules are enabled.
- Los límites de stack se calculan desde una base original inmutable por collectible: las resincronizaciones de política no duplican el máximo, por lo que los merges del cliente coinciden con el servidor y no dejan stacks fantasma. En single-player solo el servidor integrado aplica la política sobre los collectibles compartidos, evitando que el cliente vuelva a duplicar la base; la capacidad de mochila sigue la misma regla.
- The settings dialog (`Ctrl+Alt+O`) uses vanilla controls and needs no extra UI mod. The sidebar groups 21 sections into six client topics and four server topics. Hover over a name for saved values and permissions. A gold dot marks unsaved changes. Reset (≈) turns gold for non-default values. In single-player, globes turn gold when values match global settings. Click a section globe to inherit global values for the entire group, then Save or Discard. Individual globes also allow confirmed global changes.

## Favorites and Locked Slots

The server saves favorites and locked slots per player. Legacy lock imports resume after reconnecting and preserve existing server locks separately for the hotbar and backpack.

## Alloy Calculator

- Deposits top up compatible stacks before using the remaining crucible slots. With a stack limit of 256, a 1,700-unit batch of 90/10 tin bronze takes two copper stacks (256 and 50 nuggets) and one tin stack (34 nuggets).
- The preview counts slots for the whole batch, including any metal you still need to collect. In an empty crucible, the same batch uses four slots at a stack limit of 128 and two at 512. At 64 it needs six, so the calculator blocks metal and combined deposits. The server checks again before moving anything. You can still add fuel separately.
- Nearby containers can supply ingredients. Excess metal and replaced materials return to unlocked inventory slots, including those freed by the deposit. Only the remainder drops at the firepit.

## Bloomery Menu

- Right-clicking an unlit bloomery opens a dialog with real inventory slots: three ore slots and one or two fuel slots support vanilla drag-and-drop and clicks (empty cursor does nothing, clicking a filled slot takes it, clicking with a cursor item adds it). The player inventory opens alongside so items can be dragged in.
- All three ore slots accept equivalent materials that produce the same output with the same effective ratio (for example quartz and clear quartz, or different rocks/grades of the same ore) and share the same total ore capacity. Each slot keeps its own type and amount: hematite and magnetite are never merged when the menu closes. They are only combined when combustion finishes, producing the expected result, and reopening the menu while burning shows the original stacks intact. Non-equivalent ore is rejected inside the menu and returned unchanged if it ever reaches the drain.
- Mixed fuel (enabled by default, `BloomeryMixedFuelEnabled`) adds a second fuel slot and stores a fourth slot in the bloomery block. Both fuel slots share the vanilla total fuel capacity (`6 × BloomeryCapacityMultiplier`) and accept different fuel types.
- The upper row shows the three ore slots, an `=` sign and a non-interactive preview of the expected result; the fuel slot(s) sit below and a message appears when the bloomery is ready to ignite. Fuel can be loaded before ore.
- The feature is enabled by default server-side and can be turned off; `BloomeryCapacityMultiplier` (1-4) scales ore and fuel capacity inside the menu only.
- `BloomeryAllowMenuWhileBurning` (off by default) lets you open the menu while the bloomery is burning in read-only mode, showing contents, progress and status without moving items out of the block. `BloomeryAllowEarlyExtinguish` (off by default) also allows opening while burning and adds an `Extinguish` button that stops combustion and preserves the ore and fuel in the block. Completed-output bloomeries never open the menu.
- `BloomeryFastIgnition` (off by default) lowers the ignition hold threshold from 4 seconds to 1 second on both client and server; all other vanilla ignition conditions remain unchanged.
- Vanilla behaviour is preserved when these options are off: chimney placement, ignitable items, `Ctrl` fast-add, ignition timing, burning time and the post-smelt block break are untouched.

## Loot & Accessibility Integrations

- The harvest label is centered above the projected torso and hindquarters when available. The gear warning stays below the crosshair. Knife Blood Fill by [Remix Design](https://github.com/Remix-Design/remixicon), via [SVG Repo](https://www.svgrepo.com/svg/346026/knife-blood-fill/), Apache 2.0. Adapted to a standalone monochrome SVG.

- **Interaction indicator** (client, enabled by default): transparent label, monochrome knife and horizontal progress bar above the carcass. The knife and off-hand temporal gear combination triggers a warning even without a target. The bar estimates timing locally. Client → Entities → Interaction indicator controls visibility, progress, action name, warnings, warnings-only mode, size and opacity. Independent of AutoLoot in singleplayer and multiplayer.

- If AutoLoot is still waiting after 1.5 seconds, the client tries to open the harvested carcass through the vanilla interaction. Interact again while waiting to open it sooner. Only the server transfers loot.
- Remove any temporal gear from your off hand before harvesting. The knife prioritizes restoring temporal stability. Client and server `[SeraphQoL:AutoLoot]` debug logs track loot requests and results after harvesting.
- The integrated server applies single-player world rules. Multiplayer admins can change them live through the shared settings channel. Hover over a setting to see its source and pending value. Review conflicting edits before saving again. Smaller backpacks can be saved: items in removed slots drop at the player's feet with a chat notice. Pick them up before they despawn.
- Single-player clients copy exact bag capacities from the server. To investigate a save, match `[SeraphSettingLib:Sync]` request IDs in the client and server debug logs and check `[SeraphQoL:Settings]` for inventory slot counts.

- **AutoLoot V2** is opt-in. Install matching versions on client and server. The server pairs each request with a vanilla inventory opening for that player and carcass. It respects locked slots, distance, optional sneaking, player-corpse protection and wildcard exclusions. Only the dialog is delayed. Leftovers remain available for manual collection. Late replies cannot replace a newer dialog. AutoLoot is skipped when `autolootreforged` is enabled.
- **Buried loot particles** are client-side and subtle: ruined wooden and reed chests (including empty rubble), cracked loot vessels and bony soil emit faint plumes that rise up to 1.5 blocks, so shallow burials can be spotted without turning loot into beacons. Bony soil particles are off by default.
- **Compass HUD** is a borderless, minimalist gold strip at the top of the screen: outward arrowheads, an SVG diamond for each cardinal/ordinal bearing, localized uppercase labels, and your own map waypoints projected below the line with their real icons and colors. The distance label is shown only for the waypoint closest to the center (within 6°). A bounded Harmony transpiler moves the vanilla block info HUD down while the compass is enabled; if another mod already patched that method, the transpiler is skipped with a console warning and the compass keeps working. Every element is configurable: ordinals, waypoints, unpinned waypoints, maximum waypoint distance, vertical offset, horizontal margin, scale and opacity.
- **Beehive HUD** aggregates the nearest wild beehive into one silent bottom-center blue bee icon above the hotbar. The bee fades in and out while a filled blue pulse circle expands from the center and fades to fully transparent at full scale; the animation is continuous and fluid and never freezes or restarts while moving. The optional distance number is drawn above the icon, uses only a drop shadow (no box), and is disabled by default. Radius, vertical range, icon size (20 px default), distance font size and auto-hide delay are configurable. It is skipped automatically when `buzzwords` is enabled.
- **Loot profiles** are disabled by default, load JSON from `seraphqol/config/loot-profiles/`, skip missing items and duplicates, and never index `harvestable` behaviors by position. Built-in presets: `betterloot-inspired` (balanced), `low-tier-resources` (surface/normal only), and `high-tier-resources` (deep/tainted/corrupt/nightmare and other high tiers). They are skipped when `betterloot` is enabled to avoid double patching.

## Item Activity Behavior and Diagnostics

- The master switch controls Item Activity monitoring and history. Turn off the HUD overlay separately to keep recording history without showing cards. Cards can group rapid transfers; history keeps each confirmed operation separately for the current session.
- Container transfers are tracked automatically whenever Item Activity is enabled; there is no separate container toggle. Older saved `ItemActivityTrackContainers` values are normalized to enabled.
- Item Activity tracks player inventory and cursor changes, including deposits into troughs and bloomeries. It ignores the creative catalogue and the `ground` staging inventory. Direct drops use the completed drop action. Ground pickups require a matching inventory gain. During rapid pickups, a tracked item reported as out of range can count within four blocks and 350 ms when no container is open. Nearby players can make pickup attribution uncertain, so some pickups may be omitted.
- Ruined, collapsed and other retrieve-only containers are not sorted by default. Server admins can opt in with the `AllowSortingRuinedContainers` policy setting (off by default).
- The HUD defaults to 10 visible cards and supports all four screen corners plus X/Y offsets through the settings dialog.
- `EnableDebugLogging` (client) and `EnableServerDebugLogging` (server) send diagnostics to their respective debug logs without posting to chat. Developers can enable diagnostics at startup with `VSMODS_DEV_MODE=1` or `SERAPHQOL_DEV_MODE=1`.

## Estado de Media y Templates

- [ ] `publisher/screenshots/08-interaction-indicator.jpg`: capturar el aviso de engranaje antes de iniciar la acción en supervivencia.

- [x] `publisher/description.html` (HTML TinyMCE-safe, línea de diseño vigente: frase corta + `Details`, What's New rolling de máx. 4 cards, bug conocido contraído; ver `docs/mod-publisher-guide.md` §3)
- [x] `publisher/images/modicon.png` (`256x256` PNG — enlazado a raíz del `.zip`)
- [x] `publisher/images/moddb-logo.jpg` (`480x480` JPG — ModDB Logo)
- [x] `publisher/images/external-logo.jpg` (`480x320` JPG — External Logo / social embeds)
- [x] `publisher/images/icon.jpg` (`1024x1024` JPG)
- [x] `publisher/images/cover.jpg` (`1376x768` JPG)
- [x] `publisher/screenshots/` (6 capturas añadidas: inventario, calculadora de aleaciones, menú radial, barras de vida e insignias, partículas y diálogo de configuración; `07-compass-hud.jpg` pendiente de captura manual)

## Enlaces

- **ModDB:** https://mods.vintagestory.at/seraphqol
- **Repositorio y seguimiento de incidencias:** [moddb.json](moddb.json)

## Checklist de Release (`0.1.0`)

- [x] `modinfo.json` con `iconPath: "modicon.png"`
- [x] `SeraphQoL.csproj` empaqueta `modicon.png` en la raíz del `.zip`
- [x] Capturas limpias añadidas en `publisher/screenshots/`
- [ ] Prueba en juego con `-DeployToGame -IsolateMods`
