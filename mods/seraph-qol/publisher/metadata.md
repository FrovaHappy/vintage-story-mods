# Publisher Metadata — Seraph QoL (`seraphqol`)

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
- **Tags sugeridos:** `QoL`, `Inventory`, `Radial Menu`, `Fauna`, `ConfigLib`
- **Dependencias obligatorias:** `game` (`1.22.0`), `survival` (`1.22.0`)
- **Idiomas soportados:** `en`, `es-es`, `es-419`, `ru`
- **Canales de configuración:** `ModConfig/seraphqol.json` (cliente), `ModConfig/seraphqol-server.json` (servidor) y **ConfigLib**

## Short Description (ModDB Tagline, EN, ≤150 chars)
> QoL suite: inventory sorting, locks & refill, alloy calculator, radial menus, compass HUD, health bars, item tracking, bigger backpacks and fauna rebalance.

## Vanilla-First Defaults

- Fauna starts on the `Vanilla` preset: `EnableFaunaRebalance` is off and all health/drop multipliers are `1.0`. Animal balance only changes after selecting another preset or editing multipliers manually.
- Stack sizes, backpack capacity, AutoLoot and loot profiles remain opt-in and disabled by default, so a fresh install keeps vanilla inventory and loot behavior until those modules are enabled.
- Los límites de stack se calculan desde una base original inmutable por collectible: las resincronizaciones de política no duplican el máximo, por lo que los merges del cliente coinciden con el servidor y no dejan stacks fantasma. En single-player solo el servidor integrado aplica la política sobre los collectibles compartidos, evitando que el cliente vuelva a duplicar la base; la capacidad de mochila sigue la misma regla.
- ConfigLib presents settings in contiguous feature groups: inventory/UI, crafting, world awareness, server policy/balance and diagnostics.

## Loot & Accessibility Integrations

- **AutoLoot** is opt-in and server-authoritative: it runs from a server-side harvest interaction postfix and moves slots through the existing rollback-safe executor. It respects locked slots, maximum distance, optional sneak, player-corpse protection, and a wildcard blacklist. Empty carcasses close cleanly even when they hold no loot, and the contents dialog is suppressed while AutoLoot applies so it never flashes open and closed; leftover items open it. It is skipped automatically when `autolootreforged` is enabled.
- **Buried loot particles** are client-side and subtle: ruined wooden and reed chests (including empty rubble), cracked loot vessels and bony soil emit faint plumes that rise up to 1.5 blocks, so shallow burials can be spotted without turning loot into beacons. Bony soil particles are off by default.
- **Compass HUD** is a borderless, minimalist gold strip at the top of the screen: outward arrowheads, an SVG diamond for each cardinal/ordinal bearing, localized uppercase labels, and your own map waypoints projected below the line with their real icons and colors. The distance label is shown only for the waypoint closest to the center (within 6°). A bounded Harmony transpiler moves the vanilla block info HUD down while the compass is enabled; if another mod already patched that method, the transpiler is skipped with a console warning and the compass keeps working. Every element is configurable: ordinals, waypoints, unpinned waypoints, maximum waypoint distance, vertical offset, horizontal margin, scale and opacity.
- **Beehive HUD** aggregates the nearest wild beehive into one silent bottom-center blue bee icon above the hotbar. The bee fades in and out while a filled blue pulse circle expands from the center and fades to fully transparent at full scale; the animation is continuous and fluid and never freezes or restarts while moving. The optional distance number is drawn above the icon, uses only a drop shadow (no box), and is disabled by default. Radius, vertical range, icon size (20 px default), distance font size and auto-hide delay are configurable. It is skipped automatically when `buzzwords` is enabled.
- **Loot profiles** are disabled by default, load JSON from `seraphqol/config/loot-profiles/`, skip missing items and duplicates, and never index `harvestable` behaviors by position. Built-in presets: `betterloot-inspired` (balanced), `low-tier-resources` (surface/normal only), and `high-tier-resources` (deep/tainted/corrupt/nightmare and other high tiers). They are skipped when `betterloot` is enabled to avoid double patching.

## Item Activity Behavior and Diagnostics

- The master switch disables or resumes Item Activity monitoring, history, and the HUD overlay together.
- Container transfers are tracked automatically whenever Item Activity is enabled; there is no separate container toggle. Older saved `ItemActivityTrackContainers` values are normalized to enabled.
- Persistent player storages, including modded hotbars, hunter bags and pouches, are tracked as possession. Transient system inventories such as the creative catalogue and the `ground` drop-staging inventory are ignored. Before a drop or pickup is written to history, it is corroborated against a matching world item entity appearing or being collected near the player (`~8` blocks, `~1 s`). Internal moves, sorting, quick-swaps and modded inventory reshuffles therefore produce no phantom entries, and resizing a modded inventory silently re-baselines. Container transfers are unaffected.
- Ruined, collapsed and other retrieve-only containers are not sorted by default. Server admins can opt in with the `AllowSortingRuinedContainers` policy setting (off by default).
- The HUD defaults to 10 visible cards and supports all four screen corners plus X/Y offsets through ConfigLib.
- When debug logging is enabled (or `SERAPHQOL_DEV_MODE=1`), diagnostics are written to `client-main.log` without echoing repeated scan/render details to chat. Scan summaries use `tick`, `dirty`, `scanned`, `totalSlots`, `fullScan`, `container`, `elapsed`, and `deltas`; item deltas include `event`, signed quantity, item code, possession total, source, slot scope, and merge state. Overlay summaries report queue/visible counts and texture-cache hits, misses, evictions, and size. Slow scans use `PERF` records and scans over 4 ms use `WARN` records.

## Estado de Media y Templates

- [x] `publisher/description.html` (HTML TinyMCE-safe, línea de diseño vigente: frase corta + `Details`, What's New rolling de máx. 4 cards, bug conocido contraído; ver `docs/mod-publisher-guide.md` §3)
- [x] `publisher/images/modicon.png` (`256x256` PNG — enlazado a raíz del `.zip`)
- [x] `publisher/images/moddb-logo.jpg` (`480x480` JPG — ModDB Logo)
- [x] `publisher/images/external-logo.jpg` (`480x320` JPG — External Logo / social embeds)
- [x] `publisher/images/icon.jpg` (`1024x1024` JPG)
- [x] `publisher/images/cover.jpg` (`1376x768` JPG)
- [x] `publisher/screenshots/` (6 capturas añadidas: inventario, calculadora de aleaciones, menú radial, barras de vida e insignias, partículas y ConfigLib; `07-compass-hud.jpg` pendiente de captura manual)

## URLs y Placeholders pendientes antes de publicar

- **URL ModDB asignada:** `TBD`
- **Repositorio / Source URL:** `TBD`

## Checklist de Release (`0.1.0`)

- [x] `modinfo.json` con `iconPath: "modicon.png"`
- [x] `SeraphQoL.csproj` empaqueta `modicon.png` en la raíz del `.zip`
- [x] Capturas limpias añadidas en `publisher/screenshots/`
- [ ] Prueba en juego con `-DeployToGame -IsolateMods`
