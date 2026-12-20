# Task: Fuente única de verdad para política compartida

- **Origen:** `mods/seraph-qol` (`seraphqol`).
- **Estado:** `completed` (Fases 0-5 y 7; Fase 6 trasladada a [`player-state-authority.md`](./archive/player-state-authority.md)).
- **Tamaño:** Sustancial / multi-módulo (`mods/seraph-qol`, `tests/SeraphQoL.Tests`).
- **Orden de ejecución:** Fase 0 (contratos/pruebas) → Fase 1 (`SharedPolicy`) → Fase 2 (aplicación/ownership) → Fase 3 (`SettingsService`) → Fase 4 (red versionada) → Fase 5 (fachada read-only) → Fase 6 (trasladada a `player-state-authority.md`) → Fase 7 (limpieza/verificación).
- **Alcance inicial:** política derivada + assets (fauna, stacks, mochilas, flags de inventario/autoloot). El estado por jugador (favoritos, locks, item activity) se trasladó a [`player-state-authority.md`](./archive/player-state-authority.md).

## Objetivo y Alcance

Eliminar la clase de bugs de superposición cliente/servidor reemplazando la aplicación dispersa de `EffectiveServerPolicy` por un contrato inmutable y versionado, con un único dueño de escritura por dato y una réplica de solo lectura en el cliente.

El resultado esperado es:

1. **Un solo origen de intención:** config/JSON/ConfigLib producen una `SharedPolicy` inmutable; ningún servicio de assets vuelve a leer o mutar config por su cuenta.
2. **Un solo pipeline de aplicación:** cada dominio aplica la política de forma idempotente desde una base inmutable, con un dueño explícito (servidor integrado, servidor dedicado o cliente dedicado).
3. **Un solo contrato de red:** snapshots versionados; el cliente ignora versiones viejas o repetidas. Los comandos siguen siendo intenciones validadas por servidor.
4. **Lectura desacoplada:** UI, renderers y parches Harmony consumen una fachada read-only (`ISharedStateReader`), no el `ModSystem` completo.
5. **Sin bucles ConfigLib:** se elimina el push bidireccional y el flag `_suppressConfigLibEvents`; ConfigLib queda como adaptador de entrada, no como dueño del estado.

Fuera de alcance de las Fases 0-5: cambios de balance, nuevas features de gameplay, rediseño visual, migración de `ModDebug` y de la UI hardcodeada (seguimiento en `to-migration.md`).

## Decisiones cerradas

### 1. Autoridad y ownership

- **Servidor:** único dueño de la política compartida y de su aplicación sobre definiciones de assets.
- **Cliente dedicado:** mantiene una réplica read-only de la política y aplica políticas de assets localmente porque tiene instancias de `CollectibleObject`/`EntityProperties` propias.
- **Cliente single-player:** no aplica políticas de assets; el servidor integrado es dueño de las instancias compartidas. El cliente solo refleja la réplica para UI y diálogos.
- La decisión se centraliza en `PolicyOwnership` y `PolicyOwnershipResolver`; se elimina el chequeo disperso de `AssetPolicyApplyGate`.
- Las escrituras del cliente son **intenciones** de ConfigLib, validadas por servidor con `Privilege.controlserver` y clamps. El cliente nunca muta la política autoritativa.

### 2. Inmutabilidad y versión

- `SharedPolicy` es un `record` inmutable compuesto por sub-políticas: `FaunaPolicy`, `StackPolicy`, `BackpackPolicy`, `InventoryPolicy`, `AutoLootPolicy`.
- Cada publicación tiene un `Version` monotónico por servidor.
- `ServerPolicySyncPacket` conserva sus `[ProtoMember]` actuales y añade `Version` como miembro nuevo.
- El cliente aplica un snapshot solo si `packet.Version > currentVersion`; descarta duplicados y paquetes fuera de orden.
- El servidor publica un snapshot al aceptar un cambio, al entrar un jugador y al cargar la partida.

### 3. Base inmutable e idempotencia

- Cada módulo captura su baseline una sola vez por proceso y por instancia, antes de aplicar cualquier política.
- `Apply(policy)` calcula siempre desde el baseline, nunca desde el valor ya modificado.
- Aplicar la misma política dos veces debe producir el mismo estado final.
- La restauración a `Vanilla` devuelve el baseline original.
- El baseline vive detrás de un contrato (`IPolicyModule.CaptureBaseline`) y no en cachés ad-hoc dispersas.

### 4. Config como intención, no como estado

- `SeraphQoLServerConfig` y `SeraphQoLClientConfig` siguen siendo los archivos canónicos (`seraphqol-server.json`, `seraphqol.json`).
- `SettingsService` es el único punto que muta la config del servidor: valida, normaliza, construye la nueva `SharedPolicy`, incrementa `Version` y publica.
- Los presets se expanden dentro de `SettingsService`/`PolicyBuilder`, sin escribir de vuelta a ConfigLib.
- La config del cliente sigue siendo local y no forma parte de `SharedPolicy`.

### 5. ConfigLib unidireccional

- ConfigLib es un adaptador de entrada.
- En servidor, sus eventos invocan `SettingsService.TryPreview` y mutan solo un borrador; la política canónica no cambia.
- En cliente, los settings de servidor viajan por el protocolo nativo de ConfigLib, que valida `controlserver`; el guardado/cierre envía `SettingsCommitRequest` y solo entonces el servidor aplica el borrador con `CommitDraft`.
- El servidor envía previews del borrador (presets expandidos) a los admins para que los controles dependientes no queden en valores unitarios; no escribe la config de ConfigLib desde el cliente ni reescribe el JSON combinado en cada edición.
- Se eliminan: `_suppressConfigLibEvents`, `TryPush*ToConfigLib`, `PersistConfigLibSnapshotToJson`, `GetAllConfigLibKeys`, `StoreConfigEntries`, `ReadServerConfigFromConfigLib` y el manejo de claves de servidor en el evento de cliente.
- Se conserva una migración única desde el formato combinado legado; después se retiran `MergeServerSettingsIfCombinedNewer`, `LoadServerConfigFromCombined` y `StoreMergedConfig`.

### 6. Red separada por responsabilidad

- **Comandos:** intención del cliente, validada y limitada en servidor.
- **Snapshots:** estado compartido autoritativo, versionado.
- **Notificaciones:** efectos ya confirmados (remesh, resultados, waypoints).
- `NetworkGateway` centraliza registro de canal, tipos, validación y throttling. Los handlers no escriben política directamente.
- Los `[ProtoMember]` existentes no se renumeran.

### 7. Composición por dominio, no God Object

- No existe una clase maestra mutable con todas las propiedades.
- Existe una fachada read-only (`SharedStateRegistry`/`ISharedStateReader`) sobre un snapshot inmutable.
- Cada dominio tiene su módulo de aplicación (`IPolicyModule`) y su calculadora pura.
- Red, eventos y config son infraestructura, no sub-estados del objeto compartido.

## Modelo de tipos

```csharp
public sealed record SharedPolicy
{
    public uint Version { get; init; }
    public FaunaPolicy Fauna { get; init; } = FaunaPolicy.Vanilla;
    public StackPolicy Stacks { get; init; } = StackPolicy.Vanilla;
    public BackpackPolicy Backpacks { get; init; } = BackpackPolicy.Vanilla;
    public InventoryPolicy Inventory { get; init; } = InventoryPolicy.Default;
    public AutoLootPolicy AutoLoot { get; init; } = AutoLootPolicy.Disabled;
}

public enum PolicyOwnership
{
    Server,
    DedicatedClient,
    SinglePlayerClient
}

public static class PolicyOwnershipResolver
{
    public static PolicyOwnership Resolve(bool isClient, bool isSinglePlayer);
    public static bool ShouldApplyAssetPolicy(PolicyOwnership ownership);
}

public interface IPolicyModule
{
    string ModuleId { get; }
    void CaptureBaseline(ICoreAPI api);
    void Apply(ICoreAPI api, SharedPolicy policy, PolicyOwnership ownership);
}

public interface ISharedStateReader
{
    SharedPolicy Policy { get; }
    bool IsFeatureEnabled(string featureId);
    event Action<SharedPolicy>? PolicyChanged;
}
```

## Mapa de migración

| Actual | Destino | Fase |
|---|---|---|
| `Config/EffectiveServerPolicy.cs` | `SharedPolicy` + adaptador temporal | 1, 5 |
| `Network/ServerPolicySyncPacket` | `Version` + `PolicyStore` cliente | 1, 4 |
| `Common/AssetPolicyApplyGate.cs` | `PolicyOwnershipResolver` | 2 |
| `StackSizes/StackSizeAssetsService.cs` | `StackPolicyModule` | 2 |
| `StackSizes/StackSizeBaseMaxCache.cs` | baseline del módulo de stacks | 2 |
| `Backpacks/BackpackAssetsService.cs` | `BackpackPolicyModule` + baseline | 2 |
| `Fauna/FaunaAssetsService.cs` | `FaunaPolicyModule` + baseline | 2 |
| `SeraphQoLModSystem.ApplyUpdatedServerPolicyLive` | `PolicyApplyPipeline.ApplyAndPublish` | 2 |
| `SeraphQoLModSystem.OnClientServerPolicySync` | `PolicyStore.TryApply` | 4 |
| Handlers ConfigLib y helpers `TryPush*` | `SettingsService` + `ConfigLibAdapter` | 3 |
| `_suppressConfigLibEvents` | eliminado | 3 |
| `MergeServerSettingsIfCombinedNewer` / `StoreMergedConfig` | migración única y retiro | 3 |
| `FavoritesManager`, `LockedSlotsService`, `ItemActivity*` | comandos + deltas por jugador | 6 |
| `SeraphQoLCommonPatches.ClientInstance/ServerInstance` | `ISharedStateReader` + servicios acotados | 5 |
| `EffectiveServerPolicy` público en `ModSystem` | reemplazado por `ISharedStateReader` | 5 |

## Implementación por fases

### Fase 0 — Contratos y pruebas (sin cambio de comportamiento)

- Crear en `mods/seraph-qol/src/Policy/`: `SharedPolicy`, sub-políticas, `PolicyBuilder`, `PolicyOwnership`, `PolicyOwnershipResolver`, `IPolicyModule`, `ISharedStateReader`, `SharedStateRegistry`.
- `PolicyBuilder.Build(SeraphQoLServerConfig, uint version)` es puro: no toca `ICoreAPI`, disco ni red.
- Pruebas TDD:
  - `SharedPolicy` se construye con paridad exacta respecto a `EffectiveServerPolicy.FromServerConfig`.
  - Matriz de ownership: SP cliente omite assets; SP servidor aplica; MP cliente aplica; MP servidor aplica.
  - Idempotencia: dos aplicaciones de la misma política dan el mismo resultado.
  - `Vanilla` restaura el baseline.
  - Versión monotónica y rechazo de snapshot viejo/duplicado.
- No se modifica ningún flujo existente todavía.

### Fase 1 — `SharedPolicy` versionada y adaptador

- Implementar las sub-políticas y `PolicyBuilder` a partir de `SeraphQoLServerConfig`.
- Mantener `EffectiveServerPolicy` como adaptador temporal (`SharedPolicy.ToEffectiveServerPolicy()`) para no romper consumidores.
- Añadir `Version` a `ServerPolicySyncPacket` con un `[ProtoMember]` nuevo; `FromPolicy`/`ToDisplayPolicy` pasan a operar sobre `SharedPolicy`.
- El servidor incrementa `Version` en cada cambio aceptado.
- Pruebas de serialización ProtoBuf: round-trip completo y compatibilidad con paquetes sin `Version` (se interpretan como versión 0).

### Fase 2 — Pipeline de aplicación y ownership

- Crear `PolicyApplyPipeline`: `CaptureBaseline` una vez, `Apply` por módulo, decisión única de ownership, log de resultado.
- Migrar `StackSizeAssetsService`, `BackpackAssetsService` y `FaunaAssetsService` a `IPolicyModule`.
- Reemplazar `AssetPolicyApplyGate` por `PolicyOwnershipResolver.ShouldApplyAssetPolicy`.
- Unificar la captura de baseline:
  - Stacks: `StackSizeBaseMaxCache` pasa a ser el baseline del módulo.
  - Mochilas: `BaseQuantitySlots` pasa a ser el baseline del módulo.
  - Fauna: diccionarios base de health/drops pasan a ser el baseline del módulo.
- `ApplyUpdatedServerPolicyLive` y `AssetsFinalize` usan el pipeline; ningún servicio aplica por fuera.
- Pruebas: doble aplicación en SP y MP, restauración a vanilla, paridad de límites stack/mochila.

### Fase 3 — `SettingsService` y ConfigLib unidireccional

- Crear `SettingsService` como único writer de config de servidor.
- `TryPreview(key, value)` valida y muta solo `Draft`; `CommitDraft()` sincroniza la config canónica, normaliza, reconstruye `SharedPolicy`, incrementa `Version`, persiste una vez y publica.
- Settings de servidor por el canal nativo de ConfigLib como preview; el servidor valida permiso de administración, aplica clamps al confirmar (`CommitDraft`) y persiste una sola vez.
- Los settings de cliente siguen en `SeraphQoLClientConfig` y su handler local.
- Retirar el push bidireccional y `_suppressConfigLibEvents`.
- Migración única del formato combinado legado; luego retirar heurísticas de timestamps y helpers asociados.
- Pruebas: preset aplicado una sola vez, sin bucles de eventos, config inválida rechazada sin excepción, clamps preservados.

### Fase 4 — Red versionada y gateway

- Crear `NetworkGateway` (servidor/cliente) que centralice registro de canal, tipos, handlers y throttling.
- Mantener los `[ProtoMember]` existentes; añadir `Version` al snapshot.
- `PolicyStore` en cliente aplica solo snapshots más nuevos.
- Separar conceptualmente comandos, snapshots y notificaciones; los handlers de comando no mutan política.
- Enviar snapshot actual al entrar un jugador y tras cada cambio aceptado.
- Pruebas: paquete viejo ignorado, duplicado ignorado, snapshot nuevo aplicado una vez, round-trip de comandos.

### Fase 5 — Fachada read-only y desacople

- Exponer `ISharedStateReader` desde `SeraphQoLModSystem`; UI, renderers y parches leen de ahí.
- Migrar `InventoryButtonsComposer`, `SlotIndicatorRenderer`, `AnimalSexIndicatorRenderer`, `CompassHudRenderer`, `BeehiveAlertRenderer` y `GroundItemHighlightRenderer` a la fachada para flags de política.
- Reducir el acceso directo a `SeraphQoLModSystem` desde `SeraphQoLCommonPatches`/`SeraphQoLInventoryPatches` a servicios acotados; no exponer todo el ModSystem.
- Retirar `EffectiveServerPolicy` público cuando no queden consumidores; conservar solo el adaptador interno si una prueba lo requiere.
- Eliminar `AssetPolicyApplyGate` y helpers de config obsoletos.
- Pruebas: los consumidores compilan sin `EffectiveServerPolicy`; no hay lecturas de config desde renderers.

### Fase 6 — Estado por jugador (trasladada)

- El alcance y seguimiento de esta fase viven en [`player-state-authority.md`](./archive/player-state-authority.md).
- Se separó para cerrar este ODD sin mezclar la autoridad de política compartida con el estado por jugador.

### Fase 7 — Limpieza y verificación

- Zero Dead Code: eliminar `EffectiveServerPolicy` si ya no tiene consumidores, `AssetPolicyApplyGate`, helpers de ConfigLib retirados y cachés duplicadas.
- Confirmar que no quedan escrituras de política fuera de `SettingsService`.
- Confirmar que ningún renderer/UI lee config directamente.
- Verificar SP y MP dedicado; actualizar `changelogs/unreleased.md` solo si hay cambio visible para el jugador.
- La migración de `ModDebug` y UI hardcodeada no forma parte de este ODD; se rastrea en `to-migration.md`.

## Archivos clave

- `mods/seraph-qol/src/Policy/SharedPolicy.cs` (nuevo)
- `mods/seraph-qol/src/Policy/PolicyBuilder.cs` (nuevo)
- `mods/seraph-qol/src/Policy/PolicyOwnership.cs` (nuevo)
- `mods/seraph-qol/src/Policy/IPolicyModule.cs` (nuevo)
- `mods/seraph-qol/src/Policy/PolicyApplyPipeline.cs` (nuevo)
- `mods/seraph-qol/src/Policy/SharedStateRegistry.cs` (nuevo)
- `mods/seraph-qol/src/Policy/SettingsService.cs` (nuevo)
- `mods/seraph-qol/src/Network/NetworkGateway.cs` (nuevo)
- `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`
- `mods/seraph-qol/src/Config/ConfigLibAdapter.cs` (nuevo)
- `mods/seraph-qol/src/Config/SeraphQoLServerConfig.cs`
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/src/StackSizes/StackSizeAssetsService.cs`
- `mods/seraph-qol/src/StackSizes/StackSizeBaseMaxCache.cs`
- `mods/seraph-qol/src/Backpacks/BackpackAssetsService.cs`
- `mods/seraph-qol/src/Fauna/FaunaAssetsService.cs`
- `tests/SeraphQoL.Tests/SharedPolicyTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/PolicyOwnershipTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/PolicyApplyPipelineTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/PolicyPacketVersionTests.cs` (nuevo)
- `tests/SeraphQoL.Tests/SettingsServiceTests.cs` (nuevo)

## Checklist

- [x] **Fase 0 — Contratos y pruebas**
  - [x] `SharedPolicy` y sub-políticas inmutables
  - [x] `PolicyBuilder` puro con paridad respecto a `EffectiveServerPolicy`
  - [x] `PolicyOwnership` + matriz SP/MP
  - [x] `IPolicyModule` + contrato de baseline
  - [x] `ISharedStateReader` + `SharedStateRegistry`
  - [x] Pruebas de idempotencia, vanilla y ownership
- [x] **Fase 1 — `SharedPolicy` versionada**
  - [x] Conversión desde/hacia `EffectiveServerPolicy` (el tipo se retiró; la paridad queda cubierta por `PolicyBuilder` y `ToPolicy`)
  - [x] `Version` en snapshot y round-trip ProtoBuf
  - [x] Incremento de versión en servidor
- [x] **Fase 2 — Pipeline y assets**
  - [x] `PolicyApplyPipeline`
  - [x] Migrar stacks, mochilas y fauna a `IPolicyModule`
  - [x] Centralizar baseline de stacks/mochilas/fauna
  - [x] Retirar `AssetPolicyApplyGate`
  - [x] Pruebas de doble aplicación y restauración vanilla
- [x] **Fase 3 — `SettingsService` y ConfigLib**
  - [x] `SettingsService` único writer
  - [x] Settings de servidor por canal ConfigLib con validación de `controlserver`
  - [x] Eliminar push bidireccional y `_suppressConfigLibEvents`
  - [x] Migración única del formato combinado legado
  - [x] Pruebas de presets, config inválida y clamps
- [x] **Fase 4 — Red versionada**
  - [x] `NetworkGateway`
  - [x] `PolicyStore` con rechazo de snapshots viejos
  - [x] Snapshot al entrar y tras cambios
  - [x] Pruebas de orden/duplicados
- [x] **Fase 5 — Fachada read-only**
  - [x] UI/renderers/parches consumen `ISharedStateReader` para flags compartidos
  - [x] Retirar `EffectiveServerPolicy` público
  - [x] Eliminar helpers de config obsoletos
- [x] **Fase 6 — Estado por jugador (trasladada)**
  - [x] Alcance movido a `player-state-authority.md`
- [x] **Fase 7 — Limpieza y verificación**
  - [x] Zero Dead Code
  - [x] Sin escrituras de política fuera de `SettingsService`
  - [x] Sin lecturas de config de servidor en UI/renderers (los renderers solo leen `SeraphQoLClientConfig` local)
  - [x] `dotnet test VintageStoryMods.sln --no-restore -m:1`
  - [x] `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`
  - [x] Smoke SP, servidor dedicado y cliente dedicado (2026-12-09/10); snapshot versionado y commit admin verificados

## Cierre

- Implementadas las Fases 0-5 y la limpieza automatizable de la Fase 7.
- `EffectiveServerPolicy` y `AssetPolicyApplyGate` se eliminaron del código; no quedan referencias en `mods/seraph-qol/src`.
- `SeraphQoLModSystem` expone `SharedState` (`ISharedStateReader`); los flags compartidos se leen de la fachada.
- `SettingsService` normaliza, construye la política, incrementa `Version`, persiste `seraphqol-server.json` y publica el snapshot.
- ConfigLib quedó como adaptador de entrada: servidor aplica con `SettingsService`; los cambios de settings de servidor pasan por el protocolo nativo de ConfigLib, validado con `controlserver`, y el cliente nunca muta la política autoritativa. Al arrancar se siembra una vez el estado de ConfigLib desde `seraphqol-server.json` para que el sync inicial no reenvíe defaults.
- Los parches conservan el service locator del `ModSystem` para métodos de comportamiento, pero no leen política directamente; el desacople total de parches/UI permanece en `to-migration.md`.
- Verificación: compilación sin advertencias ni errores, `dotnet test VintageStoryMods.sln --no-restore -m:1` en verde y `scripts/package-mods.ps1 -BuildOnly` genera `dist/seraphqol.zip`.
- Smoke SP (2026-12-09): el servidor integrado aplicó fauna (397 tipos), stacks (18.625 collectibles) y mochilas (35 bolsas); el cliente single-player no reaplicó assets compartidos. Sin excepciones ni errores de SeraphQoL; cierre de mundo y guardado correctos.
- Smoke SP de reverificación (2026-12-09 22:30): mismos recuentos de assets, sin errores de SeraphQoL y sin el aviso verbose de `AttributeRenderingLibrary`; confirma el arreglo de sobrecarga de `BackpackAssetsService`.
- Smoke de servidor dedicado (2026-12-09 22:38): arranque limpio con `seraphqol.zip`, política aplicada en servidor (fauna 189, stacks 1, mochilas 0 con assets vanilla y multiplicadores neutros) y sin errores. No se conectó un cliente dedicado, así que el snapshot versionado en cliente sigue pendiente.
- Los cambios de servidor desde ConfigLib se editan sobre un borrador (`SettingsService.Draft`) y no alteran política, assets ni archivos. Se confirman al guardar/cerrar ConfigLib mediante `SettingsCommitRequest`, que valida `controlserver`, aplica clamps y persiste/publica una sola vez. Los presets envían un preview con sus valores dependientes expandidos a los admins para que los sliders no queden en 1.0.
- En singleplayer, la representación del cliente puede requerir reiniciar el mundo tras confirmar. Se añadió un aviso localizado en la sección de políticas de servidor de ConfigLib; no se reestructura el ownership por esta limitación visual.
- Corregido un desincronizado de inventario detectado en runtime (2026-12-09): el sync inicial de ConfigLib reenviaba defaults y revertía la política de mochilas a vanilla con jugadores dentro. Ahora ConfigLib se siembra una vez desde `seraphqol-server.json` y las ediciones en vivo quedan en borrador hasta guardar; no hay reaplicación de assets ni encogimiento de mochilas durante la edición.
- Fase 6 (estado por jugador) se trasladó a [`player-state-authority.md`](./archive/player-state-authority.md) para mantener este ODD cerrado y darle un alcance propio.
- Smoke MP dedicado (2026-12-10 01:49-01:50): cliente real en servidor local dedicado. ConfigLib envió previews; el commit admin generó las políticas v2 y v3. El servidor reaplicó fauna (189), stacks (16.801) y mochilas (11); el cliente dedicado recibió el snapshot y aplicó stacks/mochilas. La config canónica quedó persistida con `RealisticHunt` y `BiggerBackpacks2x`; sin errores de SeraphQoL. El rechazo a no-admin no se probó en runtime, pero está validado por `Privilege.controlserver` en el handler.

## Relaciones

- `to-migration.md`: inventario de debug/UI heredados y de las dependencias que esta migración debe retirar (ConfigLib bidireccional, service locator, `EffectiveServerPolicy`).
- [Item Activity V2](archive/item-event-history.md): historial local completado. La futura fase 9 prevé reutilizar `SettingsService`/`NetworkGateway` y la identidad estable.
- `odd/tasks/archive/seraphqol-inventory-and-particle-bugfixes.md`: regresiones de stacks/mochilas (cerrado) que validan la idempotencia y el ownership de la Fase 2.

## Notas

- El comportamiento visible debe permanecer igual durante Fases 0-5: mismos defaults, mismas claves de config y mismos textos.
- En single-player, el servidor integrado sigue siendo el único que aplica assets compartidos; el cliente solo lee la réplica.
- En multijugador dedicado, el cliente sigue aplicando políticas de assets sobre sus propias instancias.
- No se añaden comandos de chat ni `/worldconfig`; la config sigue en `ModConfig/` + ConfigLib.
- La compatibilidad de red se mantiene: campos existentes intactos, `Version` como miembro nuevo.
- `to-migration.md` es un inventario separado para debug y UI heredados; no forma parte de la implementación de este ODD.
