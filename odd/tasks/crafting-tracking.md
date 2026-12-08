# Task: Seguimiento de crafteo (referencia)

- **Origen:** `mods/seraph-qol` (`seraphqol`).
- **Estado:** `reference` (diseño de referencia; no implementar todavía).
- **Tamaño:** Sustancial / multi-módulo (`mods/seraph-qol`, `tests/SeraphQoL.Tests`).
- **Dependencias:** `item-event-history.md` Fases 0-6 y `shared-policy-authority.md` Fases 1-4.
- **Relaciones:**
  - `odd/tasks/item-event-history.md`: dueño del ledger `ItemEvent`; este ODD consume `Craft`, `InternalMove`, `RecipeId` y `TransactionId`.
  - `odd/tasks/shared-policy-authority.md`: autoridad de servidor, `SettingsService` y `NetworkGateway` para la réplica cliente.
  - `odd/tasks/improved-handbook-recipes.md`: identidad de recetas, `GridRecipe` y auto-relleno de grilla; cerrado, se conserva como referencia.
  - `odd/tasks/handbook-nearby-and-missing-highlight.md`: disponibilidad de ingredientes y cofres cercanos; cerrado, se conserva como referencia.
  - `odd/tasks/index.md`: índice de prioridades; este documento queda como referencia futura.

## Objetivo y Alcance

Definir el contrato y la arquitectura para registrar crafteos como eventos canónicos, reutilizando el ledger de `item-event-history.md`, de forma que:

1. Cada ejecución de crafteo produzca **una fila canónica de historial** con receta, estación, entradas consumidas, salidas y devoluciones.
2. Los ítems individuales consumidos/producidos queden como `ItemEvent` hijos, enlazados por `TransactionId = CraftId`, sin duplicar filas.
3. El servidor sea autoritativo en multijugador; el cliente mantenga una réplica read-only para UI y notificaciones.
4. El sistema quede preparado para un futuro **seguimiento de receta**: progreso por receta, primera/última vez, conteo y procedencia de ingredientes.
5. No se confunda una coincidencia de receta (`MatchesGridRecipe`) o una previsualización con un crafteo real.

**Alcance inicial de la referencia:** contratos, fuente de grilla (`GridRecipe`), transacción, escritura en ledger y proyección de historial. La UI, las notificaciones y las estaciones no-grid quedan en fases posteriores.

**Fuera de alcance:** cambios de balance, recetas nuevas, auto-craft, cola de crafteo, persistencia entre sesiones y rediseño visual.

## Decisiones cerradas

### 1. Autoridad

- El **servidor** es el único que emite `CraftHistoryEntry` canónicos.
- El parche de `GridRecipe.ConsumeInput` se registra solo en `ICoreServerAPI`; el cliente no crea transacciones canónicas.
- El cliente observa para UI inmediata, pero no escribe el ledger autoritativo.
- En single-player, el servidor integrado es el autoritativo; el cliente solo refleja la réplica.
- En multijugador dedicado, el cliente recibe los eventos del servidor por `NetworkGateway`.
- El servidor valida la transacción; una observación cliente sin confirmación del servidor no genera fila canónica.

### 2. Un crafteo, una fila

- `CraftHistoryEntry` es la fila canónica del historial.
- Cada entrada/salida individual es un `ItemEvent` con `Kind = Craft` y el mismo `TransactionId`.
- La proyección agrupa por `TransactionId` y `RecipeId`; no fusiona crafteos distintos por tiempo ni por ítem.
- Una receta con múltiples salidas sigue siendo una sola fila con varias líneas de salida.
- Una receta con devolución (por ejemplo, un contenedor reutilizable) registra la devolución como línea separada, no como una segunda fila.

### 3. Commit, no coincidencia

- `IEventAPI.MatchesGridRecipe` se usa solo como pista de candidato; nunca confirma un crafteo.
- El commit ocurre en el postfijo de `GridRecipe.ConsumeInput`, después de que el juego consumió los ingredientes y puso la salida.
- Si `ConsumeInput` devuelve `false`, no se emite evento.
- El prefijo captura el estado de los inputs antes del consumo; el postfijo captura la salida y confirma la transacción.
- Una misma llamada a `ConsumeInput` produce como máximo un `CraftHistoryEntry`; se usa estado de invocación (`__state`), no ventanas de tiempo.

### 4. Identidad de receta

- `RecipeId` se toma de `RecipeBase.RecipeId`.
- Si una receta no tiene `RecipeId`, se construye una clave estable (`CraftRecipeKey`) a partir de tipo de receta, salida y patrón/ingredientes resueltos.
- La clave no incluye atributos mutables del output (durabilidad, contenido, temperatura).
- `RecipeId`/`CraftRecipeKey` es obligatorio para emitir un evento; sin clave no hay fila canónica.

### 5. Inputs y outputs

- Los inputs se capturan desde `ItemSlot[]` antes del consumo, incluyendo cantidad, `ItemStackState`, durabilidad y si se consumen.
- Las herramientas no consumidas se registran con `Consumed = false` y `DurabilityBefore`/`DurabilityAfter`.
- Los outputs se capturan desde la salida real del crafteo; `GridRecipe.Output` es el fallback cuando no hay acceso al slot de salida.
- Las devoluciones se registran como `Returned = true` y no cuentan como output nuevo.
- Los movimientos internos de la grilla se registran como `InternalMove` con `Visible = false` y no aparecen en el historial.

### 6. Estaciones

- Cada estación implementa `ICraftObservationSource` y produce `CraftObservation` + `CraftCommit` con el mismo contrato.
- Fase 1: grilla de crafteo (`GridRecipe`).
- Fases posteriores: cocina, horno/fundición, yunque, barril y tallado, cada una con su adaptador.
- Una estación no puede escribir directamente en el ledger; solo el `CraftTransactionTracker` lo hace.
- La estación se modela con `CraftStation` (tipo, código, posición e inventario), no con strings libres.

### 7. Historial y progreso

- `CraftHistoryProjection` lee el ledger y emite `CraftHistoryEntry`; no escribe en el ledger.
- `CraftNotificationProjection` es opcional y solo decide presentación.
- `CraftProgressProjection` queda reservada para el futuro: conteo por receta, primera/última ejecución y procedencia de ingredientes.
- El historial de crafteo es de sesión; no se persiste entre mundos salvo decisión futura explícita.

### 8. Privacidad y audiencia

- Por defecto, el jugador local solo ve sus propios crafteos.
- `CraftHistoryEntry` incluye `PlayerId`; la proyección filtra por jugador local.
- La estación compartida puede registrar `PlayerId` de quien craftea, pero no expone el historial de otros jugadores.
- Un futuro `AudienceId` permitirá trade/recetas multijugador sin cambiar el contrato.

## Modelo de tipos

```csharp
public enum CraftRecipeKind
{
    Grid,
    Cooking,
    Smelting,
    Smithing,
    Barrel,
    Knapping,
    Other
}

public enum CraftOrigin
{
    Direct,
    Inferred,
    Mod,
    Server
}

public sealed record CraftStation(
    CraftRecipeKind Kind,
    string? Code,
    string? PositionKey,
    string? InventoryId);

public sealed record CraftInput(
    ItemKey Item,
    ItemStackState State,
    int Quantity,
    bool Consumed,
    bool Returned,
    int? DurabilityBefore,
    int? DurabilityAfter,
    ItemEndpoint Source);

public sealed record CraftOutput(
    ItemKey Item,
    ItemStackState State,
    int Quantity);

public sealed record CraftObservation(
    long TimestampMs,
    string RecipeKey,
    string? RecipeName,
    CraftRecipeKind Kind,
    string PlayerId,
    CraftStation Station,
    IReadOnlyList<CraftInput> Inputs,
    string TransactionId,
    CraftOrigin Origin);

public sealed record CraftCommit(
    string TransactionId,
    long TimestampMs,
    string RecipeKey,
    string? RecipeName,
    CraftRecipeKind Kind,
    string PlayerId,
    CraftStation Station,
    IReadOnlyList<CraftInput> Inputs,
    IReadOnlyList<CraftOutput> Outputs,
    CraftOrigin Origin);

public sealed record CraftHistoryEntry(
    Guid CraftId,
    long TimestampMs,
    string RecipeKey,
    string? RecipeName,
    CraftRecipeKind Kind,
    CraftStation Station,
    IReadOnlyList<CraftInput> Inputs,
    IReadOnlyList<CraftOutput> Outputs,
    int OutputCount,
    string PlayerId);

public sealed record CraftProgressEntry(
    string RecipeKey,
    int CraftCount,
    long FirstCraftedMs,
    long LastCraftedMs,
    int TotalOutput,
    string? LastStationCode);
```

`CraftProgressEntry` queda reservado; no se implementa en la primera entrega.

## Pipeline

```text
MatchesGridRecipe (pista, sin commit)
        │
GridRecipe.ConsumeInput prefix/postfix
        │
CraftObservationSource (grilla)
        │
CraftTransactionTracker (correlación + dedupe + snapshot)
        │
ItemEventLedger (Kind=Craft / InternalMove, TransactionId=CraftId, RecipeId=RecipeKey)
        │
        ├── CraftHistoryProjection -> CraftHistoryEntry
        ├── CraftNotificationProjection (opcional)
        └── CraftProgressProjection (futuro)
```

Reglas del pipeline:

- El prefijo de `ConsumeInput` crea un `CraftObservation` con los inputs y un `TransactionId` nuevo.
- El postfijo lee `__result`; si es `false`, descarta la observación.
- Si es `true`, construye `CraftCommit` con los outputs y lo entrega al tracker.
- El tracker escribe un `ItemEvent` por input consumido, uno por output y uno por devolución; todos comparten `TransactionId` y `RecipeId`.
- Los `ItemEvent` de crafteo usan `Source`/`Destination` con `ItemEndpointKind.Crafting` y la estación correspondiente.
- La proyección de historial agrupa por `TransactionId`; el `CraftHistoryEntry` resultante es la única fila visible.

## Puntos de integración en Vintage Story

- **Evento de coincidencia:** `IEventAPI.MatchesGridRecipe` con `MatchGridRecipeDelegate(IPlayer, GridRecipe, ItemSlot[], int)`; solo pista, no commit.
- **Commit de grilla:** Harmony prefijo/postfijo en `GridRecipe.ConsumeInput(IPlayer, ItemSlot[], int)`; el prefijo captura inputs, el postfijo confirma y captura output.
- **Receta:** `RecipeBase.RecipeId`, `GridRecipe.Output`, `GridRecipe.ResolvedIngredients`, `GridRecipe.Width/Height`, `GridRecipe.Shapeless`.
- **Salida exacta:** cuando esté disponible, `CollectibleObject.ConsumeCraftingIngredients(ItemSlot[], ItemSlot, IRecipeBase)` se usa para leer el slot de salida; `GridRecipe.Output` es el fallback.
- **Registro de recetas:** `IWorldAccessor.GridRecipes` para lookup y `ICoreServerAPI.RegisterCraftingRecipe` para recetas de mods.
- **Otras recetas:** `IEventAPI.MatchesRecipe` y adaptadores por estación; no se implementan en Fase 1.
- **Cliente/servidor:** el servidor dedicado y el servidor integrado de single-player son autoritativos; el cliente dedicado recibe la réplica.

## Fases

### Fase 0 — Contratos y pruebas

- Crear los records/enums de este documento en `src/Crafting/`.
- Implementar `CraftRecipeKey` puro y `CraftTransactionTracker` puro.
- Pruebas unitarias de agrupación, dedupe, inputs/outputs y claves de receta.
- No se toca Harmony ni red.

### Fase 1 — Fuente de grilla y transacción

- Implementar `GridCraftObservationSource` con Harmony en `GridRecipe.ConsumeInput`.
- Resolver `RecipeKey` desde `RecipeBase.RecipeId` o clave estable.
- Capturar inputs antes del consumo y outputs después.
- Ignorar coincidencias, previsualizaciones y `ConsumeInput` fallidos.
- Pruebas de crafteo shaped/shapeless, 2x2/3x3, herramienta no consumida y devolución.

### Fase 2 — Ledger e historial

- Escribir `ItemEvent` de crafteo en el ledger de `item-event-history.md`.
- Implementar `CraftHistoryProjection` agrupando por `TransactionId`.
- Adaptar `GuiDialogItemActivityHistory` para mostrar filas de crafteo sin duplicar las filas de ítems.
- Pruebas de una fila por crafteo, múltiples salidas y devoluciones.

### Fase 3 — Réplica cliente y notificaciones

- Reutilizar `NetworkGateway` de `shared-policy-authority.md`.
- El servidor publica `CraftHistoryEntry`/`CraftCommit`; el cliente aplica solo eventos más nuevos.
- `CraftNotificationProjection` opcional, con la misma regla de una notificación por crafteo.
- Pruebas SP/MP: sin duplicados, sin eventos de otros jugadores.

### Fase 4 — Estaciones no-grid

- Adaptadores para cocina, horno/fundición, yunque, barril y tallado.
- Cada adaptador implementa `ICraftObservationSource` y se valida con pruebas de estación.
- No se cambia el contrato del ledger.

### Fase 5 — Progreso y procedencia (futuro)

- `CraftProgressProjection`: conteo, primera/última ejecución y total producido por receta.
- Procedencia de ingredientes: usar `Source` de cada `ItemEvent` para saber si vino de mochila, hotbar, cofre o mundo.
- Sin persistencia hasta que se decida explícitamente.

## Archivos clave

- `mods/seraph-qol/src/Crafting/CraftModels.cs` (nuevo)
- `mods/seraph-qol/src/Crafting/CraftRecipeKey.cs` (nuevo)
- `mods/seraph-qol/src/Crafting/CraftObservationSources.cs` (nuevo)
- `mods/seraph-qol/src/Crafting/CraftTransactionTracker.cs` (nuevo)
- `mods/seraph-qol/src/Crafting/CraftLedgerWriter.cs` (nuevo)
- `mods/seraph-qol/src/Crafting/CraftHistoryProjection.cs` (nuevo)
- `mods/seraph-qol/src/Crafting/CraftNotificationProjection.cs` (nuevo, Fase 3)
- `mods/seraph-qol/src/Crafting/CraftProgressProjection.cs` (nuevo, futuro)
- `mods/seraph-qol/src/Patches/SeraphQoLCraftingPatches.cs` (nuevo)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemEventModels.cs` (consumir contrato existente)
- `mods/seraph-qol/src/Inventory/ItemEvents/ItemEventLedger.cs` (consumir contrato existente)
- `mods/seraph-qol/src/Client/GuiDialogItemActivityHistory.cs` (adaptar proyección)
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs` (solo presentación)
- `mods/seraph-qol/src/Network/SeraphQoLPackets.cs` (Fase 3)
- `tests/SeraphQoL.Tests/CraftRecipeKeyTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/CraftTransactionTrackerTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/CraftHistoryProjectionTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/CraftTrackingRegressionTests.cs` (nuevo)

## Pruebas de regresión

1. Crafteo shaped 2x2 produce una fila con inputs y output correctos.
2. Crafteo shaped 3x3 produce una fila, sin importar la posición de la receta en la grilla.
3. Crafteo shapeless produce una fila.
4. Receta con múltiples outputs produce una fila con varias líneas de salida.
5. Herramienta no consumida se registra con durabilidad antes/después y no como input consumido.
6. Receta con devolución registra la devolución sin duplicar la salida.
7. Coincidencia de receta sin `ConsumeInput` no emite evento.
8. `ConsumeInput` fallido no emite evento.
9. Dos crafteos seguidos de la misma receta producen dos filas, no una fusión.
10. Movimientos internos de la grilla no aparecen como filas visibles.
11. En MP, el servidor es autoritativo y el cliente no duplica.
12. En SP, el servidor integrado emite una sola fila.

## Checklist

- [ ] **Fase 0 — Contratos y pruebas**
  - [ ] Records/enums de crafteo
  - [ ] `CraftRecipeKey` puro
  - [ ] `CraftTransactionTracker` puro
  - [ ] Pruebas de agrupación y dedupe
- [ ] **Fase 1 — Grilla**
  - [ ] Harmony en `GridRecipe.ConsumeInput`
  - [ ] Snapshot de inputs y outputs
  - [ ] `RecipeKey` desde `RecipeId`/fallback
  - [ ] Pruebas shaped/shapeless/herramienta/devolución
- [ ] **Fase 2 — Ledger e historial**
  - [ ] `ItemEvent` de crafteo
  - [ ] `CraftHistoryProjection`
  - [ ] Adaptar diálogo de historial
  - [ ] Pruebas de una fila por crafteo
- [ ] **Fase 3 — Réplica cliente**
  - [ ] `NetworkGateway` para crafteo
  - [ ] Rechazo de eventos viejos/duplicados
  - [ ] Notificación opcional
  - [ ] Pruebas SP/MP
- [ ] **Fase 4 — Estaciones**
  - [ ] Cocina
  - [ ] Horno/fundición
  - [ ] Yunque
  - [ ] Barril
  - [ ] Tallado
- [ ] **Fase 5 — Progreso (futuro)**
  - [ ] `CraftProgressProjection`
  - [ ] Procedencia de ingredientes
  - [ ] Persistencia (solo si se decide)

## Notas

- Este documento es una **referencia de diseño**; no se implementa hasta cerrar `item-event-history.md` Fases 0-6 y `shared-policy-authority.md` Fases 1-4.
- No se añaden claves de config ni paquetes nuevos en esta etapa.
- La identidad de ítems y el estado de stack provienen de `item-event-history.md`; no se duplican reglas.
- El seguimiento de recetas no debe escribir en el ledger ni en la config; solo lee proyecciones.
- La UI de historial existente se adapta; no se crea un diálogo paralelo.
