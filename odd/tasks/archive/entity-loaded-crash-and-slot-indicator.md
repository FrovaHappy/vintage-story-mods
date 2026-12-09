# Task: Crash al cargar entidades en multijugador e indicador de slot invisible en ítems nuevos

- **Origen:** `mods/seraph-qol` (`seraphqol`). Reportes de usuarios: `@Roflnomish` (crash al unirse un segundo jugador) e `@Insufficnt` (mismo crash en `ClientEventManager.TriggerEntityLoaded`; ítems nuevos sin Slot Status Indicator).
- **Estado:** `completed`
- **Archivos clave:**
  - `mods/seraph-qol/src/Client/WorldItemLedger.cs`
  - `mods/seraph-qol/src/Client/ItemActivityMonitor.cs`
  - `mods/seraph-qol/src/Client/ItemActivityActivationGate.cs`
  - `mods/seraph-qol/src/Visuals/SlotIndicatorPlanner.cs`
  - `mods/seraph-qol/src/Exploration/ProjectileTrackerService.cs`
  - `tests/SeraphQoL.Tests/VisualIndicatorsTests.cs`
  - `tests/SeraphQoL.Tests/ItemActivityActivationGateTests.cs`
  - `mods/seraph-qol/changelogs/unreleased.md`
  - `mods/seraph-qol/publisher/description.html`
  - `AGENT.md` (§7)

## Objetivo y Alcance

Eliminar el crash `Collection was modified; enumeration operation may not execute` en `TriggerEntityLoaded` al cargar entidades en multijugador y mostrar el indicador de durabilidad a llenado completo (verde) en ítems nuevos, tal como espera el usuario.

## Decisiones cerradas

### Indicador de durabilidad

- `SlotIndicatorPlanner.Evaluate` acepta durabilidad `1.0` (ítem nuevo): se elimina la exclusión `dur < 0.999f` de la rama de durabilidad. El resto de prioridades y la exclusión de preparación (`prep < 0.999f`) no cambian.
- La barra de durabilidad vanilla se sigue sustituyendo por el relleno del indicador cuando está activado, también en ítems nuevos.

### Suscripciones a eventos de entidades (cliente)

- `WorldItemLedger` se suscribe a `OnEntitySpawn`/`OnEntityLoaded`/`OnEntityDespawn` una sola vez en el constructor. `Start()`/`Stop()` solo alternan el estado interno y limpian la siembra; nunca modifican la lista de handlers de `capi.Event`.
- `WorldItemLedger.Dispose()` desuscribe una sola vez (guarda `_disposed`; `Start()` es no-op tras dispose).
- `OnEntitySpawn`/`OnEntityLoaded` ignoran eventos cuando el ledger no está iniciado (`_started == false`). `OnEntityDespawn` conserva su limpieza actual.
- `SeedLoadedItems()` itera sobre una copia (`ToArray()`) de `LoadedEntities.Values`.

### Activación idempotente del monitor de actividad

- Nueva puerta pura `ItemActivityActivationGate` (`src/Client/ItemActivityActivationGate.cs`, `internal`, mismo patrón que `AssetPolicyApplyGate`) con `Decide(enabled, isActive)`:
  - `(true, true)` → `AlreadyActive` (no-op)
  - `(true, false)` → `Activate`
  - `(false, true)` → `Deactivate`
  - `(false, false)` → `StayInactive`
- `ItemActivityMonitor.Initialize()` aplica la puerta con su campo `_ledgerActive`: `Activate` hace `Reset()` + suscripción + `ledger.Start()`; `Deactivate` hace `Reset()`; los casos no-op retornan sin tocar handlers ni estado. `Reset()` pone `_ledgerActive = false`.
- El lambda `PlayerEntitySpawn` de `SeraphQoLModSystem` no cambia: con las dos decisiones anteriores, ninguna ruta de activación muta handlers de eventos de entidades durante el despacho de carga.

### Tracker de proyectiles (servidor)

- `ProjectileTrackerServer.Start()` queda protegido por guarda `_started` (idempotente).
- `ProjectileTrackerServer.Dispose()` desuscribe `OnEntitySpawn`/`OnEntityLoaded`/`OnEntityDespawn`, desregistra el tick y limpia el estado.

### Excepción declarada (AGENT §2.3)

- El cableado contra la API del juego (`IEventAPI`, `ICoreClientAPI`) no es ejecutable en tests sin el juego: se valida por compilación en la suite completa y empaquetado `-BuildOnly`. La lógica pura (`SlotIndicatorPlanner`, `ItemActivityActivationGate`) sí lleva pruebas TDD.

## Checklist

- [x] 1. Contratos / tipos: `ItemActivityActivationGate` + enum `ItemActivityActivation`.
- [x] 2. Pruebas unitarias (TDD, Red primero): durabilidad `1.0` → `Durability` a llenado completo no urgente; `0.999` → `Durability`; `ShowDurability=false` con `1.0` → `None`; los 4 casos de `ItemActivityActivationGate.Decide`.
- [x] 3. Implementación: planner, `WorldItemLedger` (suscripción única en ctor, guardas, snapshot, `Dispose` único), `ItemActivityMonitor` (puerta + `_ledgerActive`), `ProjectileTrackerServer` (guarda + desuscripción en `Dispose`).
- [x] 4. Documentación: `unreleased.md` con entradas `Fixed` mencionando a `@Roflnomish` e `@Insufficnt`; `publisher/description.html`; regla de bug reports de usuarios en `AGENT.md` §7; fila P0 en `odd/tasks/index.md`.
- [x] 5. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1` (599 pruebas en verde en la suite final), `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` (0 errores) y Zero Dead Code. QA en juego confirmada por el usuario (crash de multijugador e indicador de ítem nuevo).
