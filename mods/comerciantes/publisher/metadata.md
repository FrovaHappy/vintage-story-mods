# Publisher Metadata — Traders Overhaul (`tradersoverhaul`)

## Ficha ModDB
- **Nombre público:** Traders Overhaul
- **`modid`:** `tradersoverhaul`
- **Autor:** `FrovaHappy`
- **Origen / Desarrollo:** Impulsado con IA · Hecho en Argentina
- **Versión actual:** `0.3.0`
- **Estado de desarrollo:** Etapa temprana de desarrollo (puede contener bugs)
- **Lado (`Side`):** `Universal`
- **Versión de Vintage Story:** `1.22.0`
- **Categoría sugerida:** Economy / Gameplay
- **Tags sugeridos:** `Traders`, `Economy`, `QoL`, `UI`, `Settings`
- **Dependencias obligatorias:** `game` (`1.22.0`), `survival` (`1.22.0`)
- **Idiomas soportados:** `en`, `es-es`, `es-419`, `ru`
- **Interfaz y diagnóstico:** controles vanilla integrados, sin mod de interfaz adicional. `EnableDebugLogging` en los ajustes del servidor activa los diagnósticos de comercio en el log, sin eco al chat. Para desarrollo, `VSMODS_DEV_MODE=1` al arrancar.
- **Canales de configuración:** `ModConfig/tradersoverhaul.json` (cliente), `ModConfig/tradersoverhaul-server.json` (reglas de servidor incluyendo `ItemValueOverrides`, `SaturationGroups`, `SaturationCaps` y multiplicadores de compra/venta), overrides de partida en `SaveGame.StoreData` y ajustes locales aislados por servidor/mundo en multijugador mediante el diálogo de settings compartido (`Ctrl+Alt+O`); el directorio se abre con `K` o el botón de la ventana de comercio

## Short Description (ModDB Tagline, EN, ≤150 chars)
> Trader economy: universal selling, archetype affinities, daily demand bonuses, anti-farm saturation, buy/sell multipliers, global trader directory.

## Estado de Media y Templates
- [x] `publisher/description.html` (HTML TinyMCE-safe, línea de diseño vigente: frase corta + `Details`, What's New rolling de máx. 4 cards; ver `docs/mod-publisher-guide.md` §3)
- [x] `publisher/images/modicon.png` (`256x256` PNG — enlazado a raíz del `.zip`)
- [x] `publisher/images/moddb-logo.jpg` (`480x480` JPG — ModDB Logo)
- [x] `publisher/images/external-logo.jpg` (`480x320` JPG — External Logo / social embeds)
- [x] `publisher/images/icon.jpg` (`1024x1024` JPG)
- [x] `publisher/images/cover.jpg` (`1376x768` JPG)
- [x] `publisher/screenshots/` (4 capturas añadidas: ventana de comercio, tasación detallada, directorio global y diálogo de configuración)

## URLs y Placeholders pendientes antes de publicar
- **URL ModDB asignada:** `TBD`
- **Repositorio / Source URL:** `TBD`

## Checklist de Release (`0.1.0`)
- [x] `modinfo.json` con `iconPath: "modicon.png"`
- [x] `Comerciantes.csproj` empaqueta `modicon.png` en la raíz del `.zip`
- [x] Generar `publisher/images/icon.jpg` y `publisher/images/cover.jpg`
- [x] Capturas limpias añadidas en `publisher/screenshots/`
- [ ] Prueba en juego con `-DeployToGame -IsolateMods`
