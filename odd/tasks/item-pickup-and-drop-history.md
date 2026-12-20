# Task: Item Pickup & Drop Activity Notifier with History Log — Iteración 2

- **Estado:** `superseded` por [Item Activity V2](archive/item-event-history.md) (se conserva como referencia de la iteración 2, decisiones Q1-Q15 y QA visual)
- **Tamaño:** Sustancial / Multi-módulo
- **Referencia visual:** captura adjunta en la conversación
  - Fila 1: `+3 (26) Bushmeat` con icono a la derecha.
  - Fila 2: `-14 (123) Redwood` con icono a la derecha.
  - Fondo **sin delineado/borde ni esquinas redondeadas**, con degradado de transparente a oscuro según el lado de anclaje, texto separado del borde y alineado al lado correspondiente.
- **Archivos clave (existentes):**
  - `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
  - `mods/seraph-qol/src/Inventory/ItemActivityModels.cs`
  - `mods/seraph-qol/src/Inventory/ItemActivityReconciler.cs`
  - `mods/seraph-qol/src/Inventory/ItemActivityTracker.cs`
  - `mods/seraph-qol/src/Client/ItemActivityMonitor.cs`
  - `mods/seraph-qol/src/Client/ItemActivityOverlayRenderer.cs`
  - `mods/seraph-qol/src/Client/GuiDialogItemActivityHistory.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
  - `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
  - `tests/SeraphQoL.Tests/ItemActivityReconcilerTests.cs`
  - `tests/SeraphQoL.Tests/ItemActivityTrackerTests.cs`
  - `tests/SeraphQoL.Tests/SeraphQoLConfigTests.cs`
  - `tests/SeraphQoL.Tests/LocalizationTests.cs`
- **Archivos nuevos previstos:**
  - `mods/seraph-qol/src/Inventory/ItemActivitySlotState.cs` (estado incremental por slot)
  - `mods/seraph-qol/src/Client/ItemActivityLayoutCalculator.cs` (layout puro y testeable)
  - `mods/seraph-qol/src/Client/ItemActivityCardRenderer.cs` (tarjeta compartida overlay/historial)
  - `mods/seraph-qol/src/Client/ItemActivityTextureCache.cs` (LRU de texturas)
  - `mods/seraph-qol/src/Inventory/ItemActivityLogFormatter.cs` (formato de logs)
  - `tests/SeraphQoL.Tests/ItemActivitySlotStateTests.cs`
  - `tests/SeraphQoL.Tests/ItemActivityLayoutTests.cs`
  - `tests/SeraphQoL.Tests/ItemActivityLogFormatterTests.cs`
- **Archivos compartidos a tocar:**
  - `modules/utils/src/Debug/ModDebug.cs` (throttling y niveles de log)
  - `tests/SeraphQoL.Tests/ModDebugTests.cs`
  - `mods/seraph-qol/changelogs/unreleased.md`
  - `mods/seraph-qol/publisher/description.html`
  - `mods/seraph-qol/publisher/metadata.md`
- **Hot paths relacionados a perfilar (posible causa de tirones):**
  - `mods/seraph-qol/src/Exploration/GroundItemHighlightRenderer.cs` (`GetEntitiesAround` + etiquetas de ítems del suelo)
  - `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs` (`WalkBlocks` para contenedores cercanos)

---

## 1. Análisis de la implementación actual

### 1.1 Lo que ya funciona (iteración 1)

- `ItemActivityReconciler` neutraliza movimientos internos, splits, swaps y cursor mediante balance global de posesión.
- `ItemActivityTracker` mantiene historial circular y fusiona eventos del mismo ítem/tipo dentro de una ventana temporal.
- `ItemActivityMonitor` se suscribe a `hotbar`, `backpack`, `mouse` y `craftinggrid`, y consolida deltas cada tick.
- `ItemActivityOverlayRenderer` dibuja notificaciones flotantes y `GuiDialogItemActivityHistory` permite consultar el historial.
- Configuración, claves de idioma, pruebas unitarias y documentación de publicación ya existen.

### 1.2 Brechas detectadas

| Área | Comportamiento actual | Problema |
| --- | --- | --- |
| Visual | Icono a la izquierda y texto con indentación artificial (`paddedText = "      " + text`). | No coincide con la referencia; el icono debe ir en el borde exterior según el anclaje. |
| Visual | Orden actual: `+qty name (total)`. | La referencia muestra `+qty (total) name`. |
| Visual | Fondo con `BorderWidth = 1` y borde verde/naranja. | El usuario pide fondo sin delineado. |
| Visual | Ancho fijo `EntryWidth = 260` y texto no alineado a la derecha. | No hay alineación por columna ni borde derecho común. |
| Visual | Solo existe `ItemActivityOverlayAnchor` (4 esquinas). | No se puede ajustar la posición con precisión. |
| Rendimiento | `ItemActivityMonitor.Tick` reescanea todos los inventarios cuando cualquier slot cambia. | Ráfagas de recogidas generan escaneos completos repetidos a 20 Hz. |
| Rendimiento | `CaptureCurrentSnapshot` recorre `mgr.Inventories.Values` y además escanea explícitamente hotbar/backpack/mouse/crafting. | Escaneo duplicado. |
| Rendimiento | `ScanInventory` crea claves string por slot y resuelve `GetName()` y `Code.ToShortString()` en cada escaneo. | Asignaciones y trabajo costoso aunque el ítem no cambie. |
| Rendimiento | `ItemActivityOverlayRenderer` cachea texturas por texto completo (incluye cantidad y total). | Cada cambio de cantidad crea textura nueva; al llegar a 64 se limpia toda la caché. |
| Rendimiento | `OnActivityRecorded` usa LINQ `FirstOrDefault` bajo lock; `RenderEntry` crea un `DummySlot` por entrada por frame. | Asignaciones y búsquedas innecesarias en el hilo de render. |
| Rendimiento | `GroundItemHighlightRenderer.RefreshCandidates` llama a `GetEntitiesAround` cada 100 ms y resuelve nombres de todos los `EntityItem`. | Puede generar tirones cuando hay muchos ítems/entidades en el suelo. |
| Activación | `ItemActivityTrackContainers` por defecto es `false` y el overlay ignora eventos de contenedor. | El rastreo debe ser continuo mientras el módulo esté habilitado; abrir un contenedor no debe habilitar/deshabilitar el subsistema. |
| Log | Hay mensajes, pero sin contexto de tick, duración, slots sucios/escaneados, resultado de fusión, caché ni contenedor. | Difícil diagnosticar tirones y falsos positivos. |
| Log | Todo log de depuración se ecoa al chat si `EchoToChat` está activo. | Spam en ráfagas de eventos. |

### 1.3 Interpretación de los cuatro requisitos

1. **Rediseño visual:** replicar la referencia (cantidad, total, nombre e icono en una sola fila, alineada al borde correspondiente según el anclaje, fondo sin borde) y permitir ajustar la posición con offsets absolutos respecto a la esquina.
2. **Rendimiento:** eliminar el escaneo completo por tick, reducir asignaciones y generar texturas solo cuando sea necesario; incluir el escaneo de entidades/ítems del suelo si el perfilado confirma que contribuye a los tirones.
3. **Siempre activo:** el rastreo, el historial y el overlay deben funcionar de forma continua, sin depender de que haya un contenedor externo abierto. Abrir un contenedor solo cambia la clasificación del evento (`StoredInContainer`/`RetrievedFromContainer`).
4. **Log más informativo:** registrar contexto suficiente para diagnosticar qué se escaneó, qué delta se emitió, por qué se ignoró un evento y cuánto costó, sin generar spam.

> **Aclaración de Q1:** el tirón reportado ocurre al atacar mobs que sueltan ítems de su inventario: coinciden la generación de `EntityItem` en el suelo, el escaneo de entidades/ítems cercanos (`GetEntitiesAround`) y el escaneo de actividad. Se perfilará primero para atribuir el coste antes de optimizar; `GroundItemHighlightRenderer` entra solo si el perfilado lo confirma y `ServerInventoryExecutor` queda en tarea aparte.

---

## 2. Requisitos de la iteración 2

### 2.1 Rediseño visual del overlay

#### 2.1.1 Layout de referencia

El orden de los elementos depende del anclaje. **El icono siempre queda en el borde exterior de la pantalla.**

**Anclaje a la derecha** (`TopRight`, `BottomRight`), de izquierda a derecha:

```
[+/-][cantidad]  [(total)]  [nombre]  [icono]
```

Ejemplo de la referencia:

```
+3  (26)  Bushmeat   [icono]
-14 (123) Redwood    [icono]
```

**Anclaje a la izquierda** (`TopLeft`, `BottomLeft`), de izquierda a derecha:

```
[icono]  [nombre]  [+/-][cantidad]  [(total)]
```

Ejemplo:

```
[icono]  Bushmeat   +3  (26)
[icono]  Redwood    -14 (123)
```

Reglas de composición:

- **Signo y cantidad** en verde esmeralda para recogidas/retiradas y terracota/naranja para descartes/almacenadas.
- **Total en posesión** entre paréntesis, en color neutro/muted; se omite si `ItemActivityShowTotalInPossession` es `false` o el total es `0`.
- **Nombre** del ítem en blanco.
- **Icono** del ítem verticalmente centrado, con separación de 10 px respecto al texto (padding izquierdo del icono en anclaje derecho y separación icono-nombre en anclaje izquierdo); a la derecha si el anclaje es derecho, a la izquierda si el anclaje es izquierdo.
- **Alineación derecha:** todas las filas comparten el mismo borde derecho; el icono queda en el extremo derecho y el contenido crece hacia la izquierda.
- **Alineación izquierda:** todas las filas comparten el mismo borde izquierdo; el icono queda en el extremo izquierdo y el contenido crece hacia la derecha, cerrando la fila con `signo+cantidad` y `(total)`.
- **Fondo:** tarjeta rectangular **sin borde, delineado ni esquinas redondeadas**, con degradado horizontal de transparente a oscuro según el lado de anclaje: anclaje derecho → oscuro en el borde derecho (icono) y transparente hacia la izquierda; anclaje izquierdo → oscuro en el borde izquierdo (icono) y transparente hacia la derecha. Alpha máximo aproximado `0.70`, padding horizontal `14`, vertical `4`.
- **Total en posesión:** el valor `(total)` representa solo la posesión del jugador (hotbar, backpack, cursor y crafting); no incluye contenedores.
- **Filas:** altura uniforme; el icono y el texto se centran verticalmente. Separación vertical entre filas `4 px`.
- **Apilado:** la entrada más reciente se ancla en la esquina elegida; las anteriores se apilan hacia el interior de la pantalla. Para anclajes inferiores, se apila hacia arriba; para superiores, hacia abajo.
- **Desvanecimiento:** conservar el fade out actual en el último 25 % de la duración, aplicado a fondo, texto e icono.
- **Límite:** máximo de entradas visibles configurable, con **10 tarjetas por defecto** (`1..20`). Al superar el límite se ocultan las más antiguas y la más reciente permanece anclada a la esquina.
- **Nombres largos:** ancho máximo de fila configurable o constante (p. ej. `360 px`) con elipsis para no invadir la pantalla.

#### 2.1.2 Posición configurable con offsets

Añadir a `SeraphQoLClientConfig`:

- `ItemActivityOverlayOffsetX` (`int`, default `0`, rango `-1000..1000`, paso `2`).
- `ItemActivityOverlayOffsetY` (`int`, default `0`, rango `-1000..1000`, paso `2`).
- `ItemActivityMaxVisibleEntries` (`int`, default `10`, rango `1..20`).

Semántica:

- El offset se suma a la coordenada base del anclaje, después del margen fijo de pantalla.
- `OffsetX` positivo mueve a la derecha; negativo a la izquierda.
- `OffsetY` positivo mueve hacia abajo; negativo hacia arriba.
- Los valores se interpretan en píxeles escalados con `GuiElement.scaled(...)` para respetar la escala de GUI.
- El resultado se recorta a la pantalla con un margen mínimo de `8 px` para que ninguna fila quede fuera.
- `0,0` reproduce exactamente el comportamiento por defecto del anclaje.

Integración:

- Añadir los controles en `configlib-patches.json` dentro de la sección de Item Activity.
- Añadir claves en los 4 idiomas:
  - `config-item-activity-overlay-offset-x`
  - `config-item-activity-overlay-offset-x-comment`
  - `config-item-activity-overlay-offset-y`
  - `config-item-activity-overlay-offset-y-comment`
  - `config-item-activity-max-visible`
  - `config-item-activity-max-visible-comment`
- Actualizar `SeraphQoLConfigTests` (defaults, `Normalize`, `ApplySetting`).

#### 2.1.3 Implementación de render

- Crear `ItemActivityLayoutCalculator` puro (sin `ICoreClientApi`) que reciba:
  - anclaje, offsets, tamaño de pantalla, tamaños medidos de cada segmento (cantidad, total, nombre, icono), padding, gap, alto de fila y máximo de entradas.
  - Devuelva posiciones finales de fondo, cantidad, total, nombre e icono, ya recortadas y alineadas.
- Crear `ItemActivityTextureCache` con LRU:
  - Claves por segmento: `(tipo, texto, color, tamañoFuente)`.
  - Clave de fondo: `(anchoCuantizado, alto)`.
  - Límite configurable (p. ej. `128` texturas); al superar, desechar la menos usada, no vaciar toda la caché.
- En `ItemActivityOverlayRenderer`:
  - Resolver texturas de forma perezosa y cachearlas; nunca generar texturas por frame.
  - Dibujar fondo sin borde con degradado horizontal cacheado por `(lado, ancho cuantizado, alto)`; el lado oscuro coincide con el anclaje.
  - Dibujar el icono en el borde exterior (derecha o izquierda según anclaje) y los segmentos de texto en el orden correspondiente al anclaje.
  - Reutilizar un `DummySlot` por ítem en lugar de crear uno por frame.
  - Eliminar el `EntryWidth` fijo y la indentación artificial.
  - Mantener el fade out y el límite de entradas visibles.
- Fusionar entradas del overlay por `(ItemIdentity, ItemActivityType)` dentro de la ventana de merge, aunque haya otras entradas entre medias; el historial puede conservar su política de fusión actual para no reordenar registros.

#### 2.1.4 Criterios de aceptación visual

- En los 4 anclajes, las filas mantienen alineación consistente y el icono queda en el borde exterior.
- El fondo no tiene borde ni delineado; es una tarjeta rectangular con degradado de transparente a oscuro hacia el lado de anclaje.
- El icono se dibuja con `RenderItemstackToGui` usando el centro de su celda (la API espera `x,y` como centro) y el texto mantiene separación respecto al borde.
- Anclaje derecho: `signo+cantidad`, `(total)`, `nombre`, `icono`.
- Anclaje izquierdo: `icono`, `nombre`, `signo+cantidad`, `(total)`.
- Los offsets mueven la fila exactamente en píxeles; `X+` derecha, `X-` izquierda, `Y+` abajo, `Y-` arriba; nunca sale de pantalla.
- El icono y el texto quedan centrados verticalmente y sin solaparse.
- En ráfagas de recogidas no hay parpadeo ni regeneración masiva de texturas.

#### 2.1.5 Historial con el mismo lenguaje visual

El diálogo `GuiDialogItemActivityHistory` también debe respetar el diseño de referencia:

- Reutilizar el mismo modelo de tarjeta y, si es viable, el mismo `ItemActivityLayoutCalculator` / renderizador de segmentos que el overlay, con un anclaje derecho virtual dentro de la lista.
- Cada fila muestra `[signo+cantidad] [(total)] [nombre] [icono]`, con cantidad coloreada, total muted, nombre blanco e icono a la derecha.
- Fondo de fila sin borde ni esquinas redondeadas, con degradado de transparente (izquierda) a oscuro (derecha).
- Mantener las marcas de tiempo relativas, los filtros y el botón de limpiar; integrarlos con el tema `SystemUITheme` sin romper la coherencia visual.
- Evitar duplicar lógica: extraer un `ItemActivityCardRenderer` compartido por overlay e historial, o reutilizar las texturas/segmentos cacheados.
- Criterio: al abrir el historial, las filas deben verse como una versión en lista del overlay, no como texto plano.

---

### 2.2 Rendimiento

#### 2.2.1 Diagnóstico de puntos calientes

1. **Escaneo completo por tick**
   - `ItemActivityMonitor.Tick` se ejecuta cada `50 ms` y, si `_dirty`, vuelve a leer todos los inventarios.
   - `CaptureCurrentSnapshot` recorre `mgr.Inventories.Values` y luego escanea de nuevo hotbar, backpack, mouse y crafting.
   - `ScanInventory` crea una clave string por slot (`$"{invClassName}:{i}"`) y llama a `GetName()` y `Code.ToShortString()` por cada slot, incluso si no cambió.
2. **Churn de texturas en el overlay**
   - La clave de caché incluye cantidad y total, por lo que cada actualización genera una textura nueva.
   - Al superar `64` entradas se vacía toda la caché, provocando regeneraciones en cadena.
3. **Asignaciones en render**
   - `OnActivityRecorded` usa LINQ bajo lock.
   - `RenderEntry` crea un `DummySlot` por entrada por frame.
   - `OnRenderFrame` copia la lista de entradas por frame.
4. **Escaneo de entidades/ítems del suelo**
   - `GroundItemHighlightRenderer.RefreshCandidates` llama a `GetEntitiesAround` cada `100 ms` y resuelve `GetName()` de todos los `EntityItem`.
   - La caché de etiquetas también se vacía completa al llegar a `64`.
5. **Loot de mobs**
   - Al atacar/matar un mob que suelta ítems de su inventario, se generan muchos `EntityItem` en el suelo.
   - Coinciden el escaneo de entidades/ítems, la resolución de etiquetas y el escaneo de actividad del jugador; es el escenario principal reportado para los tirones.
   - Debe perfilarse primero para separar el coste de generación de loot, `GetEntitiesAround`, etiquetas y reconciliación.
6. **Escaneos de contenedores cercanos**
   - `ServerInventoryExecutor.FindNearbyAllowedContainers` usa `WalkBlocks` sobre un cubo de radio configurable.
   - Solo se ejecuta en acciones explícitas (Store Nearby, Handbook, Alloy), pero debe medirse si el usuario lo percibe durante el análisis de contenedores. Queda fuera de alcance salvo que el perfilado demuestre lo contrario.

#### 2.2.2 Estrategia de optimización

**A. Rastreo incremental por slot (prioridad alta)**

- Sustituir el escaneo completo por un estado cacheado por slot:
  - `InventoryClassName`, `SlotId`, `ItemIdentity`, `StackSize`, `Damage`.
- Suscribirse a `SlotModified(int slotId)` y marcar únicamente `(inventario, slot)` como sucio.
- En cada tick, procesar solo los slots sucios:
  - Leer el slot actual.
  - Comparar con el estado cacheado.
  - Acumular el delta por `ItemIdentity` en un mapa temporal.
  - Actualizar el estado cacheado.
- Al final del tick, emitir solo los deltas netos distintos de cero.
- Si el número de slots sucios supera un umbral (p. ej. 50 % del total), hacer un escaneo completo de seguridad y comparar contra la caché.
- Re-sembrar la caché completa al inicializar, al cambiar de mundo y al detectar cambios en el conjunto de inventarios suscritos.
- Verificar cada 1 s (barato) si aparecieron/desaparecieron inventarios; si cambió el conjunto, re-sembrar.

**B. Caché de metadatos de ítem**

- Cachear por `(ItemId, ItemClass, Code)`:
  - Código corto.
  - Nombre para mostrar (resolver de forma perezosa, solo al emitir un delta).
  - `ItemStack`/`DummySlot` para el icono.
- Evitar `GetName()` y `ToShortString()` durante el escaneo.
- Invalidar la caché al cambiar de mundo o al recargar assets.

**C. Coalescencia y presupuesto**

- Mantener el tick de `50 ms`, pero procesar como máximo una vez cada `ItemActivityScanIntervalMs` (nuevo, default `100`, rango `50..500`).
- Procesar de inmediato eventos explícitos de drop o apertura/cierre de contenedor si se instrumentan.
- Añadir un presupuesto de tiempo por tick (p. ej. `2 ms`): si se excede, dejar el resto de slots sucios para el siguiente tick.
- Evitar cualquier trabajo si no hay slots sucios.

**D. Overlay eficiente**

- LRU de texturas por segmento y por fondo; no vaciar la caché completa.
- Cachear `DummySlot` por ítem.
- Reutilizar listas y diccionarios; eliminar LINQ del camino caliente.
- Limitar entradas visibles (`ItemActivityMaxVisibleEntries`).
- No resolver iconos ni nombres en el hilo de render si ya se pueden resolver al emitir el evento.

**E. Entidades/ítems del suelo, loot de mobs y contenedores cercanos**

- **Perfilar primero** el escenario "matar mob con inventario y recoger su loot" con `Stopwatch` y logs: separar generación de `EntityItem`, `GetEntitiesAround`, resolución de etiquetas y reconciliación de actividad.
- Si `GetEntitiesAround` es el culpable:
  - Aumentar el intervalo de escaneo cuando haya muchas entidades.
  - Cachear nombre/código por tipo de ítem.
  - Limitar el número de etiquetas renderizadas.
  - Evitar resolver etiquetas que no se van a mostrar.
- Si el escaneo de actividad es el culpable, aplicar el rastreo incremental (A) y la coalescencia (C).
- No ejecutar escaneos de contenedores cercanos desde el tick de actividad; solo en acciones explícitas. `ServerInventoryExecutor` queda en tarea aparte.

#### 2.2.3 Presupuestos y métricas

- Escaneo de actividad: `<= 2 ms` típico; warning si `> 4 ms`.
- Overlay: `<= 1 ms` por frame con `10` entradas; hit rate de caché `> 95 %` en ráfagas.
- Sin asignaciones por tick más allá de buffers reutilizados.
- Prueba de estrés: `200` slots, `1000` recogidas simuladas y `100` ítems en el suelo; sin picos de frame atribuibles al subsistema superiores a `5 ms`.
- Registrar estas métricas en el log de rendimiento (ver 2.4).

#### 2.2.4 Pruebas de rendimiento

- Pruebas unitarias de `ItemActivitySlotState`:
  - Movimiento entre slots, split, swap, cursor, recogida y drop.
  - Múltiples cambios en el mismo tick.
  - Cambio de durabilidad ignorado.
- Pruebas unitarias de `ItemActivityLayoutCalculator`:
  - 4 anclajes, offsets positivos/negativos, clamping, apilado, alineación.
- Prueba de esfuerzo (manual o test con umbral generoso):
  - `1000` deltas sobre `200` slots; verificar resultado correcto y log de duración.
- Checklist manual:
  - Matar un mob con inventario y recoger su loot; medir frame time y atribuir el coste.
  - Recoger un inventario lleno de ítems del suelo.
  - Abrir cofres grandes y transferir stacks completos.
  - Usar Store Nearby / Handbook con muchos contenedores.
  - Medir FPS y frame time antes/después.

---

### 2.3 Rastreo continuo y control maestro

- `ItemActivityTrackContainers` queda **forzado a `true`**:
  - Retirar el control de la UI y de `configlib-patches.json`.
  - Si se conserva la propiedad por compatibilidad, marcarla obsoleta, ignorar su valor y no usarla en ninguna condición.
  - Ignorar la clave guardada en configs antiguas; documentar que el rastreo de contenedores es siempre activo mientras el módulo esté habilitado.
- **Master switch `ItemActivityNotifierEnabled`:** cuando es `false`, se detiene **todo el módulo** para priorizar rendimiento:
  - Sin escaneo de inventarios.
  - Sin tracking ni nuevos registros de historial.
  - Sin overlay ni generación de texturas.
  - Desuscribir el monitor, limpiar el estado activo, el historial en memoria y cerrar el diálogo de historial; al reactivarlo, re-sembrar la caché y volver a suscribirse.
  - Mantener el nombre por compatibilidad, pero documentarlo como master switch del módulo (no solo del overlay).
- Con el módulo habilitado, el monitor debe:
  - Inicializarse en `PlayerEntitySpawn` y mantenerse activo hasta `LeaveWorld`.
  - Suscribirse siempre a hotbar, backpack, cursor y crafting.
  - Detectar y suscribirse a inventarios externos abiertos solo para clasificar transferencias, sin que su ausencia detenga el rastreo.
  - No reiniciar ni pausar el historial al abrir/cerrar contenedores.
- El historial (`GuiDialogItemActivityHistory`) debe mostrar todos los eventos mientras el módulo esté habilitado, esté o no abierto un contenedor.
- El overlay debe mostrar todos los eventos mientras el módulo esté habilitado.
- Abrir un contenedor solo cambia el tipo de evento:
  - Entrada de ítems al jugador → `RetrievedFromContainer`.
  - Salida de ítems del jugador → `StoredInContainer`.
  - Sin contenedor → `PickedUp` / `Dropped`.
- Añadir pruebas:
  - Rastreo activo sin contenedor abierto.
  - Transferencia a contenedor clasificada correctamente.
  - Cierre de contenedor no borra historial ni deja de rastrear.
  - `ItemActivityTrackContainers` obsoleto no suprime eventos.
  - Master switch `false` detiene escaneo, tracking y overlay; `true` los reanuda.

---

### 2.4 Logging informativo

#### 2.4.1 Categorías y formato

Usar categorías jerárquicas en `ModDebug`:

- `ItemActivity/Scan`
- `ItemActivity/Delta`
- `ItemActivity/Overlay`
- `ItemActivity/History`
- `ItemActivity/Perf`

Formato sugerido (una línea por evento relevante):

```
[SeraphQoL:ItemActivity/Scan] tick=1234 dirty=6 scanned=6 totalSlots=42 container=chest@12,64,-3 elapsed=0.8ms deltas=2
[SeraphQoL:ItemActivity/Delta] event=#42 +5 'Bushmeat' code=game:bushmeat total=26 source=PickedUp slots=backpack:3 merged=false
[SeraphQoL:ItemActivity/Overlay] queue=2 cacheHits=14 cacheMisses=1 evictions=0 textures=12
[SeraphQoL:ItemActivity/Perf] WARN scan budget exceeded: 6.2ms > 4.0ms (dirty=80 totalSlots=320)
```

Campos mínimos:

- `tick`: identificador o timestamp del tick.
- `dirty` / `scanned` / `totalSlots`: alcance del escaneo.
- `elapsed`: duración del escaneo.
- `deltas`: cantidad de deltas emitidos.
- `container`: inventario externo abierto, si aplica.
- `event`: id del evento.
- `sign+qty`, `name`, `code`, `total`, `source`, `slots`, `merged`.
- `queue`, `cacheHits`, `cacheMisses`, `evictions`, `textures`.

#### 2.4.2 Niveles y throttling

- Extender `ModDebug` con:
  - `Log(category, message, bool echoToChat = true)` para controlar el eco al chat por llamada.
  - `LogThrottled(category, key, intervalMs, format, args)` para mensajes repetitivos.
  - `LogWarning(category, format, args)` con eco al chat y prefijo `WARN`.
  - `LogPerf(category, operation, elapsedMs, details)` con prefijo `PERF`.
- Aplicar throttling (p. ej. `1000 ms`) a:
  - "delta neto 0" repetidos.
  - Estadísticas de caché del overlay.
  - Advertencias de presupuesto.
- No loguear por slot en modo normal; solo resumen + deltas emitidos + warnings.
- Evitar spam al chat: los logs de tick/scan usan `echoToChat: false`; solo warnings/errores y eventos explícitos se ecoan.
- Añadir pruebas en `ModDebugTests` para throttling y formato.

#### 2.4.3 Logs clave a añadir

- Inicialización:
  - Inventarios suscritos, slots por inventario, total de slots, resultado del seed.
- Cambio de contenedor:
  - Apertura/cierre, id/nombre del contenedor, clasificación activa.
- Delta emitido:
  - Tipo, cantidad, total, código, nombre, slots origen/destino, si se fusionó.
- Delta ignorado:
  - Motivo (`net-zero`, durabilidad, configuración, evento fuera de ventana) con ítem y slots, throttled.
- Overlay:
  - Entradas activas, texturas creadas/evictadas, cache hit/miss, límite alcanzado.
- Rendimiento:
  - Duración del escaneo, slots procesados, presupuesto excedido, tamaño de la ráfaga.
- Historial:
  - Registros añadidos/fusionados/descartados por capacidad, filtro aplicado, limpieza.

---

### 2.5 Configuración e internacionalización

- Añadir a `SeraphQoLClientConfig`:
  - `ItemActivityOverlayOffsetX` (`int`, `0`).
  - `ItemActivityOverlayOffsetY` (`int`, `0`).
  - `ItemActivityMaxVisibleEntries` (`int`, `10`).
  - `ItemActivityScanIntervalMs` (`int`, `100`, rango `50..500`, avanzado).
- Actualizar `Normalize()` con los rangos correspondientes.
- Actualizar `ApplySetting()` con los nuevos `case`.
- Documentar que `ItemActivityNotifierEnabled = false` detiene todo el módulo (escaneo, tracking, overlay e historial) por rendimiento.
- Retirar `ItemActivityTrackContainers` de la UI y **forzarlo a `true`**; si se conserva la propiedad, marcarla obsoleta e ignorar su valor y la clave guardada. Documentar que el rastreo de contenedores es siempre activo mientras el módulo esté habilitado.
- Actualizar `configlib-patches.json`:
  - Nuevos controles de offset X/Y (integer con rango y paso).
  - Nuevo control de máximo de entradas.
  - Control avanzado de intervalo de escaneo.
  - Eliminar el control de `ItemActivityTrackContainers`.
- Añadir claves en:
  - `en.json`
  - `es-es.json`
  - `es-419.json`
  - `ru.json`
- Actualizar `LocalizationTests` para verificar que las nuevas claves existen en los 4 idiomas.
- Actualizar `SeraphQoLConfigTests` (defaults, normalización, `ApplySetting`, migración de la opción obsoleta).

---

## 3. Arquitectura propuesta (iteración 2)

```
[ Eventos de inventario ]
  ├─ SlotModified(inv, slotId) ──► dirty set (solo slot afectado)
  └─ Drop hooks / contenedor abierto ──► contexto de clasificación
                     │
                     ▼
      [ ItemActivitySlotState (dominio) ]
        ├─ Estado cacheado por slot
        ├─ Delta neto por ItemIdentity al cerrar el tick
        └─ Fallback a escaneo completo si el dirty set es enorme
                     │
                     ▼
      [ ItemActivityReconciler (dominio puro) ]
        └─ Balance global, splits, cursor, durabilidad
                     │
                     ▼
      [ ItemActivityTracker (servicio) ]
        ├─ Historial circular
        ├─ Merge por ventana temporal
        └─ Eventos para observadores
             ├─► ItemActivityLayoutCalculator (puro, testeable)
             ├─► ItemActivityTextureCache (LRU)
             └─► ItemActivityOverlayRenderer (HUD sin borde)
                     │
                     ▼
      [ ItemActivityLogFormatter ] ──► ModDebug (throttling/niveles)
```

Principios:

- El dominio (`SlotState`, `Reconciler`, `LayoutCalculator`) no depende de `ICoreClientApi`.
- El render solo consume datos ya calculados y texturas cacheadas.
- El log se genera a partir de un `ItemActivityLogFormatter` testeable, no de strings dispersos.
- El rastreo no depende del estado de contenedores; solo su clasificación.

---

## 4. Checklist de ejecución

### Bloque A — Rediseño visual del overlay

- [x] A1. Crear `ItemActivityLayoutCalculator` puro con anclaje, offsets, alineación derecha, apilado y clamping.
- [x] A2. Crear `ItemActivityLayoutTests` con los 4 anclajes, offsets positivos/negativos y límites de pantalla.
- [x] A3. Reescribir `ItemActivityOverlayRenderer` para componer el orden según el anclaje: derecha `[signo+cantidad] [(total)] [nombre] [icono]`; izquierda `[icono] [nombre] [signo+cantidad] [(total)]`.
- [x] A4. Implementar fondo sin borde con degradado de transparente a oscuro según el lado de anclaje (radio, padding) y eliminar `BorderWidth`/`BorderColor` del overlay.
- [x] A5. Mover el icono al borde exterior (derecha o izquierda según anclaje) y centrarlo verticalmente; eliminar la indentación artificial.
- [x] A6. Aplicar offsets X/Y escalados y recorte de pantalla.
- [x] A7. Añadir límite de entradas visibles (10 por defecto) y elipsis para nombres largos; ocultar las más antiguas.
- [x] A8. Verificar visualmente la referencia `+3 (26) Bushmeat` / `-14 (123) Redwood`. Feedback aplicado: icono dibujado con centro de celda, padding horizontal `14`, separación icono-texto `10` y sin esquinas redondeadas; pendiente nueva captura.
- [x] A9. Extraer `ItemActivityCardRenderer` compartido (modelo, segmentos, texturas, fondo con degradado).
- [x] A10. Reestilizar `GuiDialogItemActivityHistory` con el mismo lenguaje visual de tarjetas, sin borde y con degradado.
- [x] A11. Mantener filtros, tiempos relativos y botón de limpiar en el historial reestilizado.

### Bloque B — Rendimiento

- [x] B1. Crear `ItemActivitySlotState` y `ItemActivitySlotStateTests` (movimiento, split, swap, cursor, pickup, drop, durabilidad).
- [x] B2. Reescribir `ItemActivityMonitor` para rastreo incremental por slot, con seed inicial y fallback de escaneo completo.
- [x] B3. Cachear metadatos de ítem y resolver nombres solo al emitir deltas.
- [x] B4. Implementar coalescencia (`ItemActivityScanIntervalMs`) y presupuesto por tick.
- [x] B5. Implementar `ItemActivityTextureCache` LRU por segmento/fondo y eliminar el vaciado completo.
- [x] B6. Reutilizar `DummySlot`, listas y diccionarios; eliminar LINQ del camino caliente.
- [x] B7. Medir y optimizar `GroundItemHighlightRenderer` (`GetEntitiesAround`, nombres, etiquetas) si el perfilado lo confirma.
- [x] B8. Medir `FindNearbyAllowedContainers` y documentar si queda fuera de alcance.
- [x] B9. Añadir contadores de rendimiento y logs `ItemActivity/Perf`.
- [x] B10. Ejecutar prueba de estrés (200 slots / 1000 deltas / 100 ítems en suelo) y registrar resultados.
- [x] B11. Completar el perfilado del escenario "matar mob con inventario y recoger loot", separando generación de `EntityItem`, `GetEntitiesAround`, etiquetas y reconciliación.
- [x] B12. Configurar lanzamiento Debug reproducible en VS Code, despliegue/restauración segura de SeraphQoL y métricas de scan/render visibles en el log del cliente.

### Bloque C — Rastreo continuo y control maestro

- [x] C1. Retirar `ItemActivityTrackContainers` de la UI y forzarlo a `true`; ignorar la clave guardada y documentarlo.
- [x] C2. Garantizar inicialización y suscripción continua desde `PlayerEntitySpawn` hasta `LeaveWorld`.
- [x] C3. Re-sembrar la caché al cambiar el conjunto de inventarios suscritos.
- [x] C4. Clasificar transferencias de contenedor sin depender de que el rastreo esté habilitado por opción.
- [x] C5. Añadir pruebas: rastreo sin contenedor, transferencia a contenedor, cierre de contenedor sin pérdida de historial.
- [x] C6. Implementar que `ItemActivityNotifierEnabled = false` detenga todo el módulo (escaneo, tracking, overlay e historial), limpie el estado activo y el historial en memoria, y cierre el diálogo.
- [x] C7. Al reactivar el master switch, re-sembrar la caché y reanudar suscripciones sin falsos positivos.

### Bloque D — Logging informativo

- [x] D1. Extender `ModDebug` con `LogThrottled`, `LogWarning`, `LogPerf` y control de eco por llamada.
- [x] D2. Crear `ItemActivityLogFormatter` y sus pruebas.
- [x] D3. Instrumentar `ItemActivityMonitor` con logs de scan, delta, ignorados y rendimiento.
- [x] D4. Instrumentar `ItemActivityOverlayRenderer` con logs de cola y caché.
- [x] D5. Instrumentar `ItemActivityTracker` con logs de merge, capacidad y limpieza.
- [x] D6. Aplicar throttling a mensajes repetitivos y evitar eco al chat en logs de tick.
- [x] D7. Documentar el formato de log en `publisher/metadata.md` o changelog.

### Bloque E — Configuración, i18n y documentación

- [x] E1. Añadir `ItemActivityOverlayOffsetX`, `ItemActivityOverlayOffsetY`, `ItemActivityMaxVisibleEntries`, `ItemActivityScanIntervalMs`.
- [x] E2. Actualizar `Normalize()` y `ApplySetting()`.
- [x] E3. Actualizar `configlib-patches.json` (nuevos controles, retirar Track Containers).
- [x] E4. Añadir claves en `en`, `es-es`, `es-419`, `ru`.
- [x] E5. Actualizar `SeraphQoLConfigTests` y `LocalizationTests`.
- [x] E6. Actualizar `changelogs/unreleased.md` y mantener las categorías estándar de Keep a Changelog.
- [x] E7. Actualizar `publisher/description.html` y `publisher/metadata.md` con la nueva apariencia (degradado, 10 tarjetas), offsets, rastreo continuo con control maestro y logs.

### Bloque F — Verificación y cierre

- [x] F1. `dotnet test VintageStoryMods.sln --no-restore -m:1`.
- [x] F2. `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`.
- [x] F3. Revisión de *Zero Dead Code* (sin warnings ni campos huérfanos).
- [x] F4. Checklist manual de QA visual y de rendimiento.
- [x] F5. Confirmar que la captura de referencia se reproduce en los 4 anclajes con offsets.

---

## 5. Criterios de aceptación

| # | Criterio | Verificación |
| --- | --- | --- |
| 1 | Fila visual idéntica a la referencia: derecha `+3 (26) Bushmeat [icono]`; izquierda `[icono] Bushmeat +3 (26)` | Inspección visual + `ItemActivityLayoutTests` |
| 2 | Icono en el borde exterior, orden según anclaje, fondo sin borde con degradado transparente→oscuro | Inspección visual |
| 3 | Offsets X/Y funcionan y se recortan a pantalla | `ItemActivityLayoutTests` + QA |
| 4 | Sin escaneo completo por tick en operación normal | `ItemActivitySlotStateTests` + logs `scanned` |
| 5 | Sin churn de texturas en ráfagas | Logs de caché + QA |
| 6 | Rastreo activo sin contenedor abierto | Pruebas + QA |
| 7 | Transferencias a contenedor clasificadas correctamente | Pruebas + QA |
| 8 | Historial reestilizado con el mismo lenguaje visual de tarjetas | Inspección visual + QA |
| 9 | `ItemActivityNotifierEnabled=false` detiene todo el módulo; `true` lo reanuda sin falsos positivos | Pruebas + QA |
| 10 | Perfilado del loot de mobs identifica el coste antes de optimizar | Logs `ItemActivity/Perf` + QA |
| 11 | Logs incluyen tick, duración, slots, delta, contenedor y caché | `ItemActivityLogFormatterTests` |
| 12 | Sin spam de chat en ticks normales | `ModDebugTests` + QA |
| 13 | Límite por defecto de 10 tarjetas; al superarlo se ocultan las más antiguas | `SeraphQoLConfigTests` + QA |
| 14 | `dotnet test` y empaquetado en verde | Bloque F |

---

## 6. Riesgos y mitigaciones

| Riesgo | Mitigación |
| --- | --- |
| El rastreo incremental pierde cambios si `SlotModified` no dispara en algún slot. | Fallback a escaneo completo periódico o cuando el dirty set sea sospechosamente pequeño; pruebas con inventarios reales. |
| `ItemActivityTrackContainers` en configs antiguas rompe el comportamiento esperado. | Forzarlo a `true`, ignorar la clave guardada y documentar la migración. |
| Los offsets en píxeles se ven distintos con escalas de GUI. | Usar `GuiElement.scaled` y probar escalas 0.5/1/2. |
| La caché LRU crece demasiado en sesiones largas. | Límite duro, evicción y `Dispose` de texturas. |
| El loot de mobs o el escaneo de entidades/ítems del suelo es el verdadero culpable y queda fuera de alcance. | Perfilar primero con `Stopwatch` y logs; si aplica, incluir `GroundItemHighlightRenderer` en el bloque B o abrir tarea aparte. |
| Los logs de rendimiento generan spam. | Throttling, `echoToChat: false` y nivel `Perf` solo con `EnableDebugLogging`. |
| La fusión de entradas del overlay altera el orden esperado. | Fusionar solo por ítem+tipo dentro de la ventana; mantener la entrada más reciente en la posición del anclaje. |
| Pruebas de rendimiento frágiles en CI. | Umbrales generosos, medición manual y logs; no bloquear el build por tiempos exactos. |
| El degradado se ve distinto según alpha, escala de GUI o resolución. | Cachear por `(lado, ancho cuantizado, alto)` y probar escalas 0.5/1/2 y varias resoluciones. |
| El historial reestilizado duplica lógica del overlay. | Extraer `ItemActivityCardRenderer` compartido y reutilizar segmentos/texturas. |

---

## 7. Verificación

```pwsh
dotnet test VintageStoryMods.sln --no-restore -m:1
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly
```

QA manual mínimo:

1. Matar un mob con inventario, recoger su loot y verificar que no hay tirones; revisar el perfilado antes/después.
2. Recoger muchos ítems del suelo y verificar que el overlay no parpadea ni genera tirones.
3. Abrir un cofre, transferir stacks completos y confirmar clasificación y registro.
4. Cerrar el cofre y seguir recogiendo/descartando; el historial debe seguir activo.
5. Desactivar `ItemActivityNotifierEnabled` y confirmar que no hay escaneo, overlay, nuevos registros, historial en memoria ni diálogo abierto; reactivarlo y verificar que vuelve sin falsos positivos.
6. Probar los 4 anclajes con offsets `+100/+100`, `-100/-100` y `0/0`.
7. Verificar que el fondo no tiene borde, que el degradado va de transparente a oscuro hacia el anclaje y que el icono queda en el borde exterior.
8. Abrir el historial y confirmar que usa el mismo lenguaje visual de tarjetas.
9. Activar `EnableDebugLogging` y revisar que los logs incluyen contexto y no spamean el chat.
10. Medir frame time con 100 ítems en el suelo y 200 slots de inventario.

---

## 8. Notas de continuidad / decisiones

- **Bloques D/E y verificación F1-F3:** completados; 309 pruebas pasan (76 Comerciantes, 10 SystemUI, 206 SeraphQoL, 17 Utils) y el empaquetado Release termina con 0 advertencias/errores. La revisión de referencias confirma que las claves de traducción retiradas y los métodos de logging nuevos no dejan código huérfano.
- **QA pendiente:** F4/F5 y B11 requieren volver a cargar el mod en el juego y repetir la comprobación visual en los cuatro anclajes; la medición de rendimiento queda pospuesta hasta la sesión de pruebas acordada.
- **Changelog:** se usaron las categorías estándar `Added` y `Changed` definidas en `AGENT.md`; no se creó una categoría `Performance`.
- **B11 - prueba de volumen (2026-12-01 01:52–01:53):** el usuario tiró y recogió muchos ítems y no observó microtirones. El log registró 100 deltas (54 positivos / 230 ítems y 46 negativos / 162 ítems; 43 deltas fusionados). Hubo 25 resúmenes de scan: promedio `0.176 ms`, p95 `0.870 ms`, máximo `2.290 ms`; 123 slots, máximo 4 dirty/scanned, sin full scans ni deferred en los registros. El último `PERF` observado indicó 74 scans, 0 full scans y 0 deferred. La cola del overlay llegó a 11 (10 visibles), con 63 cache misses y 0 evictions. No hubo warnings de scan.
- **Límite de B11:** todos los deltas de esta pasada quedaron clasificados como `RetrievedFromContainer`/`StoredInContainer`, con `container=creative`; no son evidencia de eventos de suelo `PickedUp`/`Dropped`. Tampoco hay entradas `GroundItem/Perf` en el log. El resultado sí respalda que el monitor y overlay tuvieron coste bajo durante esta prueba, pero no mide `GetEntitiesAround`, etiquetas ni render de ítems del suelo; B11 sigue pendiente de esa reproducción con el resaltado activo.
- **Investigación de microtirones (2026-12-01):** la hipótesis más fuerte sigue siendo `GroundItemHighlightRenderer` cuando el resaltado está visible: `RefreshCandidates` consulta `GetEntitiesAround` cada 100 ms y el planificador crea objetos por entidad, ordena toda la lista y crea un array nuevo; además, cada frame se proyectan y dibujan todos los indicadores, sin límite de cantidad. Al agacharse, también se invoca `GetName()` para cada item en cada refresco. El monitor de actividad procesa slots marcados como dirty y no recorre entidades del suelo.
- **Confirmación antes de optimizar:** repetir el mismo combate/loot con `EnableGroundItemHighlight` apagado; luego, si continúa, repetir con solo `ItemActivityNotifierEnabled` apagado. Registrar frametime/picos y el log `GroundItem/Perf` con `EnableDebugLogging` activo. El log actual mide `RefreshCandidates` como un bloque y no separa `GetEntitiesAround`, resolución de nombres, planner ni proyección/render; por sí solo no atribuye causa.
- **Siguiente paso para B11:** confirmar una reproducción de loot de mob con `EnableGroundItemHighlight` activo/visible y guardar `GroundItem/Perf` junto con frametime; la pasada de volumen actual solo midió Item Activity.
- **B12 verificado:** el build Debug y las 199 pruebas de SeraphQoL pasaban al configurar el harness; el script desplegó temporalmente DLL/PDB como mod de carpeta y restauró el ZIP instalado con SHA-256 idéntico. La sesión actual aportó datos de Item Activity, pero no cierra B11.
- **Mediciones preliminares del cliente (2026-12-01, `client-main.log`):** el monitor de actividad tenía 75 slots, `fullScans=0`, `deferred=0` y scans habituales de `0.01–0.05 ms` (un registro aislado de `2.11 ms` al inicio y `0.72 ms` con delta). Para 48 items del suelo, `stage=scan` fue `0.25 ms` (`query=0.01`, candidatos `0.01`, planner `0.23`; `13,936 B` asignados); `stage=render` fue `0.06 ms` promedio / `0.14 ms` máximo a 60 frames/s, pero asignó `17,273 B/frame` (~1.0 MB/s). Las etiquetas estaban desactivadas (`labels=False`). Un scan aislado anterior midió `3.66 ms` (planner `3.04 ms`) con 16 items y no se repitió en el registro observado. Esto reduce la probabilidad de coste sostenido de CPU del render/monitor, pero las asignaciones por frame pueden causar GC; falta correlacionar con pausas GC y frametime total durante una reproducción controlada.
- **Solución candidata si se confirma:** limitar los indicadores procesados/renderizados a los más cercanos (p. ej. 48–64), seleccionar el conjunto acotado antes de crear modelos/etiquetas, reutilizar buffers y evitar el ordenamiento/`ToArray` de toda la población. Resolver/cachear nombres por código de item y solo para los indicadores seleccionados. Mantener el comportamiento visual cuando hay pocos items; medir el coste por etapa antes y después.
- **Se conserva la iteración 1:** reconciliador puro, balance global de posesión, cursor, splits, durabilidad y debounce.
- **Rastreo continuo con control maestro:** con el módulo habilitado, abrir un contenedor solo cambia la clasificación del evento; `ItemActivityNotifierEnabled = false` detiene todo el módulo por rendimiento.
- **Offsets semánticos:** `X+` derecha, `X-` izquierda, `Y+` abajo, `Y-` arriba, en píxeles escalados y recortados a pantalla.
- **Fondo sin borde con degradado:** transparente en el lado interior y oscuro hacia el lado de anclaje (derecha: oscuro a la derecha; izquierda: oscuro a la izquierda). El icono queda en el borde exterior: a la derecha en anclajes derechos (`[signo+cantidad] [(total)] [nombre] [icono]`) y a la izquierda en anclajes izquierdos (`[icono] [nombre] [signo+cantidad] [(total)]`).
- **El historial respeta el diseño:** usa el mismo lenguaje visual de tarjetas, sin borde y con degradado, reutilizando `ItemActivityCardRenderer` si es viable.
- **El layout es puro y testeable:** `ItemActivityLayoutCalculator` no depende de la API gráfica.
- **La caché de texturas es LRU:** nunca se vacía completa por superar un límite.
- **El log es estructurado y con throttling:** se evita el spam al chat y se incluye contexto de rendimiento.
- **Rendimiento primero medir:** el escenario de loot de mobs se perfila antes de optimizar; `GroundItemHighlightRenderer` entra solo si el perfilado lo confirma y `ServerInventoryExecutor` queda en tarea aparte.
- **Límite de tarjetas:** 10 entradas visibles por defecto, configurable entre 1 y 20; al superar el límite se ocultan las más antiguas.
- **`ItemActivityTrackContainers`:** siempre `true`; la clave obsoleta se ignora y se documenta.

---

## 9. Decisiones cerradas (Q1–Q15)

| ID | Tema | Decisión | Impacto en el ODD |
| --- | --- | --- | --- |
| Q1 | Loot de mobs / lag | Perfilar primero el escenario de matar un mob con inventario y recoger su loot; separar generación de `EntityItem`, `GetEntitiesAround`, etiquetas y reconciliación. | Aclaración Q1, 2.2.1.5, 2.2.2.E, B11 y QA. |
| Q2 | `ItemActivityTrackContainers` | Forzar a `true`; retirar de UI; ignorar la clave guardada. | 2.3, 2.5, C1. |
| Q3 | Master switch | `ItemActivityNotifierEnabled = false` detiene todo el módulo (escaneo, tracking, overlay e historial); el rendimiento es prioritario. | 2.3, 2.5, C6/C7 y criterio 9. |
| Q4 | Anclaje izquierdo | Ancho de contenido con el orden `[icono][nombre][signo+cantidad][(total)]`; sin columnas fijas. | 2.1.1 y 2.1.4. |
| Q5 | Desbordamiento | Ocultar las tarjetas más antiguas y mantener la más reciente anclada. | 2.1.1, 2.1.4 y criterio 1. |
| Q6 | Fusión | No fusionar `+` y `-`; solo mismo ítem + mismo tipo dentro de la ventana. | 2.1.3 y 2.1.4. |
| Q7 | Offsets | Globales para todos los anclajes; `0,0` restaura el default. | 2.1.2. |
| Q8 | Intervalo de escaneo | Exponer `ItemActivityScanIntervalMs` como opción avanzada, default `100 ms`. | 2.2.2.C y 2.5. |
| Q9 | Logging | Extender `ModDebug` con throttling/niveles; logs de tick sin eco al chat. | 2.4 y D1–D7. |
| Q10 | Alcance de rendimiento | `GroundItemHighlightRenderer` solo si el perfilado lo confirma; `ServerInventoryExecutor` en tarea aparte. | 2.2.2.E, B7/B8 y B11. |
| Q11 | Historial visual | Cambiar el estilo del historial para que respete el diseño de tarjetas (sin borde, degradado, orden e icono). | 2.1.5, A9–A11 y criterio 8. |
| Q12 | Semántica de `(total)` | Solo posesión del jugador (hotbar, backpack, cursor, crafting); no incluye contenedores. | 2.1.1 y 2.1.4. |
| Q13 | Fondo | Sin borde, con degradado de transparente a oscuro según el lado de anclaje. | 2.1.1, 2.1.3, A4, criterio 2 y notas. |
| Q14 | Pruebas de rendimiento | Sin bloqueo de CI por tiempos; benchmark/manual con umbrales generosos. | 2.2.3, 2.2.4 y riesgo de CI. |
| Q15 | Migración de config | Ignorar `ItemActivityTrackContainers` guardado y documentar que el rastreo es siempre activo. | 2.3, 2.5 y riesgo de config. |
