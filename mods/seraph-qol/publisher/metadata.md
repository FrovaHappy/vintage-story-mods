# Publisher Metadata — Seraph QoL (`seraphqol`)

## Ficha ModDB

- **Nombre público:** Seraph QoL
- **`modid`:** `seraphqol`
- **Autor:** `FrovaHappy`
- **Origen / Desarrollo:** Impulsado con IA · Hecho en Argentina
- **Versión actual:** `0.3.0`
- **Estado de desarrollo:** Etapa temprana de desarrollo (puede contener bugs)
- **Lado (`Side`):** `Universal`
- **Versión de Vintage Story:** `1.22.0`
- **Categoría sugerida:** Quality of Life / Utility
- **Tags sugeridos:** `QoL`, `Inventory`, `Radial Menu`, `Fauna`, `ConfigLib`
- **Dependencias obligatorias:** `game` (`1.22.0`), `survival` (`1.22.0`)
- **Idiomas soportados:** `en`, `es-es`, `es-419`, `ru`
- **Canales de configuración:** `ModConfig/seraphqol.json` (cliente), `ModConfig/seraphqol-server.json` (servidor) y **ConfigLib**

## Resumen corto (ModDB Tagline)
>
> Modular Quality-of-Life suite for Vintage Story: inventory sorting & protection, item activity & pickup/drop notifier with history, optional server AutoLoot, top-center beehive HUD, data-driven loot profile presets, improved handbook recipes, configurable stack sizes, expandable backpacks & saddlebags, alloy calculator, radial menus, slot & livestock badges, entity health bars, hotbar refill, tracking, and fauna rebalance.

## Loot & Accessibility Integrations

- **AutoLoot** is opt-in and server-authoritative: it runs from a server-side harvest interaction postfix and moves slots through the existing rollback-safe executor. It respects locked slots, maximum distance, optional sneak, player-corpse protection, and a wildcard blacklist. When the carcass is emptied, the client closes its contents dialog automatically; leftover items keep it open. It is skipped automatically when `autolootreforged` is enabled.
- **Beehive HUD** aggregates the nearest wild beehive into one silent top-center blue bee icon. The bee fades in and out while a filled blue pulse circle expands from the center and fades to fully transparent at full scale; the animation is continuous and fluid and never freezes or restarts while moving. The optional distance number is fixed in place, uses only a drop shadow (no box), and is disabled by default. Radius, vertical range, icon size (20 px default), distance font size and auto-hide delay are configurable. It is skipped automatically when `buzzwords` is enabled.
- **Loot profiles** are disabled by default, load JSON from `seraphqol/config/loot-profiles/`, skip missing items and duplicates, and never index `harvestable` behaviors by position. Built-in presets: `betterloot-inspired` (balanced), `low-tier-resources` (surface/normal only), and `high-tier-resources` (deep/tainted/corrupt/nightmare and other high tiers). They are skipped when `betterloot` is enabled to avoid double patching.

## Item Activity Behavior and Diagnostics

- The master switch disables or resumes Item Activity monitoring, history, and the HUD overlay together.
- Container transfers are tracked automatically whenever Item Activity is enabled; there is no separate container toggle. Older saved `ItemActivityTrackContainers` values are normalized to enabled.
- The HUD defaults to 10 visible cards and supports all four screen corners plus X/Y offsets through ConfigLib.
- When debug logging is enabled (or `SERAPHQOL_DEV_MODE=1`), diagnostics are written to `client-main.log` without echoing repeated scan/render details to chat. Scan summaries use `tick`, `dirty`, `scanned`, `totalSlots`, `fullScan`, `container`, `elapsed`, and `deltas`; item deltas include `event`, signed quantity, item code, possession total, source, slot scope, and merge state. Overlay summaries report queue/visible counts and texture-cache hits, misses, evictions, and size. Slow scans use `PERF` records and scans over 4 ms use `WARN` records.

## Estado de Media y Templates

- [x] `publisher/description.html` (HTML TinyMCE-safe actualizado sin `Alt+O`, `/seraphqol` ni `/worldconfig`)
- [x] `publisher/images/modicon.png` (`256x256` PNG — enlazado a raíz del `.zip`)
- [x] `publisher/images/moddb-logo.jpg` (`480x480` JPG — ModDB Logo)
- [x] `publisher/images/external-logo.jpg` (`480x320` JPG — External Logo / social embeds)
- [x] `publisher/images/icon.jpg` (`1024x1024` JPG)
- [x] `publisher/images/cover.jpg` (`1376x768` JPG)
- [x] `publisher/screenshots/` (6 capturas añadidas: inventario, calculadora de aleaciones, menú radial, barras de vida e insignias, partículas y ConfigLib)

## URLs y Placeholders pendientes antes de publicar

- **URL ModDB asignada:** `TBD`
- **Repositorio / Source URL:** `TBD`

## Checklist de Release (`0.1.0`)

- [x] `modinfo.json` con `iconPath: "modicon.png"`
- [x] `SeraphQoL.csproj` empaqueta `modicon.png` en la raíz del `.zip`
- [x] Capturas limpias añadidas en `publisher/screenshots/`
- [ ] Prueba en juego con `-DeployToGame -IsolateMods`
