# Task: Integraciones de loot y accesibilidad

- **Estado:** `completed`
- **Tamaño:** Sustancial / multi-módulo
- **Alcance:** AutoLoot nativo, HUD de colmenas y perfil de loot opcional en `seraph-qol`.
- **Principio:** dominio puro testeable; infraestructura solo orquesta. Sin copiar código, assets ni DLLs de terceros.

## Objetivo

Implementar tres features aprobadas reutilizando la arquitectura existente:

1. **AutoLoot server-authoritative** que vacía cadáveres cosechables al interactuar, sin depender del diálogo ni de timers del cliente.
2. **HUD de colmenas** agregado, silencioso y configurable, en lugar de `SendIngameError`.
3. **Perfil de loot data-driven** opt-in, localizando el behavior `harvestable` por código (nunca por índice).

## Decisiones

- AutoLoot se ejecuta y valida en servidor; el cliente no envía movimientos.
- El HUD muestra solo la colmena más cercana por jugador y mantiene un cooldown al salir del radio.
- El perfil de loot está desactivado por defecto y solo aplica si el usuario lo habilita.
- Convivencia: `autolootreforged` desactiva el AutoLoot propio; `buzzwords` desactiva el HUD propio; `betterloot` bloquea el perfil de loot para evitar doble parcheo. En todos los casos se registra un warning.

## AutoLoot nativo

- **Disparo:** postfix Harmony en `EntityBehaviorHarvestable.OnInteract`, únicamente en servidor y tras una interacción válida del jugador.
- **Validación:** feature activa, distancia máxima, `RequireSneak` opcional, omisión de cadáveres de jugador y blacklist con comodines.
- **Movimiento:** reutiliza `ServerInventoryExecutor.MoveIntoInventory` hacia backpack y luego hotbar; respeta slots bloqueados y el `quantitySlots` real del inventario.
- **Feedback:** los ítems aparecen en el HUD de actividad existente mediante `ItemActivityMonitor`; no se abren ni cierran diálogos.
- **Dominio:** `AutoLootPlanner` + `AutoLootOptions` + `AutoLootPlan` (`Ready`, `Disabled`, `OutOfRange`, `SneakRequired`, `PlayerCorpse`, `Empty`).
- **Config servidor:** `EnableAutoLoot`, `AutoLootRequireSneak`, `AutoLootSkipPlayerCorpses`, `AutoLootMaxDistance`, `AutoLootBlacklist`.

## HUD de colmenas

- **Detección:** scan periódico de bloques con `beehive` en el path (`wildbeehive`, `wildbeehive-inlog` y variantes) dentro de un radio horizontal y una tolerancia vertical.
- **Agregación:** `BeehiveAlertPlanner.FindNearest` elige una sola colmena; `BeehiveAlertState` mantiene la alerta visible con cooldown y la oculta al alejarse.
- **Render:** `BeehiveAlertRenderer` (`EnumRenderStage.Ortho`) dibuja texto localizado con distancia e intensidad, textura Cairo cacheada y anclaje configurable.
- **Dominio:** `BeehiveAlertPlanner`, `BeehiveAlertState`, `BeehiveAlert`, `WorldPoint3`.
- **Config cliente:** `EnableBeehiveAlert`, `BeehiveAlertRadius`, `BeehiveAlertVerticalRange`, `BeehiveAlertColor`, `BeehiveAlertFontSize`, `BeehiveAlertOpacity`, `BeehiveAlertCooldownMs`, `BeehiveAlertAnchor`.

## Perfil de loot

- **Carga:** JSON desde `assets/seraphqol/config/loot-profiles/{id}.json`; el id se sanea antes de resolver la ruta.
- **Resolución:** patrones de entidad y de tier con comodines; códigos sin dominio se califican como `game:`; se omiten ítems inexistentes y duplicados.
- **Aplicación:** `LootProfileService` busca el behavior `harvestable` por `code` en `props.Server.BehaviorsAsJsonObj` y añade entradas a `dropsByType`; puede revertirlas al desactivar la feature.
- **Dominio:** `LootProfileDefinition`, `LootEntityRule`, `LootTierRule`, `LootDropDefinition`, `PlannedLootDrop`, `LootProfilePlanner`, `LootProfileLoader`.
- **Config servidor:** `EnableLootProfile` (false), `LootProfileId` (`betterloot-inspired`).
- **Asset inicial:** perfil conservador, sin metales preciosos en tiers bajos y sin dependencias no declaradas.

## Segunda iteración

- **AutoLoot + interfaz:** al vaciarse el inventario cosechable, el servidor envía `AutoLootCompletedPacket` con el `EntityId`; el cliente cierra el `GuiDialogCreatureContents` correspondiente. Si quedan ítems (blacklist, slots bloqueados o inventario lleno), el diálogo permanece abierto.
- **HUD de colmenas:** icono de abeja azul fijo en el centro superior con fade de transparencia y un círculo relleno que se expande desde el centro y termina totalmente transparente. `BeehiveHudAnimator` acumula la fase de forma continua (sin congelarse al moverse) y acelera el periodo cerca de la colmena. La distancia opcional queda anclada bajo un espacio de icono fijo, usa solo número con sombra y no se mueve con el pulso. `BeehiveAlertIconSize` tiene 20 px por defecto (12–96); se eliminan color y opacidad.
- **Presets de loot:** se añaden `low-tier-resources` (solo tiers `normal`/`surface`) y `high-tier-resources` (solo `deep`, `tainted`, `corrupt`, `nightmare`, `double-headed`, `gearfoot`, `bellhead`, `deepsplit`), manteniendo `betterloot-inspired` como balanceado. Todos son data-driven y se seleccionan en ConfigLib.

## Archivos relevantes

- `mods/seraph-qol/src/Loot/AutoLootModels.cs`
- `mods/seraph-qol/src/Loot/AutoLootPlanner.cs`
- `mods/seraph-qol/src/Loot/ServerAutoLootService.cs`
- `mods/seraph-qol/src/Loot/LootProfileModels.cs`
- `mods/seraph-qol/src/Loot/LootProfilePlanner.cs`
- `mods/seraph-qol/src/Loot/LootProfileLoader.cs`
- `mods/seraph-qol/src/Loot/LootProfileService.cs`
- `mods/seraph-qol/src/Visuals/BeehiveAlertPlanner.cs`
- `mods/seraph-qol/src/Visuals/BeehiveAlertRenderer.cs`
- `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
- `mods/seraph-qol/src/Config/SeraphQoLServerConfig.cs`
- `mods/seraph-qol/src/Config/EffectiveServerPolicy.cs`
- `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`
- `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs`
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
- `mods/seraph-qol/assets/seraphqol/config/loot-profiles/betterloot-inspired.json`
- `mods/seraph-qol/assets/seraphqol/config/loot-profiles/low-tier-resources.json`
- `mods/seraph-qol/assets/seraphqol/config/loot-profiles/high-tier-resources.json`
- `mods/seraph-qol/assets/seraphqol/textures/icons/beehive.svg`
- `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
- `tests/SeraphQoL.Tests/AutoLootPlannerTests.cs`
- `tests/SeraphQoL.Tests/BeehiveAlertPlannerTests.cs`
- `tests/SeraphQoL.Tests/LootProfileTests.cs`

## Checklist

- [x] 1. Decisiones de producto y alcance aprobados.
- [x] 2. Contratos de dominio y configuración definidos.
- [x] 3. Pruebas TDD (RED/GREEN) para los tres planners de dominio.
- [x] 4. Implementación de dominio, config, red, Harmony y HUD.
- [x] 5. i18n en `en`, `es-es`, `es-419`, `ru`; ConfigLib y `publisher/`.
- [x] 6. `changelogs/unreleased.md` actualizado.
- [x] 7. Verificación inicial: `dotnet test` (340 pruebas) y `package-mods.ps1 -BuildOnly`.
- [x] 8. Cierre del diálogo de cadáver al vaciarse el AutoLoot.
- [x] 9. HUD de colmenas centrado con icono pulsante y distancia opcional.
- [x] 10. Presets `low-tier-resources` y `high-tier-resources`.
- [x] 11. Pruebas, i18n, ConfigLib, `publisher/` y changelog de la segunda iteración.
- [x] 12. Verificación final (`dotnet test`, `package-mods.ps1 -BuildOnly`, Zero Dead Code).
