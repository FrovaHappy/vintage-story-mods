# Task: Endurecimiento de seguridad y rendimiento

- **Origen:** `mods/seraph-qol`, `mods/comerciantes`
- **Estado:** `completed` (checklist A-D y cierre en verde; se conserva como referencia de seguridad/rendimiento)
- **Tamaño:** Sustancial / multi-módulo (`mods/seraph-qol`, `mods/comerciantes`, `tests/*`)
- **Orden de ejecución:** Fase A (P0 seguridad) → Fase B (P1 seguridad) → Fase C (rendimiento) → Fase D (verificación)

## Objetivo y Alcance

Cerrar los huecos de validación servidor-cliente y reducir las asignaciones/escaneos en hot paths, sin cambiar el comportamiento visible del jugador ni romper compatibilidad de red.

El alcance incluye:

1. **Servidor autoritativo:** toda coordenada, cantidad, lista, identificador de inventario y precio recibido del cliente se valida en servidor; los valores del cliente son solo pistas de UI.
2. **Límites de entrada:** topes de longitud, cantidad y frecuencia para paquetes y listas; rechazo seguro sin excepciones no controladas.
3. **Persistencia robusta:** config y save data se tratan como entrada externa; parseo tolerante, clamps y valores por defecto.
4. **Hot paths:** render, ticks y escaneos sin asignaciones por frame/tick evitables; caché, throttling y liberación de recursos.
5. **Compatibilidad:** sin dependencias nuevas, sin comandos de chat, sin `/worldconfig`; los paquetes existentes conservan sus `[ProtoMember]` y la config sigue en `ModConfig/` + ConfigLib.

## Invariantes de Seguridad (estado objetivo)

- **Fogata/crisol:** solo se opera sobre una fogata válida, a distancia de interacción y con la sesión de UI correspondiente; el servidor decide qué metales sobran, no el cliente.
- **Contenedores:** todo escaneo o depósito usa la posición del jugador o valida la posición recibida contra ella; claims y límites se aplican siempre.
- **Comercio:** el carrito se agrega por slot antes de validar stock; no hay cantidades negativas, duplicadas ni desbordes aritméticos.
- **Inventarios:** solo se aceptan inventarios propios (backpack/hotbar) o contenedores abiertos y accesibles.
- **Datos del cliente:** favoritos, bloqueos, listas de crafteo y listas de metales tienen topes y validación de existencia.
- **Config/save:** JSON inválido no tumba el servidor; los valores numéricos se normalizan antes de usarse.
- **Rendimiento:** ningún renderer o tick listener itera entidades/bloques sin throttle o caché cuando el coste depende del mundo cargado.

## Matriz de Ejecución

| ID | Prioridad | Cambio objetivo | Archivos principales | Pruebas | Verificación |
|---|---|---|---|---|---|
| A1 | P0 | Validar depósito de aleaciones: distancia, interacción abierta, política, limpieza de crisol calculada en servidor, topes de listas y rate limit | `ServerInventoryExecutor.cs`, `AlloyCalculatorModels.cs`, `SeraphQoLServerConfig.cs`, `SeraphQoLModSystem.cs` | `AlloyDepositSecurityTests` | `dotnet test` |
| A2 | P0 | Atar `AlloyScan` a la posición del jugador, exigir política y cooldown; no escanear coordenadas arbitrarias | `ServerInventoryExecutor.cs`, `SeraphQoLModSystem.cs` | `AlloyScanSecurityTests` | `dotnet test` |
| A3 | P0 | Agregar carrito por `SellingSlotIndex`, deduplicar, tope de líneas y aritmética `long`/`checked` | `ComerciantesModSystem.cs` | `TradeCartSecurityTests` | `dotnet test` |
| A4 | P0 | Topear y validar favoritos y slots bloqueados (claves, longitud, cantidad, clases de inventario) | `FavoritesManager.cs`, `LockedSlotsService.cs`, `SeraphQoLModSystem.cs` | `ClientInputLimitTests` | `dotnet test` |
| B1 | P1 | Topes para `Candidates`, `MetalCodes`, `SlotIngredientCodes`; rate limit de escaneos y reutilización del escaneo del depósito | `ServerInventoryExecutor.cs`, `SeraphQoLModSystem.cs` | `RequestLimitTests` | `dotnet test` |
| B2 | P1 | Validar `InventoryId` contra inventarios propios/abiertos y alcance físico; claim check | `ServerInventoryExecutor.cs` | `InventoryRequestValidationTests` | `dotnet test` |
| B3 | P1 | Parseo tolerante de saves/configs, `Normalize()` en `ComerciantesConfig`, rechazo de `NaN`/`Infinity` y valores fuera de rango | `WorldSaturationRegistry.cs`, `KnownTradersRegistry.cs`, `ComerciantesConfig.cs`, `LootProfileLoader.cs`, `ConfigValueParser.cs` | `PersistenceRobustnessTests`, `ComerciantesConfigTests`, `ConfigValueParserTests` | `dotnet test` |
| B4 | P1 | Inspección de comerciantes solo para conocidos o a distancia; separar “inspeccionar” de “instant trade” | `ComerciantesModSystem.cs` | `TraderInspectionTests` | `dotnet test` |
| B5 | P1 | Fallback seguro de `TryOpenTradeDialog` cuando el canal/modo no está confirmado | `TraderDialogPatch.cs` | `TradeDialogCompatibilityTests` (si aplica) | build + manual |
| C1 | P2 | `AnimalSexIndicatorRenderer`: throttle de datos, caché por entidad/estado, ray trace cacheado, sin LINQ/strings por frame | `AnimalSexIndicatorRenderer.cs` | prueba de caché/estado si se extrae dominio | build + perfilado manual |
| C2 | P2 | `OnRenderSlotGrid`: precalcular códigos, cachear favoritos por `ItemId`, salida temprana y sin `ToString()` por frame | `SeraphQoLModSystem.cs`, `FavoritesManager.cs` | `SlotOverlayCacheTests` | build + perfilado manual |
| C3 | P2 | `BeehiveAlertRenderer`: caché de colmenas, escaneo por movimiento/intervalo, sin recorrido completo cada 750 ms | `BeehiveAlertRenderer.cs` | `BeehiveScanCacheTests` | build + perfilado manual |
| C4 | P2 | `HotbarRefillMonitor`: tick más lento, caché de códigos por slot, listas reutilizadas y sin LINQ por tick | `HotbarRefillMonitor.cs` | `HotbarRefillMonitorTests` (si se extrae lógica) | build + perfilado manual |
| C5 | P2 | `GroundItemHighlightRenderer` y `SlotIndicatorRenderer`: reducir asignaciones por frame, reutilizar vectores, TTL/invalidación por eventos | `GroundItemHighlightRenderer.cs`, `SlotIndicatorRenderer.cs` | `GroundItemHighlightPlannerTests`, `SlotIndicatorPlannerTests` | build + perfilado manual |
| C6 | P2 | LRU con tope en cachés de actividad, texturas y metadatos; limpieza periódica | `ItemActivityItemMetadataCache.cs`, `ItemActivityCardRenderer.cs`, `AnimalSexIndicatorRenderer.cs`, `RadialRenderHelper.cs` | `ItemActivityMetadataCacheTests` | `dotnet test` |
| C7 | P2 | Debounce de ConfigLib, compilación de patrones y consultas de block entities en lugar de `WalkBlocks` masivo | `SeraphQoLModSystem.cs`, `ComerciantesModSystem.cs`, `CodePatternMatcher.cs`, `ServerInventoryExecutor.cs` | `CodePatternMatcherTests`, `ConfigApplyDebounceTests` | `dotnet test` + build |
| D1 | Cierre | Tests, build de paquetes, changelogs, i18n/publisher si aplica, Zero Dead Code y recomendación SemVer en chat | `tests/*`, `changelogs/unreleased.md`, `publisher/*` | suite completa | `dotnet test` + `package-mods.ps1 -BuildOnly` |

## Fase A — Seguridad P0

### A1. Depósito de aleaciones autoritativo

- **Dominio nuevo:** `AlloyDepositGuard` (o validador equivalente) puro, sin `ICoreAPI`, que recibe distancia, posición de fogata, política, cantidades de listas y estado del crisol; devuelve `Allowed`/`Rejected` con motivo interno.
- **Servidor:** antes de tocar el crisol, validar:
  - distancia del jugador a `FirepitPos` contra un máximo de interacción (constante, p. ej. 6.0 bloques);
  - `BlockEntityFirepit` + `InventorySmelting` existentes;
  - política `EnableInventoryManagement` activa;
  - claim check en la posición y en contenedores de destino;
  - `MetalCodes`/`MetalItemsNeeded`/`MetalMaxItemsAllowed` con longitudes iguales y dentro de tope;
  - `FuelItemCode` no vacío solo si `DepositFuel`, y validado contra el ítem aceptado.
- **Limpieza del crisol:** el servidor calcula `maxByMetal` a partir de la receta/estado real; las listas del cliente no pueden forzar extracción total.
- **Extracción:** `StoreOrDropExtractedStack` solo entrega al jugador lo que el servidor autorizó; el resto vuelve a contenedores válidos o queda en la fogata.
- **Rate limit:** máximo de depósitos por jugador con ventana fija (p. ej. 2/s).

### A2. Escaneo de aleaciones

- El centro del escaneo es la posición del jugador; `FirepitPos` solo se acepta si está dentro del radio de interacción.
- Exigir `EnableInventoryManagement` y `AllowHandbookNearbyCrafting`/política equivalente para escanear contenedores ajenos.
- Validar que el bloque en `FirepitPos` sea una fogata válida antes de devolver resultados.
- Cachear el último scan por jugador/posición/radio durante 1-2 s y aplicar rate limit.

### A3. Integridad del carrito de compra

- Agregar `BuyCartLine` por `SellingSlotIndex` antes de validar stock (`PackCount` suma por slot).
- Tope de líneas (p. ej. 32) y de `PackCount` contra stock acumulado.
- Usar `long` para costes/ingresos y `checked` o saturación controlada; prohibir negativos.
- Recalcular precio y stock en servidor; no confiar en precios del cliente.
- Rechazar carritos con slots inválidos, nulos o duplicados fuera de rango.

### A4. Favoritos y slots bloqueados

- Validar `ItemCode` contra `World.Collectibles` y limitar longitud (p. ej. 128) y cantidad por jugador (p. ej. 512).
- Aceptar solo clases de inventario conocidas (`backpack`, `hotbar` y las declare explícitamente el servidor).
- Limitar `SlotIndices` (p. ej. 256) y descartar índices fuera de rango.
- Rate limit por jugador; evitar `MarkPathDirty` repetido sin cambio real.

### Checklist Fase A

- [x] A1. Depósito de aleaciones validado en servidor (distancia, sesión abierta, política, listas acotadas, fuel validado y rate limit).
- [x] A2. Escaneo de aleaciones atado a posición, fogata existente, política y rate limit.
- [x] A3. Carrito de comercio agregado por slot, deduplicado, acotado y con coste `long`.
- [x] A4. Favoritos y slots bloqueados con validación de forma/capacidad y rate limit.

## Fase B — Seguridad P1

### B1. Topes de listas y reutilización de escaneos

- `HandbookFillGridPacket.Candidates`: máximo 10-30; validar `SlotIngredientCodes.Count <= Width * Height`; rechazar duplicados.
- `AlloyDepositPacket.MetalCodes`: máximo 8-16; longitudes iguales; descartar códigos vacíos.
- `OnServerAlloyDeposit` reutiliza los contenedores ya resueltos para el depósito y evita el `HandleAlloyScan` redundante.
- Rate limit común para Store Nearby, Alloy Scan y Handbook Scan.

### B2. Validación de inventarios

- `SortInventory` y `QuickStore` aceptan solo:
  - backpack/hotbar del jugador, o
  - inventario de un block entity actualmente abierto, dentro de distancia y con claim permitido.
- Si la API no expone esa información, comparar contra `OpenedInventories` y `GetOwnInventory` + posición del block entity.

### B3. Config y save robustos

- `WorldSaturationRegistry.ImportStateJson` y `KnownTradersRegistry.ImportStateJson`: `try/catch` + validación de esquema + fallback vacío.
- `ComerciantesConfig.Normalize()`: clamps para radios, factores, curva, recuperación, duración y distancia; rechazo de `NaN`/`Infinity`.
- `LootProfileLoader.Parse`: capturar también errores estructurales y tolerar entradas nulas.
- `ConfigValueParser.TryInt`: conversión segura de `long`/`double` a `int` con clamp.

### B4. Inspección de comerciantes

- `InspectTraderRequest` exige comerciante conocido en el directorio del jugador o distancia válida.
- Con `EnableInstantTrade`, los snaps conocidos siguen disponibles; la inspección en vivo requiere distancia.
- Mantener el comercio físico y el instantáneo con las mismas reglas actuales.

### B5. Fallback de diálogo de comercio

- Si el canal `tradersoverhaul` no está disponible o el otro lado no tiene el mod, no suprimir el diálogo nativo.
- Mantener el flujo custom solo cuando el handshake/estado de mod esté confirmado.

### Checklist Fase B

- [x] B1. Topes de candidatos/ingredientes, rate limit de escaneos y reutilización del escaneo del depósito de aleaciones.
- [x] B2. `InventoryId` validado contra backpack/hotbar y contenedores abiertos dentro de distancia/claim.
- [x] B3. Parseo tolerante de saves/configs, normalización de `ComerciantesConfig`, límites de overrides y `TryInt` seguro.
- [x] B4. Inspección de comerciantes limitada a conocidos o distancia física.
- [x] B5. Fallback al diálogo nativo cuando el canal custom no está conectado.

## Fase C — Rendimiento

### C1. `AnimalSexIndicatorRenderer`

- Separar “datos” de “render”: recalcular estados a 4-10 Hz y reutilizar el snapshot entre frames.
- Cachear por `EntityId` + hash de estado (salud, generación, preñez, variante) y descartar entradas al despawn/descarga.
- Cachear el ray trace de selección durante un frame o intervalo corto; no ejecutarlo cada frame.
- Eliminar `LINQ`, `string.Join` y claves interpoladas del camino por frame.

### C2. `OnRenderSlotGrid`

- Calcular el código de ítem una sola vez por slot y reutilizarlo para favoritos, bloqueos y matching.
- Cachear favoritos por `ItemId`/código con una versión incrementada al togglear; invalidar al abrir/cerrar inventario.
- Salir temprano si no hay modo activo ni hover.
- No construir strings de código por frame.

### C3. `BeehiveAlertRenderer`

- Escanear solo cuando el jugador se mueva más de N bloques o cada 2-3 s; cachear posiciones de colmenas.
- Sustituir el `Contains("beehive")` por comparación de ID/código precompilado.
- Limitar el radio máximo operativo y evitar recorrer el cubo completo en cada tick.

### C4. `HotbarRefillMonitor`

- Tick a 100-250 ms; actualizar solo slots modificados mediante eventos de inventario.
- Cachear el código por slot (`collectibleId/stackSize`) y reutilizar listas/`_pending`.
- Eliminar LINQ de `OpenedGuis` y de `_pending` en el tick.

### C5. Ground items y slot indicators

- `GroundItemHighlightRenderer`: bajar frecuencia de `GetEntitiesAround`, reutilizar `Vec3d`/`Vec4f` y limitar indicadores.
- `SlotIndicatorRenderer`: invalidar por `SlotModified` o TTL mayor (500 ms), cachear por `(collectible, stackSize, atributos relevantes)`.
- Mantener el render visual idéntico; el `Project` de la API puede seguir asignando si no hay overload, documentarlo como excepción.

### C6. Cachés acotadas

- `ItemActivityItemMetadataCache`: LRU con tope 512-2048 y limpieza al salir del mundo.
- `AnimalSexIndicatorRenderer` y `RadialRenderHelper`: LRU en lugar de vaciar todas las texturas al llegar al tope.
- `ItemActivityCardRenderer`: cachear el modelo/tarjeta por `ItemActivityRecord` y regenerar solo al cambiar cantidad/estado.

### C7. ConfigLib y patrones

- Debounce/coalescing de 200-500 ms en `OnServerConfigLibSettingChanged`, `OnClientConfigLibSettingChanged` y `PushLiveRefreshAfterConfigChange`.
- Evitar reaplicar política/entidades si el valor no cambió.
- Precompilar patrones de `CodePatternMatcher` y cachear `Matches` por código de bloque.
- Reemplazar `WalkBlocks` masivo por consulta de block entities o iteración de chunks cuando sea posible.

### Checklist Fase C

- [x] C1. `AnimalSexIndicatorRenderer` con escaneo a 10 Hz, caché por entidad y ray trace cacheado.
- [x] C2. `OnRenderSlotGrid` con códigos de item cacheados y sin `ToString()` por slot/frame.
- [x] C3. `BeehiveAlertRenderer` con escaneo por movimiento/intervalo y caché de colmenas.
- [x] C4. `HotbarRefillMonitor` a 10 Hz, con listas reutilizadas y sin LINQ por tick.
- [x] C5. Ground items a 5 Hz, vectores reutilizados y slot indicators con TTL mayor.
- [x] C6. LRU acotada para metadatos de actividad y límites para cachés de tarjetas.
- [x] C7. Debounce de ConfigLib, patrones precompilados y caché de elegibilidad por block id.

## Fase D — Verificación y Cierre

- Ejecutar `dotnet test VintageStoryMods.sln --no-restore -m:1`.
- Ejecutar `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`.
- Confirmar Zero Dead Code: sin código comentado, métodos sin uso, `[ProtoMember]` sin consumidor ni claves de lang huérfanas.
- Actualizar `mods/seraph-qol/changelogs/unreleased.md` y `mods/comerciantes/changelogs/unreleased.md`:
  - `Security` para validaciones y límites.
  - `Changed`/`Fixed` para rendimiento y robustez.
- Actualizar `publisher/description.html` y `metadata.md` solo si hay cambio visible o nueva opción.
- i18n (`en`, `es-es`, `es-419`, `ru`) solo si se agregan mensajes/opciones.
- Recomendar bump SemVer por mod únicamente en el chat.

## Archivos Clave

### Seraph QoL

- `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs`
- `mods/seraph-qol/src/Inventory/FavoritesManager.cs`
- `mods/seraph-qol/src/Inventory/LockedSlotsService.cs`
- `mods/seraph-qol/src/Alloy/AlloyCalculatorModels.cs`
- `mods/seraph-qol/src/Alloy/AlloyDepositService.cs`
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`
- `mods/seraph-qol/src/Visuals/AnimalSexIndicatorRenderer.cs`
- `mods/seraph-qol/src/Visuals/BeehiveAlertRenderer.cs`
- `mods/seraph-qol/src/Visuals/SlotIndicatorRenderer.cs`
- `mods/seraph-qol/src/Exploration/GroundItemHighlightRenderer.cs`
- `mods/seraph-qol/src/Client/HotbarRefillMonitor.cs`
- `mods/seraph-qol/src/Client/ItemActivityCardRenderer.cs`
- `mods/seraph-qol/src/Inventory/ItemActivityItemMetadataCache.cs`
- `mods/seraph-qol/src/Common/CodePatternMatcher.cs`
- `mods/seraph-qol/src/Config/SeraphQoLServerConfig.cs`
- `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
- `mods/seraph-qol/src/Config/EffectiveServerPolicy.cs`

### Comerciantes

- `mods/comerciantes/src/ComerciantesModSystem.cs`
- `mods/comerciantes/src/Config/ComerciantesConfig.cs`
- `mods/comerciantes/src/Economy/WorldSaturationRegistry.cs`
- `mods/comerciantes/src/Economy/PriceCalculator.cs`
- `mods/comerciantes/src/Directory/KnownTradersRegistry.cs`
- `mods/comerciantes/src/Patches/TraderDialogPatch.cs`
- `mods/comerciantes/src/Network/TraderPackets.cs`

### Tests

- `tests/SeraphQoL.Tests/AlloyDepositSecurityTests.cs`
- `tests/SeraphQoL.Tests/AlloyScanSecurityTests.cs`
- `tests/SeraphQoL.Tests/ClientInputLimitTests.cs`
- `tests/SeraphQoL.Tests/AlloyDepositSecurityTests.cs`
- `tests/SeraphQoL.Tests/ClientInputLimitTests.cs`
- `tests/SeraphQoL.Tests/PlayerRequestThrottleTests.cs`
- `tests/SeraphQoL.Tests/ItemActivityItemMetadataCacheTests.cs`
- `tests/SeraphQoL.Tests/CodePatternMatcherTests.cs`
- `tests/SeraphQoL.Tests/LootProfileTests.cs`
- `tests/SeraphQoL.Tests/AssemblyInfo.cs`
- `tests/Comerciantes.Tests/TradeCartSecurityTests.cs`
- `tests/Comerciantes.Tests/ComerciantesConfigTests.cs`
- `tests/Comerciantes.Tests/KnownTradersRegistryTests.cs`
- `tests/Comerciantes.Tests/WorldSaturationRegistryTests.cs`
- `tests/Utils.Tests/ConfigValueParserTests.cs`

## Checklist de Cierre

- [x] A. Seguridad P0 implementada y probada (aleaciones, escaneo, carrito, favoritos/bloqueos).
- [x] B. Seguridad P1 implementada y probada (topes, inventarios, config/save, inspección, fallback de diálogo).
- [x] C. Rendimiento implementado y validado por build + perfilado manual donde no hay test puro.
- [x] D. `dotnet test` completo en verde.
- [x] E. `package-mods.ps1 -BuildOnly` exitoso.
- [x] F. Zero Dead Code confirmado.
- [x] G. Changelogs de ambos mods actualizados.
- [x] H. i18n/publisher actualizados si corresponde (sin nuevas opciones ni mensajes visibles).
- [x] I. Recomendación SemVer reportada solo en chat.

## Notas

- Las validaciones de seguridad no agregan opciones nuevas salvo que el operador necesite tuning; los límites base son constantes del servidor.
- No se modifican los contratos ProtoBuf existentes; los cambios son de validación y límites en servidor.
- Las pruebas de render/OpenGL/Cairo se validan por compilación, build de paquete y perfilado manual; la lógica pura extraíble se cubre con xUnit.
- Cada fase se puede cerrar y verificar de forma independiente antes de avanzar a la siguiente.
