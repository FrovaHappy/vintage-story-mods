# Task: Brújula HUD minimalista en Seraph QoL

- **Origen:** `mods/seraph-qol` (`seraphqol`). Referencia de comportamiento: MinimalCompass `1.1.5` (solo lectura; código MPL-2.0, no se copia).
- **Estado:** `completed` (implementado; prueba visual en juego confirmada por el usuario)
- **Tamaño:** Sustancial / Cliente (`mods/seraph-qol`, `tests/SeraphQoL.Tests`)
- **Archivos clave:**
  - `mods/seraph-qol/src/Compass/CompassModels.cs`
  - `mods/seraph-qol/src/Compass/CompassGeometry.cs`
  - `mods/seraph-qol/src/Compass/CompassPlanner.cs`
  - `mods/seraph-qol/src/Compass/CompassHudRenderer.cs`
  - `mods/seraph-qol/src/Patches/SeraphQoLCompassPatches.cs`
  - `mods/seraph-qol/src/Visuals/BeehiveAlertRenderer.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
  - `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
  - `mods/seraph-qol/assets/seraphqol/textures/compass/direction-marker.svg`
  - `mods/seraph-qol/publisher/description.html`
  - `mods/seraph-qol/publisher/metadata.md`
  - `mods/seraph-qol/publisher/screenshots/07-compass-hud.jpg`
  - `mods/seraph-qol/publisher/screenshots/README.md`
  - `mods/seraph-qol/changelogs/unreleased.md`
  - `tests/SeraphQoL.Tests/CompassPlannerTests.cs`
  - `tests/SeraphQoL.Tests/SeraphQoLConfigTests.cs`

## Objetivo y Alcance

Agregar a **Seraph QoL** una brújula HUD cliente, sin fondo, anclada a la parte superior de la pantalla y fiel al mockup aprobado:

- Línea horizontal fina color dorado pálido con punta de flecha en ambos extremos.
- Marcas en forma de diamante en las ocho direcciones (N, NE, E, SE, S, SW, W, NW), con etiqueta en mayúsculas encima de la línea.
- Iconos de los waypoints del mapa proyectados sobre la franja, debajo de la línea, usando el icono y color reales de cada waypoint.
- Distancia en metros debajo del icono del waypoint más cercano al centro de la pantalla, con el formato `512m`.
- Sin fondo, sin nombres de waypoint y sin marcador de jugador separado: el `@` verde del mockup es un icono de waypoint (`spiral`), no un indicador de jugador.
- La marca de cardinalidad se carga desde un SVG propio; no se usan PNG para direcciones.
- El **Beehive HUD** se reubica al centro inferior, por encima de la barra rápida, para liberar la zona superior y respetar el mockup.
- El HUD vanilla de bloque/entidad se desplaza hacia abajo mediante un transpiler Harmony acotado, para que la brújula pueda quedar en la posición del mockup sin solaparse.
- Configurable en ConfigLib; sin cambios de servidor, red ni política de mundo.

### Fuera de alcance (decidido)

- No se agrega soporte para waypoints compartidos de **Cartographer** en esta fase; solo `ownWaypoints`.
- No se dibujan nombres de waypoint, retículo central, marcador de jugador ni fondo/panel.
- No se agregan paquetes ProtoBuf, sincronización, permisos ni ajustes de servidor.
- No se modifica `version` en `modinfo.json`; el changelog `unreleased.md` es la fuente y el bump se hace al publicar.
- No se usa Harmony para mover el HUD de bloque con un parche de método completo: solo un transpiler de una instrucción.

## Diseño cerrado

### Geometría (escala 1.0, antes de `GuiElement.scaled`)

```text
labelY  = lineY - 22 * scale      centro de la etiqueta sobre la marca
lineY   = max(CompassVerticalOffset + 22 * (scale - 1), 30 * scale + 2)
iconY   = lineY + 22 * scale      centro del icono de waypoint
distY   = lineY + 42 * scale      centro del texto de distancia
```

- La compensación `22 * (scale - 1)` mantiene la etiqueta a la misma distancia del borde superior al cambiar `CompassScale`.
- El mínimo `30 * scale + 2` cubre las `22 * scale` de separación de la etiqueta más media altura de texto (`~8 * scale`) y 2 px de holgura; evita que la etiqueta se recorte con `CompassVerticalOffset` bajo y escala alta.
- `CompassGeometry.ComputeLineY(offset, scale)` centraliza esta fórmula y la comparten el renderer y `SeraphQoLCompassPatches`, para que el margen del HUD de bloque nunca diverja de la posición real de la brújula.
- Franja útil: `margin = frameWidth * (CompassHorizontalMargin / 100)`, `stripLeft = margin + 10 * scale`, `stripRight = frameWidth - margin - 10 * scale`, `stripWidth = stripRight - stripLeft`. El margen es un porcentaje del ancho de pantalla por lado.
- Con el default `CompassHorizontalMargin = 25` y `scale = 1`, la línea mide `frameWidth / 2 - 20` px lógicos (940 px en una pantalla de 1920).
- Si `stripWidth < 120 * scale`, no se dibuja la brújula en ese frame.
- Cada dirección fija usa la misma proyección que los waypoints: el diamante se dibuja centrado en `x` sobre `lineY` y la etiqueta centrada en `x` sobre `labelY`, solo si `Abs(SignedDelta(bearing, heading)) <= span / 2`.
- Línea: `2 px` dorada con contorno oscuro de `1 px`; puntas de flecha de `12 × 9 px` en ambos extremos, apuntando hacia afuera.
- Diamante: `12 × 17 px`, cargado desde `direction-marker.svg`, centrado en la línea.
- Etiqueta: fuente estándar de la UI en negrita, `16 px`, relleno dorado y contorno oscuro.
- Icono de waypoint: `20 px`, sombra negra desplazada `1.5 px`, teñido con `Waypoint.Color`.
- Distancia: fuente estándar en negrita, `16 px`, blanco con sombra negra.

### Paleta

- Dorado principal: `#F2DCA0` (`0.949, 0.863, 0.627`).
- Dorado brillante: `#FFE8AE` (`1.000, 0.910, 0.682`).
- Contorno oscuro: `#2B1F12` con alpha `0.95`.
- Distancia: `#F2F2F2` con sombra negra.
- Iconos: color ARGB del waypoint; si es `0` o su alpha es `0`, dorado principal.

### Assets de cardinalidad

- Un único SVG `assets/seraphqol/textures/compass/direction-marker.svg` con `viewBox="0 0 20 28"`:
  - Rombo: `M10 1 L19 14 L10 27 L1 14 Z`.
  - Relleno blanco; el renderer lo tiñe con el mismo dorado de la línea (`#F2DCA0`) para que ambos coincidan. Contorno `#2B1F12` de `1.5 px`, unión redondeada.
- El SVG se carga una sola vez con `capi.Gui.LoadSvg(new AssetLocation("seraphqol", "textures/compass/direction-marker.svg"), w, h)` (`w = (int)GuiElement.scaled(64)`, `h = (int)GuiElement.scaled(90)`) y se dibuja escalado con `CompassScale`; no se regenera al cambiar la escala. `IGuiAPI.LoadSvg` fue verificado en 1.22.7 y devuelve `LoadedTexture`.
- Se reutiliza para las ocho direcciones; la dirección se distingue por la etiqueta de texto, no por el asset.
- Las letras (`N`, `NE`, `E`, …) se renderizan como texto Cairo localizado desde `compass-dir-*`, no dentro del SVG, para evitar cuatro juegos de assets (en/es/ru).
- La línea, las puntas de flecha y las marcas de cardinalidad no usan PNG: la línea/flechas son Cairo procedural y el diamante es SVG. Los iconos de waypoint provienen del juego y pueden ser SVG o PNG; no son parte de los indicadores de cardinalidad.

### Proyección angular

- `heading = NormalizeDegrees(180 - CameraYawDeg)`, con `CameraYaw` en radianes (`0` = sur, `π` = norte).
- `span = Clamp(fovDeg + 21, 40, 180)`, con `fovDeg` de `capi.Settings.Int["fieldOfView"]`; si falta o es inválido, `70`.
- `x = centerX + (SignedDeltaDegrees(bearing, heading) / span) * stripWidth`.
- `SignedDeltaDegrees(a, b) = NormalizeDegrees(a - b)` ajustado a `[-180, 180)`; por eso `SignedDeltaDegrees(bearing, heading)` es positivo hacia la derecha de la pantalla y negativo hacia la izquierda.
- Rumbo de waypoint: `NormalizeDegrees(180 - Atan2(dx, dz) * 180 / π)`, con `dx = wp.X - player.X` y `dz = wp.Z - player.Z`.
- Distancia: euclidiana 3D, redondeada con `MidpointRounding.AwayFromZero` a metros enteros.
- Solo se dibujan elementos cuyo `Abs(delta) <= span / 2`; no se fijan al borde.
- No hay anti-solapamiento entre etiquetas: la separación angular mínima es 45°; con el ancho útil mínimo de `120 * scale` y `span` máximo de 180°, los centros quedan a `30 * scale` px, suficiente para etiquetas de hasta dos letras a `14 * scale` px.

### Selección de la distancia

- Se muestra una sola etiqueta de distancia, debajo del icono del waypoint elegido.
- Umbral de centrado: solo los waypoints con `Abs(delta) <= 6°` son candidatos; si ninguno cae dentro, no se dibuja distancia.
- Elige el candidato con menor `Abs(delta)`; desempate por menor distancia al jugador.
- El texto se centra bajo el icono del waypoint elegido y se recorta horizontalmente dentro de la pantalla: `x = Clamp(waypointX - width / 2, 4, frameWidth - width - 4)`.
- La etiqueta se dibuja después de todos los iconos, para quedar por encima.
- Si `CompassShowWaypoints` es `false`, no se calcula ni se dibuja distancia.

### Fuente de waypoints

- `WorldMapManager.MapLayers.OfType<WaypointMapLayer>().FirstOrDefault()`.
- Se usa `ownWaypoints`; se filtran los no fijados cuando `CompassShowUnpinned` está desactivado.
- `CompassMaxWaypointDistance > 0` descarta waypoints más lejanos, incluidos los fijados; `0` significa sin límite.
- Iconos desde `layer.texturesByIcon` (campo público en 1.22.7), cacheados por código de icono.
- Si `texturesByIcon` es `null`, se llama una vez a `layer.reloadIconTextures()` (método público) para inicializarlo desde `WaypointIcons`.
- Si falta un código concreto, se invoca la fábrica `layer.WaypointIcons[code]()` y se agrega el `LoadedTexture` resultante a `texturesByIcon`; si tampoco existe la fábrica, se usa un círculo dorado procedural.
- No se usa reflexión. La ruta de compatibilidad si `texturesByIcon` no estuviera disponible es la fábrica pública de `WaypointIcons`, no `AccessTools`.
- Las texturas de `texturesByIcon` son propiedad del layer: el renderer no las libera; solo libera las texturas propias. La caché local de iconos se limpia en `InvalidateWaypoints()` porque `reloadIconTextures` puede reemplazar y liberar las texturas del layer.
- Orden de dibujo: distancia descendente, para que los waypoints cercanos queden delante.
- Snapshot: se copian posición, icono, color y `Pinned` a una lista propia usando una copia estable de `ownWaypoints` (índice o `ToArray()`), para evitar mutaciones concurrentes; se invalida desde `SeraphQoLModSystem.OnWaypointLayerRebuilt` (postfix existente de `RebuildMapComponents`) y se refresca como respaldo cada `1000 ms`.
- El snapshot se reconstruye como máximo una vez por segundo; la copia puede asignar memoria una vez por refresco, nunca por frame.
- Si no hay `WorldMapManager` o `WaypointMapLayer`, se dibujan solo las direcciones; no se lanza excepción.

### Convivencia con otros HUD

- **Beehive HUD:** se reubica del centro superior al centro inferior, por encima de la barra rápida. Se define `iconBottom = frameHeight - GuiElement.scaled(120)` y `centerY = iconBottom - iconSize / 2`, de modo que el borde inferior del icono quede siempre a `120` unidades GUI del fondo, incluso con `BeehiveAlertIconSize = 96`. El pulso se mantiene centrado en el icono y la distancia opcional pasa a dibujarse **encima** del icono, con el borde superior de la textura en `labelY = centerY - iconSize / 2 - gap - textureHeight`, para no invadir la barra rápida. `RenderDistance` recibe `iconTop` en lugar de `iconBottom` y dibuja con `labelY = iconTop - gap - textureHeight`.
- **HUD de bloque/entidad:** `SeraphQoLCompassPatches` aplica un transpiler acotado sobre `HudElementBlockAndEntityInfo.ComposeBlockInfoHud` que sustituye únicamente la carga de `GuiStyle.DialogToScreenPadding` (`ldsfld`) por `ldsfld CompassBlockInfoTopMargin`.
- `CompassBlockInfoTopMargin = EnableCompass ? CompassGeometry.ComputeLineY(CompassVerticalOffset, CompassScale) + 56 * CompassScale : 10.0`. Con los valores por defecto (`lineY = 72`, `scale = 1`) vale `128` unidades GUI, por debajo de la distancia; con la brújula desactivada vuelve a `10` (valor vanilla de `GuiStyle.DialogToScreenPadding`).
- El margen no depende de `CompassShowWaypoints` ni de `CompassShowDistance`: reserva siempre el espacio completo para evitar saltos del HUD al alternar esos ajustes.
- `SeraphQoLModSystem` recalcula `CompassBlockInfoTopMargin` al cargar la config (antes de aplicar el transpiler), en `OnClientConfigLibSettingChanged` cuando cambia `EnableCompass`, `CompassVerticalOffset` o `CompassScale`, y en `OnClientConfigLibSaved`.
- El nuevo margen se aplica en la próxima recomposición del HUD de bloque/entidad (al mirar otro bloque u otra entidad); no se fuerza un refresco inmediato ni se tocan campos privados del HUD.
- El transpiler se registra con `_harmony.CreateClassProcessor(typeof(SeraphQoLCompassPatches)).Patch()` dentro del bloque existente `if (!Harmony.HasAnyPatches(sideId))` y de `if (_isClient)`, después de `SeraphQoLHandbookPatches`.
- Antes de registrar, se inspecciona `Harmony.GetPatchInfo(AccessTools.Method(typeof(HudElementBlockAndEntityInfo), "ComposeBlockInfoHud"))`; si el método no existe, si `GetPatchInfo` devuelve algún transpiler ajeno o si otro mod ya lo parcheó, se omite el transpiler y se registra un warning. La brújula sigue funcionando con el offset configurado.
- Si se detecta **MinimalCompass** cargado, se registra un warning adicional de posible solapamiento; no se desactiva la brújula ni se depende de ese mod.
- El jugador puede ajustar `CompassVerticalOffset` entre `32` y `400` unidades GUI si prefiere otra posición.

### Configuración cliente

| Clave | Tipo | Default | Rango | ConfigLib |
| --- | --- | --- | --- | --- |
| `EnableCompass` | bool | `true` | — | `boolean` |
| `CompassShowOrdinals` | bool | `true` | — | `boolean` |
| `CompassShowWaypoints` | bool | `true` | — | `boolean` |
| `CompassShowDistance` | bool | `true` | — | `boolean` |
| `CompassShowUnpinned` | bool | `false` | — | `boolean` |
| `CompassMaxWaypointDistance` | int | `0` | `0..100000` | `integer`, step `500` |
| `CompassVerticalOffset` | int | `72` | `32..400` | `integer`, step `1` |
| `CompassHorizontalMargin` | int | `25` | `0..45 (%)` | `integer`, step `1` |
| `CompassScale` | double | `1.0` | `0.6..2.0` | `float`, step `0.05` |
| `CompassOpacity` | double | `0.92` | `0.2..1.0` | `float`, step `0.05` |

Las diez propiedades se agregan al final de `SeraphQoLClientConfig`, en una sección comentada `// Fase 4: Brújula HUD`, con los defaults de la tabla.

Constantes nuevas en `SeraphQoLClientConfig`:

- `MinCompassVerticalOffset = 32`, `MaxCompassVerticalOffset = 400`.
- `MinCompassHorizontalMargin = 0`, `MaxCompassHorizontalMargin = 45` (porcentaje por lado).
- `MinCompassMaxWaypointDistance = 0`, `MaxCompassMaxWaypointDistance = 100000`.
- `MinCompassScale = 0.6`, `MaxCompassScale = 2.0`.
- `MinCompassOpacity = 0.2`, `MaxCompassOpacity = 1.0`.

`Normalize()` aplica los límites y trata `NaN` en `CompassScale`/`CompassOpacity` con los defaults `1.0`/`0.92`. `ApplySetting` expone las diez claves: booleanos con `ConfigValueParser.TryBool`; enteros con `TryInt` + `Normalize()`; dobles con `TryDouble` + `Normalize()`.

Semántica cerrada de los ajustes:

- `EnableCompass = false` desactiva la brújula y devuelve el margen del HUD de bloque a `10` (vanilla).
- `CompassShowOrdinals = false` dibuja solo `N`, `E`, `S`, `W`; las diagonales se omiten.
- `CompassShowWaypoints = false` oculta iconos y distancia, pero mantiene línea y direcciones.
- `CompassShowDistance = false` oculta solo la etiqueta de distancia.
- `CompassShowUnpinned = false` muestra solo waypoints con `Pinned = true`.
- `CompassMaxWaypointDistance = 0` no limita; un valor mayor filtra por distancia 3D.
- `CompassVerticalOffset` controla `lineY`; `CompassHorizontalMargin` es el porcentaje del ancho de pantalla libre a cada lado de la línea.
- `CompassScale` multiplica todos los tamaños; `CompassOpacity` multiplica el alpha de todos los elementos.

### ConfigLib y localización

- Nueva sección `seraphqol:config-section-compass` con peso `13.950` (separador), entre Beehive HUD (`13.900`) y Server Policies (`14.000`).
- Diez ajustes con pesos `13.951`, `13.955`, `13.959`, `13.963`, `13.967`, `13.971`, `13.975`, `13.979`, `13.983`, `13.987`; todos con `clientSide: true`.
- Título `14. Compass HUD` en `en`, `14. Brújula HUD` en `es-es`/`es-419`, `14. Компас (HUD)` en `ru`.
- Solo se renumeran los títulos de sección posteriores en los cuatro idiomas, preservando el texto traducido: Server Policies `15`, Fauna `16`, Stack Sizes `17`, Backpacks `18`, AutoLoot & Loot `19`, Debug `20`.
- Claves nuevas en `en`, `es-es`, `es-419`, `ru`:
  - `config-section-compass`.
  - `config-enable-compass`, `config-enable-compass-comment`.
  - `config-compass-show-ordinals`, `config-compass-show-ordinals-comment`.
  - `config-compass-show-waypoints`, `config-compass-show-waypoints-comment`.
  - `config-compass-show-distance`, `config-compass-show-distance-comment`.
  - `config-compass-show-unpinned`, `config-compass-show-unpinned-comment`.
  - `config-compass-max-waypoint-distance`, `config-compass-max-waypoint-distance-comment`.
  - `config-compass-vertical-offset`, `config-compass-vertical-offset-comment`.
  - `config-compass-horizontal-margin`, `config-compass-horizontal-margin-comment`.
  - `config-compass-scale`, `config-compass-scale-comment`.
  - `config-compass-opacity`, `config-compass-opacity-comment`.
  - `compass-dir-n`, `compass-dir-ne`, `compass-dir-e`, `compass-dir-se`, `compass-dir-s`, `compass-dir-sw`, `compass-dir-w`, `compass-dir-nw`.
  - `compass-distance` (`{0}m`).
- En `ru` las etiquetas usan cirílico (`С`, `СВ`, `В`, `ЮВ`, `Ю`, `ЮЗ`, `З`, `СЗ`); el resto conserva las letras latinas del mockup.

### Renderer y ciclo de vida

- `CompassHudRenderer : IRenderer`, `RenderOrder = 0.5`, `RenderRange = 10`, registrado en `EnumRenderStage.Ortho` con el nombre `seraphqol-compass`.
- No dibuja si `capi.HideGuis` es `true`, si `WorldMapManager.IsOpened` es `true` o si no hay jugador/mundo; en ese caso solo limpia el estado de animación necesario.
- `fovDeg` se lee de `capi.Settings.Int["fieldOfView"]` (verificado en 1.22.7); si falta o es inválido, `70`.
- El idioma se lee de `capi.Settings.String["language"]` (verificado en 1.22.7).
- Texturas propias cacheadas:
  - Línea + flechas: se regenera cuando cambia el ancho útil o `CompassScale`.
  - Etiquetas: una textura por dirección; se regeneran cuando cambia `CompassScale` o el idioma.
  - Distancia: se regenera solo cuando cambia el metro redondeado o `CompassScale`.
  - Fallback de icono: círculo dorado procedural, cacheado una vez.
  - SVG de diamante: una sola carga a `(int)GuiElement.scaled(64) × (int)GuiElement.scaled(90)`; se recarga si cambia la escala de GUI.
- Por frame solo se dibujan quads con `Render2DTexturePremultipliedAlpha`; sin LINQ, sin `new` de listas y reutilizando `Vec4f`.
- `InvalidateWaypoints()` marca el snapshot como sucio y limpia la caché local de iconos; `Reset()` limpia snapshot, cachés y texturas propias; `Dispose()` libera todas las texturas propias.
- El renderer se desregistra y libera en el `Dispose` de `SeraphQoLModSystem`, junto a `_beehiveAlertRenderer`.

### Documentación y publisher

- `publisher/description.html`: nueva fila **Compass HUD** con una descripción breve en inglés: línea dorada minimalista, flechas hacia afuera, marcas de diamante para cardinales/ordinales, iconos de waypoint debajo de la línea y distancia del waypoint centrado; sin fondo, sin nombres y sin marcador de jugador. Ajustar la fila del **Beehive HUD** para decir que ahora está fijo abajo al centro, sobre la barra rápida.
- `publisher/metadata.md`: agregar la brújula a la lista de features y a la descripción corta si entra en los 150 caracteres; actualizar la mención del Beehive HUD. No cambiar dependencias, `Side`, versión de juego ni idiomas.
- `publisher/screenshots/README.md`: agregar la entrada 7 con el nombre `07-compass-hud.jpg` y una descripción de la brújula en juego.
- `changelogs/unreleased.md`: agregar una entrada en `### Added` para `CompassHudRenderer`/`CompassPlanner` y actualizar la entrada de `### Changed` del Beehive HUD de “top-center” a “bottom-center, above the hotbar”.
- La captura debe ser 16:9, sin HUD de debug, mostrando la línea, etiquetas, al menos un waypoint con icono y una distancia en metros (p. ej. `512m`).

### Riesgos y mitigaciones

- **Conflicto de transpiler con otro mod de HUD:** se detecta antes de parchear; si existe, se omite, se avisa por consola y la brújula sigue funcionando con `CompassVerticalOffset` manual.
- **Cambio de API de iconos (`texturesByIcon`):** se usa la fábrica pública de `WaypointIcons` como respaldo; no se agrega reflexión.
- **Diferencia de escala entre el mockup y el juego:** el mockup es referencial; `CompassVerticalOffset`, `CompassHorizontalMargin` y `CompassScale` permiten ajustar sin recompilar.
- **Recorte de etiquetas en escalas altas:** `lineY` tiene un mínimo calculado (`30 * scale + 2`) para que la etiqueta nunca salga de pantalla.
- **Solapamiento entre iconos de waypoint:** se acepta; no se agrega clustering ni anti-solapamiento en esta fase. El orden por distancia mantiene los cercanos delante.
- **Rendimiento:** snapshot cada 1 s, texturas cacheadas y ningún LINQ/asignación de listas por frame.

## Checklist de Ejecución

- [x] 0. Exploración de MinimalCompass `1.1.5`, API de `WaypointMapLayer`/`Waypoint` (`texturesByIcon` público, `WaypointIcons` como fábricas), render `EnumRenderStage.Ortho`, transpiler de `ComposeBlockInfoHud`, convenciones de ConfigLib, i18n y pruebas del repo.
- [x] 1. Contratos y dominio puro: `CompassModels.cs` (`CompassDirection`, `CompassWaypointCandidate`, `CompassWaypointPlacement`, `CompassPlan`), `CompassGeometry.cs` (`ComputeLineY`, `ComputeHorizontalStrip`) y `CompassPlanner.cs` (`NormalizeDegrees`, `SignedDeltaDegrees`, `BearingFromCameraYaw`, `BearingToPoint`, `VisibleSpanDegrees`, `ProjectX`, `FillPlacements`, `SelectCenterWaypoint`, `RoundDistance`).
- [x] 2. Pruebas TDD en `CompassPlannerTests.cs` con casos concretos:
  - `NormalizeDegrees(-10) == 350`, `NormalizeDegrees(370) == 10`.
  - `SignedDeltaDegrees(350, 10) == -20`, `SignedDeltaDegrees(10, 350) == 20`.
  - `BearingFromCameraYaw(0) == 180`, `π/2 == 90`, `π == 0`, `3π/2 == 270`.
  - `BearingToPoint(0, -1) == 0` (norte), `(1, 0) == 90` (este), `(0, 1) == 180` (sur), `(-1, 0) == 270` (oeste).
  - `VisibleSpanDegrees(70) == 91`, `VisibleSpanDegrees(0) == 40`, `VisibleSpanDegrees(200) == 180`.
  - `ProjectX` centrado, borde derecho y fuera de span.
  - `SelectCenterWaypoint` elige el menor `Abs(delta)` dentro de `6°`, desempata por distancia y devuelve `null` si no hay ninguno.
  - `RoundDistance(512.4) == 512`, `RoundDistance(512.5) == 513`.
- [x] 3. Config cliente y pruebas: propiedades, constantes, `Normalize()` (incluido `NaN`) y `ApplySetting`; `SeraphQoLConfigTests` cubre defaults, límites y cada clave.
- [x] 4. Asset SVG `direction-marker.svg` y renderer `CompassHudRenderer` con cachés de línea/flechas, etiquetas, distancia, fallback y diamante; iconos de waypoint desde `texturesByIcon` (con fábricas de `WaypointIcons` como respaldo); sin asignaciones ni LINQ por frame.
- [x] 5. Integración en `SeraphQoLModSystem`: campo `_compassRenderer`, registro en `EnumRenderStage.Ortho` dentro de `StartClientSide`, `Reset()` en `LeaveWorld`, `InvalidateWaypoints()` desde `OnWaypointLayerRebuilt` y desregistro/`Dispose()` en `Dispose`.
- [x] 6. Reubicar `BeehiveAlertRenderer` al centro inferior (`iconBottom = frameHeight - scaled(120)`, `centerY = iconBottom - iconSize / 2`) con distancia encima del icono; actualizar textos de publisher/changelog.
- [x] 7. `SeraphQoLCompassPatches`: transpiler acotado de `ComposeBlockInfoHud`, campo estático `CompassBlockInfoTopMargin`, registro condicional desde `Start`, detección de parches ajenos y actualización del margen al cambiar `EnableCompass`, `CompassVerticalOffset` o `CompassScale`.
- [x] 8. ConfigLib, localización en los cuatro idiomas y renumeración de títulos de sección.
- [x] 9. Documentación: nueva fila de brújula en `publisher/description.html`, actualización de la fila del Beehive HUD, `publisher/metadata.md`, `publisher/screenshots/README.md` y `changelogs/unreleased.md` (la captura `07-compass-hud.jpg` queda pendiente de captura manual en juego).
- [x] 10. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1` y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` pasaron; prueba visual en juego confirmada por el usuario (escala, resolución, convivencia con Beehive/block info, conflicto de transpiler). La revisión Zero Dead Code se cubre en la revisión general del repo.

## Notas de Continuidad / Decisiones

- El `@` verde del mockup se interpreta como icono de waypoint `spiral`; no se agrega un marcador de jugador ni un retículo central.
- La distancia se muestra solo para el waypoint más centrado, no para todos, y solo si está dentro de `6°` del centro; se dibuja debajo de su icono, como en el mockup.
- La franja no tiene fondo ni nombres de waypoint; solo línea, marcas, etiquetas, iconos y distancia.
- El HUD de bloque/entidad se mueve con un transpiler Harmony acotado de una sola instrucción; si otro mod ya lo parcheó, se omite y se avisa por consola. No se usa un parche de método completo.
- El diamante de cardinalidad es un SVG reutilizable; las letras son texto Cairo localizado. La línea y las flechas son procedurales. No se usan PNG para línea, flechas ni marcas de cardinalidad; los iconos de waypoint son assets del juego.
- El Beehive HUD deja el centro superior y pasa al centro inferior sobre la barra rápida; el borde inferior del icono queda a `120` unidades GUI del fondo y su distancia opcional se dibuja encima del icono.
- La feature es exclusivamente cliente: no hay paquetes ProtoBuf, política de servidor ni permisos nuevos.
- Los iconos de waypoint se obtienen de `texturesByIcon` (público) y se cachean; si falta un código se usa la fábrica de `WaypointIcons`. Las texturas propias se liberan en `Reset()`/`Dispose()` y las del juego no.
- Rendimiento: snapshot de waypoints invalidado por `RebuildMapComponents` y refresco de respaldo cada 1 s; texturas regeneradas solo por cambio de escala, ancho, idioma o distancia; buffers y `Vec4f` reutilizados.
- El mockup es una referencia visual, no una captura a escala: las posiciones exactas se validan en juego y se ajustan con `CompassVerticalOffset`, `CompassHorizontalMargin` y `CompassScale`.
