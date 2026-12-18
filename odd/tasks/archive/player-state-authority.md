# Task: Autoridad de estado por jugador

- **Origen:** Fase 6 de [`shared-policy-authority.md`](../shared-policy-authority.md).
- **Estado:** `completed` (2026-12-18). SP confirmado por el usuario; MP simulado.
- **Tamaño:** Sustancial (`mods/seraph-qol`, `tests/SeraphQoL.Tests`).
- **Cierre:** 6A verificada. El seguimiento de 6B pasa a [P2](../item-event-history.md).
- **Alcance:** el servidor es autoritativo del estado por jugador; el cliente mantiene una réplica read-only versionada. Los comandos del cliente son intenciones validadas en servidor.

## Objetivo

Cerrar la deuda que quedó fuera de la Fase 6 original: favoritos, slots bloqueados e item activity dejan de ser estado mutable del cliente o del `ModSystem` y pasan a un contrato versionado por jugador, reutilizando `NetworkGateway`.

## Decisiones

### 6A — Favoritos y slots bloqueados

- El servidor mantiene un `PlayerStateSnapshot` inmutable por jugador con `Version` monotónica.
- Los comandos existentes `UpdateFavoritePacket` y `UpdateLockedSlotsPacket` siguen siendo las intenciones; el servidor valida límites y permisos de propiedad (siempre el jugador de la conexión).
- El servidor persiste favoritos en `WatchedAttributes` (clave existente `seraphQolFavorites`) y locks en `WatchedAttributes` (clave nueva `seraphQolLockedSlots`), para sobrevivir reconexiones y guardados.
- El servidor publica un snapshot completo al entrar el jugador y después de cada cambio aceptado.
- El cliente aplica solo snapshots con `Version` mayor; descarta duplicados y fuera de orden.
- La UI, planificadores y servicios de cliente leen la réplica (`PlayerStateRegistry`), no `SeraphQoLClientConfig.LockedSlots` ni mutan `WatchedAttributes` de favoritos.
- Los locks locales existentes en `SeraphQoLClientConfig.LockedSlots` se migran una sola vez al servidor por cliente y luego la config local deja de ser la fuente de verdad.
- Los consumidores de servidor (`ServerInventoryExecutor`, `ServerAutoLootService`) siguen usando `LockedSlotsService`, ahora alimentado por la misma autoridad por jugador.

### 6B — Item activity

- El rediseño de [`item-event-history.md`](../item-event-history.md) determinará la integración de Item Activity.
- Cuando ese ODD cierre sus Fases 0-5, esta tarea solo conectará la proyección resultante al mismo `NetworkGateway` y al versionado por jugador; no se duplica el ledger ni el reconciliador actuales.

## Modelo de tipos

```csharp
public sealed record PlayerStateSnapshot
{
    public uint Version { get; init; }
    public IReadOnlySet<string> Favorites { get; init; }
    public IReadOnlyDictionary<string, IReadOnlySet<int>> LockedSlots { get; init; }
}

public sealed class PlayerStateRegistry
{
    public PlayerStateSnapshot State { get; }
    public event Action<PlayerStateSnapshot>? StateChanged;
    public bool TryApply(PlayerStateSyncPacket packet);
    public bool IsFavorite(string itemCode);
    public bool IsSlotLocked(string inventoryClass, int slotIndex);
    public void Reset();
}
```

## Plan de implementación

### Fase 6A.1 — Contratos y pruebas

- Crear `PlayerStateSnapshot` inmutable con colecciones case-insensitive.
- Crear `PlayerStateRegistry` y `PlayerStateSyncPacket` versionado.
- Pruebas: defaults, round-trip ProtoBuf, snapshot viejo/duplicado rechazado, snapshot nuevo aplicado, `Reset()` permite una versión menor tras cambiar de mundo.

### Fase 6A.2 — Servidor autoritativo

- Crear `PlayerStateService` con versiones por jugador y persistencia en `WatchedAttributes`.
- Migrar los handlers de favoritos y locks para validar, persistir, incrementar versión y devolver snapshot.
- Cargar locks persistidos al entrar el jugador; limpiar estado en memoria al desconectar.
- Mantener `LockedSlotsService` como lector de servidor para inventario/autoloot.

### Fase 6A.3 — Cliente read-only

- Registrar `PlayerStateSyncPacket` en `NetworkGateway`.
- Reemplazar lecturas de favoritos y locks en UI/planificadores por `PlayerStateRegistry`.
- Convertir toggles en comandos sin mutación local; eliminar el push de locks desde config en cada spawn.
- Migrar una vez los locks locales y limpiar el estado de la réplica al salir del mundo.

### Fase 6B — Item activity (bloqueada)

- No iniciar hasta cerrar `item-event-history.md` Fases 0-5.
- No crear un segundo ledger ni un canal paralelo.

## Archivos clave

- `mods/seraph-qol/src/PlayerState/PlayerStateSnapshot.cs` (nuevo)
- `mods/seraph-qol/src/PlayerState/PlayerStateRegistry.cs` (nuevo)
- `mods/seraph-qol/src/PlayerState/PlayerStateService.cs` (nuevo)
- `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`
- `mods/seraph-qol/src/Network/NetworkGateway.cs`
- `mods/seraph-qol/src/Inventory/FavoritesManager.cs`
- `mods/seraph-qol/src/Inventory/LockedSlotsService.cs`
- `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs`
- `mods/seraph-qol/src/Loot/ServerAutoLootService.cs`
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/src/Client/EquipLightClientService.cs`
- `mods/seraph-qol/src/Client/HotbarRefillMonitor.cs`
- `mods/seraph-qol/src/Handbook/HandbookRecipeService.cs`
- `mods/seraph-qol/src/Alloy/AlloyDepositService.cs`
- `tests/SeraphQoL.Tests/PlayerStateSnapshotTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/PlayerStateRegistryTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/PlayerStatePacketTests.cs` (nuevo)

## Checklist

- [x] **Fase 6A.1 — Contratos y pruebas**
  - [x] `PlayerStateSnapshot` inmutable
  - [x] `PlayerStateRegistry` con rechazo de versiones viejas/duplicadas
  - [x] `PlayerStateSyncPacket` versionado y round-trip
- [x] **Fase 6A.2 — Servidor autoritativo**
  - [x] `PlayerStateService` con versión por jugador
  - [x] Favoritos y locks persistidos en `WatchedAttributes`
  - [x] Handlers validan, aplican y publican snapshot
  - [x] Carga al entrar y limpieza al desconectar
- [x] **Fase 6A.3 — Cliente read-only**
  - [x] `NetworkGateway` registra el snapshot
  - [x] UI/planificadores leen `PlayerStateRegistry`
  - [x] Toggles solo envían comandos
  - [x] Migración única de locks locales
  - [x] `Reset()` al salir del mundo
- [x] Seguimiento de 6B trasladado a P2; implementación pendiente.
- [x] **Verificación**
  - [x] `dotnet test VintageStoryMods.sln --no-restore -m:1` (2026-12-18: 823 en total, 0 fallos)
  - [x] `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`
  - [x] 2026-12-18: 30 pruebas `PlayerState` superadas, incluida una simulación de 16 jugadores durante 8 rondas con reconexiones y paquetes obsoletos.
  - [x] SP: cierre confirmado por el usuario para persistencia y migración.
  - [x] MP automatizado: dos UID intercalados, versiones independientes, baja y recarga de atributos binarios, paquetes serializados, reinicio del servidor y comandos inválidos. La entrega de red del motor queda fuera de la simulación.
  - [x] Migración automatizada: confirmar los índices enviados antes de limpiar la configuración. Tras una desconexión, importar solo inventarios sin bloqueos; mochila y barra rápida se comprueban por separado.

## Relaciones

- [`shared-policy-authority.md`](../shared-policy-authority.md): autoridad de política compartida y `NetworkGateway` que esta tarea reutiliza.
- [`item-event-history.md`](../item-event-history.md): dueño del futuro pipeline de item activity.
- [`security-performance-hardening.md`](../security-performance-hardening.md): límites de entrada y validación de red.
