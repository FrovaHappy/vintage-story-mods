# Índice de tareas ODD

- **Última actualización:** 2026-12-22
- **Convención:** P0 = regresión activa; P1 = base transversal; P2 = reemplazo estructural; P3 = feature pendiente; P4 = cierre visual (sin tareas activas); P5 = cierre documental.
- **Regla:** cada tarea pendiente vive en su ODD. Los ODD cerrados y no relacionados se conservan en `archive/`.

## Mapa de relaciones

```text
to-migration.md (inventario histórico)
        │
        ├── vanilla-technical-debt.md (diagnóstico, SystemUI y parches)
        │
        ├── shared-policy-authority.md (config/red/autoridad)
        │           │
        │           ├── archive/player-state-authority.md (favoritos/locks por jugador)
        │           │
        │           └── archive/item-event-history.md (historial local completado)
```

- [`to-migration.md`](../../to-migration.md): inventario histórico cerrado por los ODD de deuda vanilla y de política compartida.
- [`vanilla-technical-debt.md`](./vanilla-technical-debt.md): diagnóstico por mod y lado, tema vanilla compartido y accesos de compatibilidad.
- [`shared-policy-authority.md`](./shared-policy-authority.md): fuente única de política, `SettingsService`, red versionada y fachada read-only.
- [`player-state-authority.md`](./archive/player-state-authority.md): favoritos y bloqueos completados.
- [`item-event-history.md`](./archive/item-event-history.md): Item Activity V2 completada. [Verificación SP/MP](archive/item-activity-containers.md) · [Referencia V1](archive/item-event-history-v1.md).
- [`item-pickup-and-drop-history.md`](./item-pickup-and-drop-history.md): ODD anterior, marcado `superseded`; se conserva como referencia de la iteración 2 y de la QA visual.

## Prioridades

### Settings

**P0 · [Sincronización en caliente en SP y MP](archive/settings-live-sync.md)** · `completed` · 2026-12-20. SeraphQoL y TradersOverhaul integrados. Nueve guardados de SeraphQoL confirmados en MP. [Incidencias y optimizaciones](../../track-isuess.md).

El [tablero de Settings](../../roadmap.md#settings) reúne los ODD pendientes. Cada entrega sigue el siguiente criterio de cierre:

- [ ] Aplicar Red → Green → Refactor en `tests/Setting.Tests/` y las pruebas del mod afectado. Para cambios de metadatos, cubrir el puente entre proveedores y compatibilidad con versiones anteriores.
- [ ] Componer con `modules/ui`, conservar el estilo vanilla y validar en juego teclado, escalado, textos largos, permisos y cierre del diálogo. Localizar en `en`, `es-es`, `es-419` y `ru`.
- [ ] Revisar código muerto, actualizar documentación, capturas y changelogs de los mods afectados y recomendar versión. Ejecutar `dotnet test VintageStoryMods.sln --no-restore -m:1` y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` tras la última edición.

### Otras tareas

| Prioridad | Tarea | ODD | Estado | Depende de |
|---|---|---|---|---|
| **P0** | AutoLoot V2 · acceso al cuerpo | [ODD](archive/autoloot-inaccessible-corpse.md) | `completed`, 2026-12-20 | — |
| **P1** | Seraph Diagnostics: arranque directo y rendimiento | [Ficha](./seraph-diagnostics.md) · [ODD](../seraph-diagnostics.md) | `completed`, 2026-12-22 | Dos mundos SP aislados |
| **P1** | Política compartida y autoridad cliente/servidor | [`shared-policy-authority.md`](./shared-policy-authority.md) | `completed`, 0 abiertos; MP dedicado verificado 2026-12-10 | — |
| **P1** | Estado por jugador (favoritos y bloqueos) | [`player-state-authority.md`](./archive/player-state-authority.md) | `completed` | Política compartida |
| **P2** | Seraph Atlas: mapa y minimapa | [Ficha](./seraph-atlas.md) · [ODD](../seraph-atlas.md) | `in-progress` | Prototipo local; aislamiento pendiente |
| **P2** | Item Activity V2: historial y notificaciones | [`item-event-history.md`](./archive/item-event-history.md) | `completed`, 2026-12-20 | Entrega local SP/MP |
| **P3** | Indicador de interacción · cuchillo y engranaje temporal | [ODD](archive/interaction-indicator.md) | `completed`, 2026-12-20 | — |
| **P5** | Cierre documental de utilidades compartidas | [`shared-utils-extraction.md`](./shared-utils-extraction.md) | `completed`, 0 abiertos | — |

## P1 — Base transversal

### 1. Fuente única de verdad para política compartida

- **ODD:** [`shared-policy-authority.md`](./shared-policy-authority.md)
- **Abiertos:** ninguno; Fases 0-5 y 7 cerradas, Fase 6 trasladada a [`player-state-authority.md`](./archive/player-state-authority.md).
- **Smoke MP dedicado (2026-12-10):** cliente real conectado al servidor local; el admin confirmó cambios desde ConfigLib (políticas v2/v3), el servidor reaplicó assets y el cliente dedicado recibió/aplicó el snapshot versionado. Sin errores de SeraphQoL. El rechazo a no-admin queda cubierto por la validación de `controlserver`, no probado en runtime.
- **Por qué primero:** elimina la superposición cliente/servidor, el push bidireccional de ConfigLib y la aplicación no idempotente de assets. Es la base para el estado por jugador y para la fase 9 de Item Activity V2.
- **Relación:** cierra ítems de [`to-migration.md`](../../to-migration.md) (ConfigLib, service locator, `EffectiveServerPolicy`) y valida la idempotencia que menciona el ODD de bugfixes.
- **Siguiente paso:** ninguno.

### 2. Estado por jugador

- **ODD:** [`player-state-authority.md`](./archive/player-state-authority.md)
- **Alcance inicial:** favoritos y slots bloqueados autoritativos en servidor, réplica read-only versionada en cliente.
- **Cierre:** SP confirmado por el usuario y MP simulado. La autoridad de Item Activity (6B) se conserva como extensión futura.

## P2 — Reemplazo estructural del historial

### 3. Item Activity V2: historial y notificaciones

- **Cierre:** [`completed` · 2026-12-20](archive/item-event-history.md). Fases 0–8: captura, resolución local, `ItemActivityJournal`, historial y notificaciones independientes.
- **Verificación:** 977 pruebas aprobadas y [trazas SP/MP de comederos, bajo horno y recogidas rápidas](archive/item-activity-containers.md).
- **Extensión futura:** autoridad por jugador (fase 9/6B) y prueba con dos jugadores.

## P5 — Cierre documental

### 4. Utilidades compartidas

- **ODD:** [`shared-utils-extraction.md`](./shared-utils-extraction.md)
- **Estado:** `completed`; documentación y changelogs cerrados (checkbox 7, entradas ya en `v0.3.0` de comerciantes y `v0.4.0` de seraph-qol).
- **Relación:** `ItemStackResolver.SerializeIdentityAttributes` es la base actual de identidad que `item-event-history.md` debe endurecer.
- **Siguiente paso:** ninguno; se conserva como referencia.

### 5. Endurecimiento de seguridad y rendimiento

- **ODD:** [`security-performance-hardening.md`](./security-performance-hardening.md)
- **Estado:** `completed`; checklist A-D y cierre en verde.
- **Relación:** referencia para las validaciones de red y las cachés que tocan `shared-policy-authority.md` e `item-event-history.md`.
- **Siguiente paso:** ninguno; se conserva como referencia.

## Referencias cerradas relacionadas

- [Settings: cambios pendientes, ámbito y herencia](./settings-state.md) · P1 · `completed`.

Se conservan en `odd/tasks/` porque documentan decisiones que los ODD activos reutilizan:

- [`resource-particles-buried-loot.md`](./resource-particles-buried-loot.md): feature original de partículas, `completed`; el ajuste final al tope de 1,5 bloques quedó completado en [`archive/seraphqol-inventory-and-particle-bugfixes.md`](./archive/seraphqol-inventory-and-particle-bugfixes.md).
- [`bigger-backpacks.md`](./bigger-backpacks.md): baseline de `quantitySlots`, relevante para política de mochilas.
- [`stack-sizes.md`](./stack-sizes.md): cálculo de stacks, relevante para política de stacks.
- [`loot-and-accessibility-integrations.md`](./loot-and-accessibility-integrations.md): autoloot, HUD de colmenas y perfiles de loot.
- [`embed-ui-module.md`](./embed-ui-module.md): origen del módulo UI y del naming heredado documentado en `to-migration.md`.
- [`improved-handbook-recipes.md`](./improved-handbook-recipes.md): base de recetas del handbook.
- [`handbook-nearby-and-missing-highlight.md`](./handbook-nearby-and-missing-highlight.md): integración de handbook y cofres cercanos.

## Archivo

Los ODD cerrados y no relacionados con los casos abiertos se movieron a [`archive/`](./archive/):

- `compass-hud.md` (cerrado: prueba visual confirmada por el usuario)
- `seraphqol-inventory-and-particle-bugfixes.md` (cerrado: shift-click, refill y tope de partículas de 1,5 bloques verificados en juego)
- `entity-loaded-crash-and-slot-indicator.md` (cerrado: crash de multijugador e indicador de ítem nuevo confirmados en juego; reportado por `@Roflnomish` e `@Insufficnt`)
- `sort-preserve-item-variants.md` (cerrado: variantes de cajas, durabilidad de herramientas y promedio de temperatura de metales confirmados en juego)
- `autoloot-empty-corpse-close-and-camera.md` (cerrado: cierre de cuerpos vacíos y ausencia de sacudida de cámara confirmados en juego)
- `mod-publisher-and-icons.md`
- `price-config-and-saturation-tighten.md`
- `remove-all-custom-commands.md`
- `remove-settings-ui-and-commands.md`
- `rename-comerciantes-command-and-cleanup.md`
- `trader-economy-volume-cap-and-markup.md`
