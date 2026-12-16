# Task: Migración del sistema UI a ImGui por componentes

- **Origen**: petición del usuario tras el diálogo de ajustes ImGui (`GuiDialogSettingsImGui`): «arma un ODD para migrar todo el sistema UI al ImGui usando el comportamiento de componente», migrando también los componentes sueltos y los valores harcodeados inventariados en `to-migration.md` (§2), y editando los SVG/estilos para parecerse a la interfaz vanilla.
- **Estado**: `cancelled` — El usuario solicitó retirar ImGui (`vsimgui`) y usar `SystemUI` (`modules/ui`) conservando el estilo vanilla de Vintage Story. Se conserva este documento solo como registro histórico.
- **Tamaño**: L (multi-fase; cada fase se entrega y verifica por separado)
- **Archivos clave**: `modules/setting/src/UI/ImGuiImage.cs`, `modules/setting/src/UI/GuiDialogSettingsImGui.cs`, `modules/setting/assets/seraphsettinglib/icons/*.svg`, `modules/setting/Setting.props`, `modules/setting/libs/` (VSImGui.dll + ImGui.NET.dll, `Private=false`), `modules/ui/src/`
- **Relaciones**: `odd/shared-settings-library.md` (diálogo de ajustes origen), `to-migration.md` §2 (inventario legacy UI), `AGENT.md` (cero código muerto, referencias `Private=false`, no empaquetar dlls)

## Objetivo y Alcance

Migrar todo el sistema UI de los mods (componentes de `modules/ui`, diálogos y renderers de `mods/seraph-qol` y `mods/comerciantes`, y los elementos harcodeados del propio diálogo de ajustes) al modelo de componentes inmediatos de ImGui sobre VSImGui, conservando el comportamiento de componente (draws stateless + structs de opciones) y el aspecto vanilla: el estilo por defecto de VSImGui ya usa fuentes y colores de Vintage Story, y nunca se aplica el estilo dark por defecto de ImGui.

Entran en alcance: el componente de imagen (PNG / SVG / ítem 3D del juego), los iconos SVG del diálogo de ajustes (world→globo, info-square→ayuda, book-2→reset por defecto) guardados tal cual en `assets/seraphsettinglib/textures/icons/`, los valores harcodeados de `to-migration.md` §2.2/§2.3 y el naming §2.1.

Quedan fuera de alcance (lo cubren sus propios tasks, ver `to-migration.md`): §1 debug legacy (`ModDebug`, guard del mod legacy), §3 service-locator/reflexión y §5 prioridades P0/P3 de ese documento.

## Decisiones Cerradas

1. **Modelo de componente**: funciones de dibujo stateless (immediate mode) parametrizadas con structs de opciones (`ImGuiImageOptions`, etc.). El único estado vive en cachés propiedad del host (el diálogo o la app), creadas y descartadas con su `Dispose`; los IDs ImGui son estables vía labels `##id` y `PushID`.
2. **`ImGuiImage` — fuentes y aspect ratio**: el componente renderiza PNG (`GetOrLoadTexture`), SVG (`capi.Gui.LoadSvg` rasterizado en buckets 24–768 px según tamaño×2, tint horneado en el raster vía el parámetro color de `LoadSvg`) e ítems del juego (`GetTextureAtlasPosition`, igual que los slots vanilla del inventario). El aspect ratio se conserva **siempre**: `Contain` (letterbox dentro de la caja) o `Cover` (rellena la caja recortando UVs), alineación configurable 0..1. No existe modo stretch.
3. **Caché de texturas**: `ImGuiTextureCache` (propiedad del diálogo) cachea PNG/SVG por clave (asset, bucket, color); los fallos se cachean como miss y se registran una sola vez en el log — nunca se reintenta cada frame; la caché se limpia al evento `ReloadTextures`. Los ítems no se cachean (la consulta al atlas es barata y cambia con la variante/atributos del stack).
4. **Estilo vanilla**: se usa el `defaultstyle` de VSImGui (fuentes vanilla, marcos marrones). Prohibido empujar el estilo dark de ImGui. Los acentos propios del diálogo (Accent/Highlight/Muted/Positive/Dirty) son `Vector4` pasados como tint/opciones a los componentes, no estilos globales.
5. **Dependencia**: `vsimgui` ≥ 1.2.7, solo cliente (`"vsimgui": "1.2.7"` en el `modinfo.json` de ambos mods). Las referencias a `VSImGui.dll`/`ImGui.NET.dll` son `Private=false` desde `modules/setting/libs/` (Setting.props + SeraphSettingLib.csproj): las dlls **no** se empaquetan en los zip; las aporta el mod vsimgui en runtime.
6. **Ubicación de componentes**: los componentes que usa el diálogo de ajustes viven en `modules/setting/src/UI/` porque `SeraphSettingLib.csproj` compila en solitario (tests `Setting.Tests`) únicamente `modules/setting/src`. Cuando un componente tenga consumidores fuera del setting, se reubica a `modules/ui` en su propia mini-fase (P2), sin romper el build standalone.
7. **Fallbacks**: si un asset SVG/PNG no carga, el componente devuelve `false` y el llamante decide el fallback (p. ej. los iconos draw-list `DrawGlobeIcon`/`DrawResetIcon` se conservan como respaldo del diálogo de ajustes; el logo de tarjeta cae a las iniciales del mod).

## P0 — Fundación

- [x] Componente `ImGuiImage` (`modules/setting/src/UI/ImGuiImage.cs`): `DrawPng`/`DrawSvg`/`DrawItem` (cursor) y `DrawPngRect`/`DrawSvgRect`/`DrawItemRect` (rect), `ImGuiImageFit {Contain, Cover}`, alineación y tint configurables, `ComputeFit` puro.
- [x] `ImGuiTextureCache`: caché PNG/SVG con limpieza en `ReloadTextures` y fallos cacheados + log.
- [x] Iconos Tabler guardados tal cual: `assets/seraphsettinglib/textures/icons/world.svg`, `info-square.svg`, `book-2.svg`; incluidos en ambos zip vía Content en `Setting.props` (dominio `seraphqol:textures/icons/...`).
- [ ] Resto de componentes base (botón, panel, inputs, texto) según los consuma P1/P2 — no se crean en abstracto (cero código muerto).

## P1 — Diálogo de ajustes (hardcodeado → componentes)

- [x] Ayuda: cara del botón (?) = `info-square.svg` tintado `Muted`, tooltip al hover (sin despliegue en fila).
- [x] Globo: cara = `world.svg` tintado por estado (verde `Positive` si sigue/promueve el global, neutro si editable sin promover, apagado si no editable); fallback `DrawGlobeIcon` si el SVG falla.
- [x] Reset: cara = `book-2.svg` tintado naranja `Dirty` cuando el valor difiere del default; fallback `DrawResetIcon`.
- [x] Logo de tarjeta de mod: `DrawPng` Contain en caja 158×158 (aspect ratio real del logo, sin deformar); placeholders de iniciales si falla.
- [ ] Revisar hardcodes restantes del diálogo (tamaños 34×26, 30×24, anchos de sidebar/footer) y tokenizarlos como constantes/estilo del componente cuando P3 defina tokens.

## P2 — Componentes sueltos (inventario `to-migration.md` §2 + diálogos de mods)

- [ ] `SvgIconButton` (seraph-qol) → componente ImGui sobre `ImGuiImage` (SVG con tint).
- [ ] `InventoryButtonsComposer` (botones de inventario vanilla).
- [ ] `HandbookFillButtonComponent`.
- [ ] Menús radiales: `GuiDialogRadialQuickSwap`, `GuiDialogRadialToolMode`, `RadialRenderHelper`.
- [ ] `CompassHudRenderer` (HUD brújula).
- [ ] `GuiDialogTraderDirectory` (comerciantes).
- [ ] `GuiDialogAlloyCalculator` y `GuiDialogBloomeryCalculator` (seraph-qol).
- [ ] HUDs con Cairo crudo: `SlotIndicatorRenderer`, `AnimalSexIndicatorRenderer`, `BeehiveAlertRenderer`, `GroundItemHighlightRenderer`, `ItemActivityCardRenderer`.
- [ ] Reubicar a `modules/ui` los componentes de `modules/setting` que tengan consumidores fuera del diálogo de ajustes (decisión 6).

## P3 — Tema y métricas (`to-migration.md` §2.2/§2.3)

- [ ] Tokens de color/fuente de `SystemUITheme` consumidos por los componentes ImGui (pushes de estilo locales): eliminar los hardcodes §2.2 (`ItemActivityCardRenderer` 14f; `SvgIconButton` colores/13f; `InventoryButtonsComposer` paleta + `#9F6833`; `SlotIndicatorRenderer` `#9BAC7F`; fuentes propias en `CompassHudRenderer`/`BeehiveAlertRenderer`/`GroundItemHighlightRenderer`/`RadialRenderHelper`; Cairo crudo en `AnimalSexIndicatorRenderer`).
- [ ] `LayoutMetrics`/tokens para las métricas mágicas §2.3 (brújula `56.0*scale`/`10.0`, margen estático + transpiler sobre `GuiStyle.DialogToScreenPadding`, ancho 220 del handbook, bounds fijos en composer/diálogos).

## P4 — Naming (`to-migration.md` §2.1)

- [ ] Unificar naming `SeraphUI` (AssemblyName) / `SystemUI` (RootNamespace) de `modules/ui`.
- [ ] Comprobar el guard `LegacyModGuard` (§1.4 de `to-migration.md`) antes de retirar el mod legacy `seraphui` — no borrar el guard sin confirmar que el mod legacy ya no se distribuye.

## Verificación por fase

- `dotnet build` SeraphSettingLib + SeraphQoL + Comerciantes: 0 warnings / 0 errores.
- `dotnet test VintageStoryMods.sln --no-restore -m:1` completo en verde.
- `scripts/package-mods.ps1 -BuildOnly`: solo `seraphqol.zip` + `tradersoverhaul.zip`, sin dlls de ImGui empaquetadas.
- Retest manual en partida con `vsimgui` habilitado: Ctrl+Alt+O, iconos con tintes por estado, logos sin deformar, look vanilla.
