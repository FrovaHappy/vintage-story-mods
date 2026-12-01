# Task: Integrar UI y utilidades compartidas por código fuente y eliminar la dependencia `seraphui`

- **Estado:** `completed`
- **Tamaño:** Sustancial / Multi-módulo
- **Archivos clave:**
  - `modules/ui/UI.props`
  - `modules/ui/src/Theme/SystemUITheme.cs`
  - `modules/ui/src/Components/*.cs`
  - `modules/utils/Utils.props`
  - `modules/utils/src/Debug/ModDebug.cs`
  - `mods/comerciantes/Comerciantes.csproj`
  - `mods/seraph-qol/SeraphQoL.csproj`
  - `mods/comerciantes/src/ComerciantesModSystem.cs`
  - `mods/seraph-qol/src/Common/QoLDebug.cs`
  - `mods/comerciantes/modinfo.json`
  - `mods/seraph-qol/modinfo.json`
  - `tests/SystemUI.Tests/*`
  - `tests/SeraphQoL.Tests/QoLDebugTests.cs`
  - `scripts/package-mods.ps1`
  - `scripts/bump-mods.mjs`, `scripts/bump-mods.test.mjs`
  - `.github/workflows/build.yml`
  - `README.md`, `AGENT.md`, `docs/mod-publisher-guide.md`

## Objetivo y Alcance

Eliminar la dependencia de runtime `seraphui` haciendo que cada mod compile su propia copia de la UI desde un módulo compartido en `modules/ui`, incluyendo únicamente los componentes que usa. El mod `seraphui` (`mods/system-ui`) se retira por completo. El namespace `SystemUI` se conserva para minimizar cambios en consumidores.

`modules/` pasa a ser la raíz de módulos compartidos por código fuente. Además de `modules/ui`, se crea `modules/utils` para utilidades transversales. En esta tarea **solo se implementa Debug** (tomando `QoLDebug` de `seraph-qol` como diseño de referencia); el resto de utilidades queda inventariado como backlog.

## Decisiones Tomadas

1. **Retirar `seraphui`:** se elimina `mods/system-ui`, su proyecto en la solución, su publisher y sus referencias. Se asume que no hay mods de terceros dependiendo de él.
2. **Compilación por componente:** `UiComposerExtensions` se parte en partials por dependencia; cada mod declara su subconjunto en `<UiComponents>`.
3. **Namespace de UI:** se mantiene `SystemUI`.
4. **Sin DLL compartida:** integración por `<Compile Include>` con `Link`, no por `ProjectReference`.
5. **`modules/utils` para utilidades:** `modules/` agrupa módulos compartidos; el debug se mueve a `modules/utils/src/Debug/ModDebug.cs`.
6. **`ModDebug` replica `QoLDebug`:** mismo modelo de sinks (`Logger.Notification`, chat opcional, `OnLogMessage`), toggle `Enabled`, `EchoToChat`, `Reset`, y prefijo de mod configurable (`SeraphQoL`, `TradersOverhaul`).
7. **Solo Debug en esta tarea:** el resto del inventario se documenta como backlog y no se implementa ahora.

## Grafo de Componentes de UI

```
Theme (SystemUITheme)
├─ RichText (UiRichTextBuilder)
├─ DialogBase (UiDialogBase)
├─ DynamicElements (UiPassiveDynamicElement, UiDynamicPanelElement, UiDynamicDividerElement)
├─ IconButton (UiIconTextButton)
├─ ComposerLayout   -> Theme
├─ ComposerText     -> Theme, RichText
├─ ComposerSlotGrid -> Theme, RichText
├─ ComposerDynamic  -> Theme, DynamicElements
└─ ComposerIconButton -> Theme, IconButton
```

Partición propuesta de `UiComposerExtensions`:

- `Layout`: `AddTabStrip`, `AddPanelCard`, `AddSectionLabel`, `AddTrendBadge`, `AddActionButton`
- `Text`: `AddRichTextBlock`, `UpdateRichTextBlock`
- `SlotGrid`: `AddSlotGridSection`
- `Dynamic`: `AddDynamicPanelCard`, `AddDynamicDivider`
- `IconButton`: `AddIconActionButton`

Selección por mod:

- `seraph-qol`: `Theme;RichText;DialogBase;ComposerLayout` (no usa `AddRichTextBlock`; `ComposerText` no es necesario)
- `comerciantes`: `Theme;RichText;DialogBase;ComposerLayout;ComposerText;ComposerSlotGrid;ComposerDynamic;ComposerIconButton;DynamicElements;IconButton`

## Módulo `modules/utils`

Estructura propuesta:

```
modules/
├── ui/
│   ├── UI.props
│   ├── UI.csproj
│   └── src/...
└── utils/
    ├── Utils.props
    ├── Utils.csproj
    └── src/
        └── Debug/ModDebug.cs
```

Diseño de `ModDebug` (basado en `QoLDebug`):

- `InitializeClient(ICoreClientAPI capi, string modName, bool enabled, bool echoToChat = true)`
- `InitializeServer(ICoreServerAPI sapi, string modName, bool enabled)`
- `Log(string category, string message)` y `Log(string category, string format, params object[] args)`
- `LogToPlayer(IServerPlayer? player, string category, string message)`
- `Enabled`, `EchoToChat`, `OnLogMessage`, `Reset()`
- Prefijo de log/chat construido con `modName` (ej. `[SeraphQoL:Category]`, `[TradersOverhaul DEBUG]`).
- Se conserva el color de chat de `QoLDebug` (`#ffb050` para el tag de debug).
- La política `#if DEBUG` se queda en el mod consumidor: calcula `enabled` y lo pasa a `ModDebug`; el módulo compartido no conoce builds.

Migración:

- `QoLDebug` (12 usos en 4 archivos) pasa a `ModDebug`; `SeraphQoLModSystem` inicializa con `"SeraphQoL"`.
- `ComerciantesModSystem` reemplaza `DebugLogServer`/`DebugLogClient` por `ModDebug`; conserva `IsDebugActive()` para la política `#if DEBUG` y actualiza `ModDebug.Enabled` al recargar configuración.
- `tests/SeraphQoL.Tests/ModDebugTests.cs` cubre `ModDebug` (o se mueve a un futuro `tests/Utils.Tests` si se desea desacoplar del mod).

## Inventario de Utilidades (revisión completa)

Clasificación: **P1** = se implementa ahora; **P2** = siguiente candidato; **P3** = evaluar; **No** = específico del dominio, se queda en su mod.

| Utilidad | Ubicación actual | Tipo | Prioridad | Destino propuesto |
|---|---|---|---|---|
| `QoLDebug` | `mods/seraph-qol/src/Common/QoLDebug.cs` (origen, eliminado) | Debug logging | **P1** | `modules/utils/src/Debug/ModDebug.cs` |
| Debug inline (`DebugLogServer`, `DebugLogClient`, `IsDebugActive`) | `mods/comerciantes/src/ComerciantesModSystem.cs` | Debug logging | **P1** | Unificar en `ModDebug` |
| `ConfigValueParser` + `TryToBool`/`TryToDouble` | `SeraphQoLClientConfig.cs`, `ComerciantesConfig.cs` | Config parsing | P2 | `modules/utils/src/Config/ConfigValueParser.cs` |
| `ComerciantesLang` / `SeraphQoLLang` | `ComerciantesLang.cs`, `Config/SeraphQoLLang.cs` | i18n helper | P2 | `modules/utils/src/Localization/ModLang.cs` (dominio como parámetro) |
| `CodePatternMatcher` | `seraph-qol/src/Common/CodePatternMatcher.cs` | Wildcard matching | P2 | `modules/utils/src/Patterns/CodePatternMatcher.cs` |
| `ResolveItemStack` / `ResolveDisplayName` | `GuiDialogItemActivityHistory.cs`, `ItemActivityOverlayRenderer.cs`, `ItemActivityMonitor.cs` | Item identity resolution | P2 | `modules/utils/src/Inventory/ItemIdentityResolver.cs` (evaluar si `ItemIdentity` se comparte) |
| `FormatRelativeTime` | `GuiDialogItemActivityHistory.cs` | Relative time formatting | P3 | `modules/utils/src/Text/` si se reutiliza |
| `ContainerTitleFormatter` | `seraph-qol/src/Client/ContainerTitleFormatter.cs` | Text formatting | P3 | `modules/utils/src/Text/` o `modules/ui` |
| `SvgTextureHelper` | `seraph-qol/src/Client/SvgIconButton.cs` | Cairo/SVG texture | P3 | `modules/ui/src/Assets/` |
| `RadialRenderHelper` | `seraph-qol/src/Interaction/RadialRenderHelper.cs` | Cairo radial render | P3 | `modules/ui/src/Rendering/` (requiere separar modelos radiales) |
| `DisplayOnlyItemSlot` (solo la clase genérica) | `comerciantes/src/Inventory/DisplayOnlyItemSlot.cs` | Read-only slot UI | P3 | `modules/ui/src/Inventory/` |
| `TraderUiHelpers` | `comerciantes/src/Client/TraderUiHelpers.cs` | Trader-specific formatting | No | Se queda en `comerciantes` |
| `TraderEntityInterop` | `comerciantes/src/Patches/TraderEntityInterop.cs` | Trader-specific reflection | No | Se queda en `comerciantes` |
| `StockSlotGridComposerExtensions` | `comerciantes/src/Client/StockOverlaySlotGrid.cs` | Trader-specific UI | No | Se queda en `comerciantes` |
| `AnimalIndicatorFormatter` | `seraph-qol/src/Visuals/AnimalIndicatorPolicy.cs` | Domain formatting | No (o P3 solo `ToRoman`) | Se queda en `seraph-qol` |

No son utilidades compartidas (son lógica de dominio): planners, calculators, registries, services y policies de cada mod (`InventorySortPlanner`, `PriceCalculator`, `FaunaBalanceCalculator`, `SlotIndicatorPlanner`, etc.).

## Checklist de Ejecución

- [x] 1. Crear `modules/ui/src` y mover las fuentes de UI (mismo namespace `SystemUI`).
- [x] 2. Partir `UiComposerExtensions` en partials por dependencia.
- [x] 3. Eliminar `SystemUIModSystem`; `UiDialogBase` usa `theme ?? new SystemUITheme()`.
- [x] 4. Crear `modules/ui/UI.props` con mapa componente -> archivos, cierre de dependencias y `<Compile Include>` con `Link`.
- [x] 5. Crear `modules/ui/UI.csproj` (compila todo) para pruebas y validación.
- [x] 6. Crear `modules/utils` con `ModDebug`, `Utils.props` y `Utils.csproj` (solo Debug).
- [x] 7. Migrar `QoLDebug` a `ModDebug` y actualizar `SeraphQoLModSystem` + usos.
- [x] 8. Migrar el debug inline de `ComerciantesModSystem` a `ModDebug`.
- [x] 9. Adaptar `QoLDebugTests` a `ModDebug`.
- [x] 10. Quitar `ProjectReference` a SystemUI de `Comerciantes.csproj` y `SeraphQoL.csproj`; importar `UI.props`/`Utils.props` y definir `UiComponents`/`UtilsComponents`.
- [x] 11. Quitar `seraphui` de `modinfo.json` en ambos mods.
- [x] 12. Repuntar `tests/SystemUI.Tests` a `modules/ui/UI.csproj`; eliminar `SystemUIModInfoTests`.
- [x] 13. Añadir validación de cierre de componentes y ausencia de dependencia `seraphui` (test o script).
- [x] 14. Limpiar `scripts/package-mods.ps1` (`$ownModIds`, `$ownZipNames`, `$allMods`, menú, isolación; `seraphui.zip` como legacy).
- [x] 15. Limpiar `scripts/bump-mods.mjs` y `bump-mods.test.mjs` (catálogo, orden, propagación de versión).
- [x] 16. Limpiar `.github/workflows/build.yml` (input, validación y `--mod` de `seraphui`).
- [x] 17. Actualizar `README.md`, `AGENT.md` y `docs/mod-publisher-guide.md`.
- [x] 18. Actualizar `publisher/metadata.md` y `publisher/description.html` de ambos mods.
- [x] 19. Añadir entradas en `mods/<mod>/changelogs/unreleased.md` (en inglés).
- [x] 20. Análisis final de duplicación: revisar el proyecto completo y proponer a `modules/` cualquier función/lógica repetida (regla AGENT.md).
- [x] 21. Verificar: `dotnet test VintageStoryMods.sln --no-restore -m:1`, `package-mods.ps1 -BuildOnly`, zips sin `SeraphUI.dll` ni dependencia `seraphui`, Zero Dead Code.

## Resultado del Análisis Final de Duplicación (item 20)

Revisión completa del proyecto al cierre. No se implementaron extracciones nuevas: esta tarea solo incluye `ModDebug`; el resto queda como backlog P2/P3.

Duplicación confirmada y candidata a `modules/`:

1. **Parsing de configuración**: `ConfigValueParser` (`SeraphQoLClientConfig.cs`) y `TryToBool`/`TryToDouble` (`ComerciantesConfig.cs`) resuelven el mismo problema con distinta API (`Action<T>` vs `out`). Propuesta: unificar en `modules/utils/src/Config/ConfigValueParser.cs` y migrar ambos consumidores. **P2**.
2. **Helpers de i18n**: `ComerciantesLang` y `SeraphQoLLang` comparten la misma estructura (`Domain`, `IsLangInitialized`, `Get`). Propuesta: `modules/utils/src/Localization/ModLang.cs` con el dominio como parámetro; conservar los métodos específicos (`GetArchetypeName`, `GetSortOrderName`) en cada mod. **P2**.
3. **Resolución de identidad de ítems**: `ResolveItemStack` está duplicado en `GuiDialogItemActivityHistory.cs` y `ItemActivityOverlayRenderer.cs`, y `ResolveDisplayName` repite la misma lógica en `ItemActivityMonitor.cs`. Propuesta: helper único (local a `seraph-qol` o en `modules/utils/src/Inventory/` si `ItemIdentity` se promueve). **P2**.
4. **Formato de tiempo relativo**: `FormatRelativeTime` solo se usa en el historial de actividad; extraer a `modules/utils/src/Text/` únicamente si otro mod lo necesita. **P3**.

Sin duplicación nueva en UI: los partials de `UiComposerExtensions` y `ModDebug` quedaron como única fuente. No se detectaron copias de `seraphui` ni referencias de runtime pendientes.

## Notas de Continuidad / Decisiones

- La UI no tiene assets ni lang propios; los iconos llegan como `AssetLocation` desde el consumidor. Si el módulo incorpora assets/lang en el futuro, cada mod deberá copiarlos bajo su propio `assets/<modid>/` o mantener el patrón de inyección desde el consumidor.
- Los tipos `SystemUI.*` quedarán duplicados por assembly (uno por mod). Es intencional; impide compartir objetos UI entre mods, que hoy no ocurre.
- El lado `Universal` seguirá compilando UI en servidor sin instanciarla; sin cambio funcional.
- Riesgo externo: retirar `seraphui` de ModDB rompería a terceros que dependan de él. Decisión aceptada.
- Versionado sugerido: MINOR para `tradersoverhaul` y `seraphqol` (cambio de requisito de instalación sin feature de jugador); documentar en changelog.
- `ModDebug` es un static compilado dentro de cada assembly de mod; el estado es independiente por mod y no hay interferencia entre `seraphqol` y `tradersoverhaul`.
- El debug de `comerciantes` hoy envía a un jugador concreto en servidor; `ModDebug.LogToPlayer` debe preservar ese comportamiento.
- `ModDebugTests` valida `Enabled`, `OnLogMessage` y formato; la migración conservó esa cobertura.
- El backlog P2/P3 del inventario no se implementa en esta tarea; queda como referencia para futuras extracciones a `modules/utils` o `modules/ui`.
- Verificación final (2026-11-30): `dotnet test VintageStoryMods.sln --no-restore -m:1` → 255 pruebas superadas (Comerciantes 76, SystemUI 10, SeraphQoL 169), 0 fallos. `package-mods.ps1 -BuildOnly` → 0 advertencias, 0 errores. `tradersoverhaul.zip` y `seraphqol.zip` solo incluyen su propio `.dll` (sin `SeraphUI.dll`/`SeraphUtils.dll`), y ambos `modinfo.json` ya no declaran `seraphui`.
