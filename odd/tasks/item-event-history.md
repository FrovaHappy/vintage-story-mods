# Task: `ItemEvent` e historial canónico de ítems

- **Origen:** `mods/seraph-qol` (`seraphqol`).
- **Estado:** `in-progress` (planificado; sin implementación todavía).
- **Tamaño:** Sustancial / multi-módulo (`mods/seraph-qol`, `tests/SeraphQoL.Tests`).
- **Orden de ejecución:** Fase 0 (contratos/pruebas) → Fase 1 (identidad + ledger) → Fase 2 (fuentes + tracking) → Fase 3 (historial) → Fase 4 (notificaciones) → Fase 5 (retiro del sistema anterior y verificación) → Fase 6 (autoridad servidor, posterior) → Fase 7 (seguimiento de recetas, futuro).
- **Alcance inicial:** Fases 0-5, solo cliente. El servidor autoritativo y el seguimiento de recetas quedan preparados por el modelo, pero no se implementan en esta entrega.
- **Relaciones:**
  - `to-migration.md`: inventario de debug/UI heredados; el nuevo sistema no debe profundizar el acoplamiento a `ModDebug`.
  - `odd/tasks/shared-policy-authority.md`: base de config/red; la Fase 6 reutiliza `SettingsService` y `NetworkGateway`.
  - `odd/tasks/archive/seraphqol-inventory-and-particle-bugfixes.md`: consistencia de cantidades y totales (cerrado); comparte la verificación de stacks.
  - `odd/tasks/item-pickup-and-drop-history.md`: ODD anterior, conservado como referencia de la iteración 2 y de la QA visual.
  - `odd/tasks/crafting-tracking.md`: referencia del sistema de seguimiento de crafteo; consume `Craft`, `RecipeId` y `TransactionId` de este ledger.

## Objetivo y Alcance

Reemplazar el sistema actual de actividad de ítems por un pipeline de observaciones y eventos canónicos que elimine filas repetidas, cantidades infladas y falsos positivos al abrir/cerrar inventarios estructurales (creativo, vendedor, ropa o mochila).

El resultado esperado es:

1. **Observaciones separadas de eventos:** las fuentes emiten `ItemObservation` crudas; solo el tracking puede convertirlas en `ItemEvent` canónicos.
2. **Un evento canónico por fila de historial:** el ledger no fusiona; la agrupación es solo visual en la proyección de notificaciones.
3. **Regla de par origen/destino:** sin un par creíble no hay evento. Los cambios estructurales se descartan.
4. **Identidad estable:** el contenido mutable de una mochila o el estado de durabilidad no cambian la identidad del ítem.
5. **Totales en proyección:** `(total)` se calcula desde el baseline de posesión y los eventos ordenados; no se guarda en el evento.
6. **Historial y notificaciones desacoplados:** ambos leen el ledger, filtran distinto y no se modifican entre sí.
7. **Preparación para recetas:** el ledger conserva `TransactionId`, `CorrelationId` y `RecipeId`, y puede retener movimientos internos con `Visible=false`.

Fuera de alcance de las Fases 0-5: interfaz de recetas, persistencia del historial entre sesiones, autoridad de servidor en multijugador, cambios de balance y rediseño visual distinto al actual.

## Decisiones cerradas

### 1. Pipeline único

```text
fuentes (inventario, mundo, drop, contenedor, mods)
  -> ItemObservationSources
  -> ItemTrackingSystem (delay de asentamiento + emparejamiento)
  -> ItemEventLedger (append-only, sin fusiones)
       -> ItemHistoryProjection (filas del historial)
       -> ItemNotificationProjection (cola visual del overlay)
```

- El delay de asentamiento se aplica **una sola vez**, en `ItemTrackingSystem`.
- El historial y las notificaciones leen eventos canónicos, nunca observaciones crudas.
- Ninguna proyección escribe en el ledger.

### 2. Modelo de dominio

- `ItemKey` es la identidad estable y comparable.
- `ItemStackState` contiene durabilidad, temperatura y contenido mutable; no participa de la igualdad.
- `ItemObservation` es una observación de una fuente, con dirección y endpoint.
- `ItemEvent` es la transferencia canónica ya emparejada.
- `ItemHistoryEntry` y `ItemNotification` son modelos de proyección, no de dominio.

### 3. Regla central: sin par no hay evento

| Escenario | Origen | Destino | Evento | Visible |
|---|---|---|---|---|
| Recoger del suelo | World | PlayerInventory/Hotbar/Backpack | `Pickup` | Sí |
| Tirar al suelo | PlayerInventory/Hotbar/Backpack | World | `Drop` | Sí |
| Guardar en cofre | PlayerInventory/Hotbar/Backpack | Container | `Store` | Sí |
| Sacar de cofre | Container | PlayerInventory/Hotbar/Backpack | `Retrieve` | Sí |
| Mover hotbar ↔ mochila ↔ character | PlayerInventory | PlayerInventory | `InternalMove` | No |
| Craftear | Crafting/PlayerInventory | PlayerInventory/Crafting | `Craft` | Según configuración futura |
| Comprar/vender | Trade | PlayerInventory | `Trade` | Sí (Fase 6) |
| Abrir/cerrar creativo o vendedor | — | — | Ninguno | No |
| Reescritura de contenido de mochila | — | — | Ninguno | No |

- Un cambio de slot sin contraparte se descarta; no se sintetiza un evento “probable”.
- Un `Drop` directo por hook autoritativo sí puede emitirse sin ganancia de inventario, porque el hook es la fuente autoritativa del destino `World`.
- Un `Pickup` de mundo requiere despawn/recogida y ganancia de inventario correlacionada.
- Los contenedores requieren observar ambos lados; el vendedor y el creativo no son contenedores de posesión.
- Una diferencia de cantidad entre origen y destino invalida el evento; se registra y se descarta, no se emite parcial.

### 4. Identidad estable

- `ItemKey` se construye con `ItemId`, `ItemClass`, `Code` y atributos de variante visual estables.
- Se excluyen de `ItemKey`: `durability`, `temperature`, `transitionstate`, `backpack`, `contents`, `inventory`, `placed_addons` y cualquier atributo reescrito por un GUI.
- El nombre visible se resuelve una vez y se cachea; no forma parte de la igualdad.
- Cambiar el contenido de una mochila no genera `remove` + `add` de la mochila.

### 5. Cantidades y totales

- `ItemEvent.Quantity` es siempre positivo; el signo visual se deriva de `Kind`, `Source` y `Destination`.
- `(total)` se calcula en `ItemHistoryProjection`/`ItemNotificationProjection` a partir del baseline de `PossessionTracker` y los eventos ordenados.
- `TotalAfter` no se guarda en `ItemEvent` ni en `ItemObservation`.
- El tracking no fusiona cantidades; dos recogidas consecutivas producen dos eventos canónicos.
- La agrupación visual del overlay puede sumar cantidades de una ventana de presentación, pero no altera el ledger ni el historial.

### 6. Historial y notificaciones

- `ItemHistoryProjection` produce una fila por evento visible; no fusiona filas.
- `ItemHistoryProjection` filtra por configuración, tipo de evento y `Visible`.
- `ItemNotificationProjection` decide qué se muestra, agrupa solo para presentación, aplica límites de cola y nunca reescribe eventos.
- Limpiar el historial vacía el ledger, reinicia `PossessionTracker` y emite `HistoryCleared`; no requiere persistencia.

### 7. Reemplazo total del sistema anterior

- No hay dual-write ni adaptadores de compatibilidad entre el sistema viejo y el nuevo.
- Se eliminan `ItemActivityTracker`, `ItemActivityMonitor`, `ItemActivityOverlayRenderer`, `ItemActivitySlotState`, `ItemActivityReconciler` y `WorldItemLedger`.
- Se conservan como presentación `GuiDialogItemActivityHistory`, `ItemActivityCardRenderer`, `ItemActivityHistoryListElement`, `ItemActivityLayoutCalculator` y `ItemActivityTextureCache`, adaptados a los nuevos modelos de proyección.
- Se conservan las claves de configuración, el hotkey, los textos y el comportamiento visual aprobado.
- El sistema viejo solo se retira cuando las Fases 0-4 cubren sus casos y las pruebas de regresión están en verde.

### 8. Cliente primero, servidor después

- Fases 0-5: observaciones y eventos generados en cliente; no se añaden paquetes nuevos.
- Fase 6: el servidor pasa a ser autoritativo para trade, contenedores y multijugador; el cliente solo conserva observaciones como pistas.
- La Fase 6 reutiliza `NetworkGateway` y el modelo versionado de `shared-policy-authority.md`; no crea un canal paralelo.
- El cliente dedicado mantiene su réplica read-only; el cliente single-player no genera autoridad de servidor.

### 9. Preparación para seguimiento de recetas

- `ItemEvent` incluye `TransactionId`, `CorrelationId` y `RecipeId` opcionales.
- `ItemEventKind` reserva `Craft` y `InternalMove` para que el futuro sistema de recetas pueda reconstruir consumo/producción sin cambiar el ledger.
- Los movimientos internos pueden persistir en el ledger con `Visible=false`; las proyecciones actuales los ignoran.
- No se implementa UI, cálculo de recetas ni persistencia de recetas en este ODD.

## Modelo de tipos

```csharp
public enum ItemEndpointKind
{
    World,
    PlayerInventory,
    Hotbar,
    Backpack,
    Character,
    Container,
    Crafting,
    Trade,
    Mod,
    Unknown
}

public enum ItemObservationDirection
{
    EnteringPlayer,
    LeavingPlayer,
    Internal
}

public enum ItemObservationOrigin
{
    Direct,
    Inferred,
    Mod,
    Server
}

public enum ItemEventKind
{
    Pickup,
    Drop,
    Store,
    Retrieve,
    Craft,
    Trade,
    Loot,
    InternalMove,
    ModTransfer
}

public enum ItemEventOrigin
{
    Direct,
    Inferred,
    Mod,
    Server
}

public sealed record ItemKey(
    string ItemId,
    string ItemClass,
    string Code,
    string VariantAttributes);

public sealed record ItemStackState(
    int? Durability,
    float? Temperature,
    string? ContentsJson,
    string? PlacedAddonsJson);

public sealed record ItemEndpoint(
    ItemEndpointKind Kind,
    string? InventoryId,
    int? SlotId,
    string? OwnerId,
    string? ModId);

public sealed record ItemObservation(
    long TimestampMs,
    ItemKey Item,
    int Quantity,
    ItemEndpoint Endpoint,
    ItemObservationDirection Direction,
    ItemObservationOrigin Origin,
    string? CorrelationId,
    string? TransactionId);

public sealed record ItemEvent(
    Guid EventId,
    long TimestampMs,
    ItemKey Item,
    int Quantity,
    ItemEndpoint Source,
    ItemEndpoint Destination,
    ItemEventKind Kind,
    ItemEventOrigin Origin,
    string? CorrelationId,
    string? TransactionId,
    string? RecipeId,
    string? AudienceId,
    bool Visible);

public sealed record ItemHistoryEntry(
    Guid EventId,
    long TimestampMs,
    ItemKey Item,
    string DisplayName,
    int Quantity,
    ItemEventKind Kind,
    int TotalAfter,
    ItemEndpoint Source,
    ItemEndpoint Destination,
    string Sign);

public sealed record ItemNotification(
    Guid EventId,
    long TimestampMs,
    ItemKey Item,
    string DisplayName,
    int Quantity,
    int TotalAfter,
    ItemEventKind Kind,
    string Sign);
```

## Implementación por fases

### Fase 0 — Contratos y pruebas

- Crear `ItemEventModels.cs` con enums, `ItemKey`, `ItemStackState`, `ItemEndpoint`, `ItemObservation`, `ItemEvent` y modelos de proyección.
- Crear `ItemEventReconciler` puro: recibe observaciones y devuelve eventos candidatos, sin `ICoreAPI`.
- Crear fixtures sintéticos para:
  - abrir/cerrar creativo con ropa y mochila;
  - abrir/cerrar vendedor;
  - recogida de mundo;
  - drop directo;
  - guardar/sacar de cofre;
  - movimiento hotbar ↔ mochila;
  - reescritura de contenido de mochila.
- Pruebas RED de identidad, emparejamiento, cantidades, descarte de estructurales y totales.
- No se conecta todavía al juego.

### Fase 1 — Identidad estable y ledger

- Implementar `ItemKey` con atributos estables y `ItemStackState` separado.
- Crear `ItemEventLedger` append-only con capacidad circular y `Clear()`.
- `ItemEventLedger` no fusiona, no ordena por cantidad y no calcula totales.
- Pruebas: capacidad, limpieza, orden, eventos inmutables y ausencia de mutación por proyecciones.

### Fase 2 — Fuentes, posesión y tracking

- Crear `ItemObservationSources` con fuentes de inventario de posesión, inventario abierto, mundo, drop y mods.
- Crear `PossessionTracker` con baseline al inicializar/cambiar de mundo y totales por `ItemKey`.
- Crear `ItemTrackingSystem` con cola de observaciones, delay de asentamiento, emparejamiento y descarte.
- Conectar inventario/hotbar/mochila/character, `WorldItemLedger` y el hook de drop.
- Excluir creativo, vendedor y cambios estructurales de la generación de eventos.
- Pruebas de regresión de Fase 0 conectadas a las fuentes reales.

### Fase 3 — Proyección de historial

- Crear `ItemHistoryProjection` con filtros y cálculo de `TotalAfter`.
- Adaptar `GuiDialogItemActivityHistory` y `ItemActivityHistoryListElement` a `ItemHistoryEntry`.
- Mantener filtros All/Pickups/Drops, tiempos relativos, botón de limpiar y el lenguaje visual actual.
- `HistoryCleared` vacía ledger y reinicia baseline.

### Fase 4 — Proyección de notificaciones

- Crear `ItemNotificationProjection` con cola, límites y agrupación visual.
- Adaptar `ItemActivityOverlayRenderer` y `ItemActivityCardRenderer` a `ItemNotification`.
- Eliminar la doble fusión actual: la única agrupación permitida es la de presentación.
- Mantener configuración de anclaje, offsets, duración, máximo de entradas y filtros.

### Fase 5 — Retiro del sistema anterior y verificación

- Eliminar `ItemActivityTracker`, `ItemActivityMonitor`, `ItemActivityOverlayRenderer`, `ItemActivitySlotState`, `ItemActivityReconciler` y `WorldItemLedger`.
- Actualizar `SeraphQoLModSystem`, parches, config, i18n, publisher y changelog.
- Confirmar Zero Dead Code y que no quedan referencias al pipeline viejo.
- Verificar SP y MP dedicado con las pruebas de regresión.

### Fase 6 — Autoridad de servidor (posterior)

- El servidor emite eventos canónicos para trade, contenedores y multijugador.
- El cliente envía observaciones solo como pistas; el servidor valida, empareja y publica.
- Reutilizar `NetworkGateway` y el versionado de `shared-policy-authority.md`.
- No iniciar hasta cerrar las Fases 0-5 y la Fase 3-4 de la política compartida.

### Fase 7 — Seguimiento de recetas (futuro)

- Usar `RecipeId`, `TransactionId` y `CorrelationId` para reconstruir consumo/producción.
- Consumir `Craft` e `InternalMove` del ledger sin cambiar el contrato.
- El contrato de crafteo, la fuente de grilla y las proyecciones están definidos en [`crafting-tracking.md`](./crafting-tracking.md).
- No se implementa en esta tarea.

## Archivos clave

- `mods/seraph-qol/src/Inventory/ItemEvents/ItemEventModels.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemEventLedger.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemEventReconciler.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemTrackingSystem.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/PossessionTracker.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemObservationSources.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemHistoryProjection.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemNotificationProjection.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemActivityModels.cs` (retirar/reemplazar)
- `mods/seraph-qol/src/Inventory/ItemActivityTracker.cs` (retirar)
- `mods/seraph-qol/src/Inventory/ItemActivityReconciler.cs` (retirar)
- `mods/seraph-qol/src/Inventory/ItemActivitySlotState.cs` (retirar)
- `mods/seraph-qol/src/Client/ItemActivityMonitor.cs` (retirar)
- `mods/seraph-qol/src/Client/ItemActivityOverlayRenderer.cs` (retirar)
- `mods/seraph-qol/src/Client/WorldItemLedger.cs` (retirar/reemplazar por fuente)
- `mods/seraph-qol/src/Client/GuiDialogItemActivityHistory.cs` (adaptar)
- `mods/seraph-qol/src/Client/ItemActivityCardRenderer.cs` (adaptar)
- `mods/seraph-qol/src/Client/ItemActivityHistoryListElement.cs` (adaptar)
- `mods/seraph-qol/src/Patches/SeraphQoLItemActivityPatches.cs` (adaptar a fuente de drop)
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
- `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
- `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
- `tests/SeraphQoL.Tests/ItemEventIdentityTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/ItemEventLedgerTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/ItemTrackingSystemTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/ItemHistoryProjectionTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/ItemNotificationProjectionTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/ItemEventRegressionTests.cs` (nuevo)

## Checklist

- [ ] **Fase 0 — Contratos y pruebas**
  - [ ] `ItemEventModels.cs` con enums y records
  - [ ] `ItemEventReconciler` puro
  - [ ] Fixtures de creativo, vendedor, cofre, drop y mochila
  - [ ] Pruebas RED de identidad, emparejamiento y cantidades
- [ ] **Fase 1 — Identidad y ledger**
  - [ ] `ItemKey` estable sin atributos mutables
  - [ ] `ItemStackState` separado
  - [ ] `ItemEventLedger` append-only con capacidad y limpieza
  - [ ] Pruebas de orden, capacidad e inmutabilidad
- [ ] **Fase 2 — Fuentes y tracking**
  - [ ] `ItemObservationSources` (inventario, mundo, drop, mods)
  - [ ] `PossessionTracker` con baseline
  - [ ] `ItemTrackingSystem` con delay y emparejamiento
  - [ ] Creativo/vendedor/estructuras sin eventos
  - [ ] Contenedores con par Store/Retrieve
  - [ ] Pruebas de regresión conectadas
- [ ] **Fase 3 — Historial**
  - [ ] `ItemHistoryProjection`
  - [ ] `TotalAfter` calculado en proyección
  - [ ] Diálogo adaptado a `ItemHistoryEntry`
  - [ ] Limpiar historial reinicia baseline
- [ ] **Fase 4 — Notificaciones**
  - [ ] `ItemNotificationProjection`
  - [ ] Overlay adaptado a `ItemNotification`
  - [ ] Agrupación solo visual, sin doble fusión
  - [ ] Configuración y límites preservados
- [ ] **Fase 5 — Retiro y verificación**
  - [ ] Eliminar tracker/monitor/overlay/slot state/reconciler/WorldItemLedger viejos
  - [ ] Actualizar ModSystem, parches, config, i18n, publisher y changelog
  - [ ] Zero Dead Code
  - [ ] `dotnet test VintageStoryMods.sln --no-restore -m:1`
  - [ ] `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`
  - [ ] Smoke SP y MP dedicado
- [ ] **Fase 6 — Servidor (posterior)**
  - [ ] Eventos autoritativos de trade/contenedor/multijugador
  - [ ] `NetworkGateway` reutilizado
  - [ ] Cliente solo como pista
- [ ] **Fase 7 — Recetas (futuro)**
  - [ ] `RecipeId`/`TransactionId` en el ledger
  - [ ] Reconstrucción de consumo/producción
  - [ ] Sin cambios de contrato

## Pruebas de regresión

1. Abrir/cerrar creativo con mochila y ropa equipadas → cero eventos.
2. Abrir/cerrar vendedor → cero eventos.
3. Comprar/vender → un solo evento, cantidad correcta (Fase 6).
4. Recoger ítem → un evento, `(total)` correcto.
5. Drop + re-pickup → un drop y un pickup, sin duplicados.
6. Hotbar ↔ mochila → `InternalMove` con `Visible=false`, sin fila de historial.
7. Guardar/sacar de cofre → un evento con origen/destino correctos.
8. Cambiar contenido de mochila → sin remove/add.
9. Dos recogidas seguidas del mismo ítem → dos eventos canónicos; overlay puede agrupar solo visualmente.
10. Limpiar historial → baseline de totales reiniciado.

## Notas

- El comportamiento visible debe permanecer igual durante las Fases 0-5: mismas claves de config, mismos textos y misma estética del overlay/historial.
- `ModDebug` no debe ser una dependencia nueva del dominio; si se usa en la transición, queda detrás de la migración de `to-migration.md`.
- La identidad estable es la corrección clave para el bug de mochilas/ropa al abrir creativo o vendedor; no se resuelve solo con ventanas de deduplicación.
- El ledger no persiste entre sesiones; se reinicia al cambiar de mundo o limpiar el historial.
