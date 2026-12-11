# Índice de tareas ODD

- **Última actualización:** 2026-12-10
- **Convención:** P0 = regresión activa; P1 = base transversal; P2 = reemplazo estructural; P3 = feature pendiente; P4 = cierre visual (sin tareas activas); P5 = cierre documental.
- **Regla:** cada tarea pendiente vive en su ODD. Los ODD cerrados y no relacionados se conservan en `archive/`.

## Mapa de relaciones

```text
to-migration.md (debug/UI heredados)
        │
        ├── shared-policy-authority.md (config/red/autoridad)
        │           │
        │           ├── player-state-authority.md (favoritos/locks por jugador)
        │           │
        │           └── item-event-history.md (historial canónico)
        │                       │
        │                       └── crafting-tracking.md (seguimiento de crafteo, referencia)
```

- [`to-migration.md`](../../to-migration.md): inventario de debug heredado, UI hardcodeada, service locator y deuda de config. No es un ODD de implementación.
- [`shared-policy-authority.md`](./shared-policy-authority.md): fuente única de política, `SettingsService`, red versionada y fachada read-only.
- [`player-state-authority.md`](./player-state-authority.md): estado por jugador versionado (favoritos, locks; item activity queda a la espera de `item-event-history.md`).
- [`item-event-history.md`](./item-event-history.md): reemplazo del historial de ítems por `ItemObservation` → `ItemEvent` → proyecciones; marcado `defective`, a rediseñar desde cero.
- [`crafting-tracking.md`](./crafting-tracking.md): referencia del seguimiento de crafteo; consume `Craft`, `RecipeId` y `TransactionId` del ledger.
- [`item-pickup-and-drop-history.md`](./item-pickup-and-drop-history.md): ODD anterior, marcado `superseded`; se conserva como referencia de la iteración 2 y de la QA visual.

## Prioridades

| Prioridad | Tarea | ODD | Estado | Depende de |
|---|---|---|---|---|
| **P1** | Política compartida y autoridad cliente/servidor | [`shared-policy-authority.md`](./shared-policy-authority.md) | `completed`, 0 abiertos; MP dedicado verificado 2026-12-10 | — |
| **P1** | Estado por jugador (favoritos, locks, item activity) | [`player-state-authority.md`](./player-state-authority.md) | `in-progress` | Política compartida; `item-event-history.md` Fases 0-5 para item activity |
| **P2** | `ItemEvent` e historial canónico | [`item-event-history.md`](./item-event-history.md) | `defective` (Fases 0-5 implementadas; rediseño desde cero pendiente) | — |
| **P3** | Integraciones universales (mochilas modulares y crisoles) | [`universal-mod-integrations.md`](./universal-mod-integrations.md) | `in-progress`, 10 abiertos | — |
| **P5** | Cierre documental de utilidades compartidas | [`shared-utils-extraction.md`](./shared-utils-extraction.md) | `completed`, 1 checkbox abierto | — |
| **Ref.** | Seguimiento de crafteo (diseño futuro) | [`crafting-tracking.md`](./crafting-tracking.md) | `reference`, no implementar todavía | Rediseño de `item-event-history.md`; `shared-policy-authority.md` Fases 1-4 |

## P1 — Base transversal

### 1. Fuente única de verdad para política compartida

- **ODD:** [`shared-policy-authority.md`](./shared-policy-authority.md)
- **Abiertos:** ninguno; Fases 0-5 y 7 cerradas, Fase 6 trasladada a [`player-state-authority.md`](./player-state-authority.md).
- **Smoke MP dedicado (2026-12-10):** cliente real conectado al servidor local; el admin confirmó cambios desde ConfigLib (políticas v2/v3), el servidor reaplicó assets y el cliente dedicado recibió/aplicó el snapshot versionado. Sin errores de SeraphQoL. El rechazo a no-admin queda cubierto por la validación de `controlserver`, no probado en runtime.
- **Por qué primero:** elimina la superposición cliente/servidor, el push bidireccional de ConfigLib y la aplicación no idempotente de assets. Es la base para el estado por jugador y para la Fase 6 de `ItemEvent`.
- **Relación:** cierra ítems de [`to-migration.md`](../../to-migration.md) (ConfigLib, service locator, `EffectiveServerPolicy`) y valida la idempotencia que menciona el ODD de bugfixes.
- **Siguiente paso:** ninguno aquí; el estado por jugador continúa en [`player-state-authority.md`](./player-state-authority.md).

### 2. Estado por jugador

- **ODD:** [`player-state-authority.md`](./player-state-authority.md)
- **Alcance inicial:** favoritos y slots bloqueados autoritativos en servidor, réplica read-only versionada en cliente.
- **Bloqueado parcialmente:** la migración de item activity espera el rediseño desde cero de `item-event-history.md` (módulo marcado `defective`); no se duplica su ledger.
- **Siguiente paso:** smoke SP/MP de favoritos y locks (persistencia al reconectar, aislamiento entre jugadores y migración); 6B queda a la espera del rediseño de `item-event-history.md`.

## P2 — Reemplazo estructural del historial

### 3. `ItemEvent` e historial canónico

- **ODD:** [`item-event-history.md`](./item-event-history.md)
- **Estado:** `defective` (2026-12-11). Las Fases 0-5 se implementaron, pero el módulo quedó defectuoso en juego (pickups sin notificaciones fiables pese a varios fixes); no se sigue corrigiendo este pipeline y se rediseñará desde cero más adelante. El código actual se conserva como referencia desechable.
- **Alcance inicial:** Fases 0-5, cliente primero (histórico; supersedido por el rediseño).
- **Por qué después de P1:** reutiliza la disciplina de config/red y, en Fase 6, `SettingsService`/`NetworkGateway`. La Fase 0 puede empezar en paralelo sin tocar el pipeline de política.
- **Reemplaza:** [`item-pickup-and-drop-history.md`](./item-pickup-and-drop-history.md), conservado como referencia.
- **Relación:** corrige el historial repetido y las cantidades infladas; la identidad estable se apoya en `ItemStackResolver` y en la deuda documentada en [`to-migration.md`](../../to-migration.md).
- **Siguiente paso:** ninguno hasta el rediseño desde cero que decida el usuario (incluye redefinir si la autoridad de servidor/Fase 6 sigue aplicando).

## P3 — Features pendientes

### 4. Integraciones universales

- **ODD:** [`universal-mod-integrations.md`](./universal-mod-integrations.md)
- **Abiertos:** contratos y pruebas de Modular Backpacks (1.2-1.6); contexto de Crucibulum (2.1-2.5).
- **Relación:** la integración de mochilas modulares puede reutilizar la identidad estable de `ItemEvent` y el ownership de política compartida.
- **Siguiente paso:** definir contratos de origen/destino para anclajes externos y perfiles JSON (1.2).

## P5 — Cierre documental

### 5. Utilidades compartidas

- **ODD:** [`shared-utils-extraction.md`](./shared-utils-extraction.md)
- **Abierto:** documentación y changelogs (checkbox 7); el resto está completado.
- **Relación:** `ItemStackResolver.SerializeIdentityAttributes` es la base actual de identidad que `item-event-history.md` debe endurecer.
- **Siguiente paso:** cerrar la documentación pendiente o mover el checkbox a una tarea de documentación si ya no aplica.

### 6. Endurecimiento de seguridad y rendimiento

- **ODD:** [`security-performance-hardening.md`](./security-performance-hardening.md)
- **Estado:** `completed`; checklist A-D y cierre en verde.
- **Relación:** referencia para las validaciones de red y las cachés que tocan `shared-policy-authority.md` e `item-event-history.md`.
- **Siguiente paso:** ninguno; se conserva como referencia.

## Referencias futuras

- [`crafting-tracking.md`](./crafting-tracking.md): contrato de seguimiento de crafteo. No se implementa hasta cerrar el rediseño de `item-event-history.md` y `shared-policy-authority.md` Fases 1-4. Define `CraftHistoryEntry`, `CraftTransactionTracker`, la fuente `GridRecipe.ConsumeInput` y las proyecciones de historial/progreso.

## Referencias cerradas relacionadas

Se conservan en `odd/tasks/` porque documentan decisiones que los ODD activos reutilizan:

- [`resource-particles-buried-loot.md`](./resource-particles-buried-loot.md): feature original de partículas, `completed`; el ajuste final al tope de 1,5 bloques quedó completado en [`archive/seraphqol-inventory-and-particle-bugfixes.md`](./archive/seraphqol-inventory-and-particle-bugfixes.md).
- [`bigger-backpacks.md`](./bigger-backpacks.md): baseline de `quantitySlots`, relevante para política de mochilas.
- [`stack-sizes.md`](./stack-sizes.md): cálculo de stacks, relevante para política de stacks.
- [`loot-and-accessibility-integrations.md`](./loot-and-accessibility-integrations.md): autoloot, HUD de colmenas y perfiles de loot.
- [`embed-ui-module.md`](./embed-ui-module.md): origen del módulo UI y del naming heredado documentado en `to-migration.md`.
- [`improved-handbook-recipes.md`](./improved-handbook-recipes.md): base para el futuro seguimiento de recetas.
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

No se borró ningún documento.
