# Roadmap — Vintage Story Mods

Ideas futuras en orden; el detalle vive en los ODD ([`odd/tasks/index.md`](odd/tasks/index.md)). Lo de la próxima release va en `mods/<mod>/changelogs/unreleased.md`, no aquí.

- **Prioridades:** P0 regresión · P1 base transversal · P2 reemplazo estructural · P3 feature · P5 cierre documental · Sin fecha = aparcada.
- **Uso:** idea suelta → [Ideas](#ideas); petición de un usuario → [Peticiones](#peticiones); idea madura → ODD en `odd/tasks/{slug}.md` y fila al tablero; al cerrar → [Hecho](#hecho). Aquí una fila por idea, sin duplicar el detalle del ODD.

## Tablero

[Registro de incidencias y optimizaciones](track-isuess.md)

### Settings

| Prioridad | Título |
| :--- | :--- |
| **P1** | [Búsqueda y filtros rápidos](odd/tasks/settings-search.md) |
| **P2** | [Editor visual de JSON en árbol](odd/settings-json-tree-editor.md) |
| **P2** | [Revisión de cambios, deshacer y rehacer](odd/tasks/settings-history.md) |
| **P2** | [Dependencias, ayuda y aplicación de cambios](odd/tasks/settings-guidance.md) |
| **P3** | [Selector de objetos y patrones](odd/tasks/settings-item-picker.md) |
| **P3** | [Favoritos y modos básico y avanzado](odd/tasks/settings-preferences.md) |
| **P3** | [Perfiles, importación y exportación](odd/tasks/settings-profiles.md) |

## Ideas

Sin ODD todavía. Al añadir una: `| <idea> | <origen/ámbito> | <primer paso> |`

| Idea | Origen | Siguiente paso |
| :--- | :--- | :--- |
| Ampliar el [indicador de interacción](odd/tasks/archive/interaction-indicator.md) al encendido de fuego, recolección de plantas, vendajes y otras acciones prolongadas | SeraphQoL · HUD | Identificar inicio, duración y cancelación de cada acción, incluidos los modificadores de velocidad |
| Autoridad por jugador para Item Activity (fase 9/6B) | `seraphqol` | Al retomarla, definir el contrato de red y verificar con dos jugadores |
| Reputación personal por jugador y comerciante: fidelidad, pedidos, ofertas especiales y descuentos limitados | `tradersoverhaul` | Diseñar después de la economía regional; separar de la prosperidad compartida y respetar el margen de reventa |
| Seguimiento de crafteo: una fila por crafteo (receta, entradas/salidas, devoluciones) sobre `ItemActivityJournal` | `seraphqol` | Aparcado; al retomarlo, crear ODD nuevo |

## Peticiones

Peticiones de usuarios (ModDB), sin ODD todavía. Misma plantilla: `| <petición> | <origen/ámbito> | <primer paso> |`

| Petición | Origen | Siguiente paso |
| :--- | :--- | :--- |
| ¿Funciona Traders Overhaul con otros mods de traders? [Trader Expansion](https://mods.vintagestory.at/tradie), [Ale Traders](https://mods.vintagestory.at/aletraders), [Fish Traders](https://mods.vintagestory.at/fishtrader), [Animal Traders](https://mods.vintagestory.at/animaltrader), [Wild Animals Trader](https://mods.vintagestory.at/wildanimalstrader), [Mushroom Trader](https://mods.vintagestory.at/mushroomtrader) | @ThyCrownedKing · `tradersoverhaul` | Probar cada mod: el diálogo custom entra por `EntityTradingHumanoid.TryOpenTradeDialog` (`TraderDialogPatch`); si usan entidad/diálogo propios, quedarán fuera y habrá que decidir ampliación por mod o documentar la incompatibilidad |
| Compat de Quick Store con [MoreInventorys](https://mods.vintagestory.at/moreinventorys): racks de slots dinámicos, armarios, crates/baskets | @ThyCrownedKing · `seraphqol` | Probar ambos mods: hook `GuiDialogBlockEntityInventory.OnGuiOpened` vs `ResolveTargetInventory` en servidor |
| Equip Shield con Modular Backpacks: sacar el escudo del anclaje externo de la mochila (slot de escudo) y devolverlo al mismo sitio al alternar | @Roflnomish · `seraphqol` | Definir contratos origen/destino para anclajes externos (ítems anidados en `placed_addons`, no un `IInventory`) con validación autoritativa en servidor; perfiles JSON si aplica |
| Calculadora de aleaciones con Crucibulum: fundir en el crisol de la forja en vez de en fogata y que ahí también muestre la calculadora | @Roflnomish · `seraphqol` | Abrirla desde `GuiDialogCrucibleForge`/`BlockEntityCrucibulumForge` (crisol, carga y temperatura reales); hoy solo se abre desde la fogata vanilla; sin depósitos automáticos salvo ruta de servidor segura |

## Hecho

- 2026-12-20 · [Indicador de interacción: cuchillo, progreso y aviso de engranaje temporal](odd/tasks/archive/interaction-indicator.md)
- 2026-12-20 · [AutoLoot V2: saqueo y acceso manual al cadáver](odd/tasks/archive/autoloot-inaccessible-corpse.md)
- 2026-12-20 · [Settings Sync: sincronización en caliente en SP y MP](odd/tasks/archive/settings-live-sync.md) · SeraphQoL y TradersOverhaul.
- 2026-12-20 · [Item Activity V2: historial y notificaciones locales](odd/tasks/archive/item-event-history.md) · [Verificación SP/MP](odd/tasks/archive/item-activity-containers.md)
- 2026-12-19 · Settings: [Cambios pendientes, ámbito y herencia](odd/tasks/settings-state.md)
- 2026-12-18 · Estado por jugador: favoritos y bloqueos — [`player-state-authority.md`](odd/tasks/archive/player-state-authority.md)
- 2026-12-18 · Diagnóstico por lado, tema SystemUI vanilla y compatibilidad de parches — [`vanilla-technical-debt.md`](odd/tasks/vanilla-technical-debt.md)
- 2026-12-11 · Cierre documental de `modules/utils` — [`shared-utils-extraction.md`](odd/tasks/shared-utils-extraction.md)
- 2026-12-10 · Política compartida y autoridad cliente/servidor — [`shared-policy-authority.md`](odd/tasks/shared-policy-authority.md)
- Endurecimiento de seguridad y rendimiento (referencia) — [`security-performance-hardening.md`](odd/tasks/security-performance-hardening.md)
