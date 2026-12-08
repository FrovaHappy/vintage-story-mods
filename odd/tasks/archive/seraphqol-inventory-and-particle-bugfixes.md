# Task: Corrección de shift-click, refill de hotbar y altura de partículas

- **Origen:** `mods/seraph-qol` (`seraphqol`).
- **Estado:** `completed` (implementado; verificación funcional en juego confirmada por el usuario)
- **Archivos clave:**
  - `mods/seraph-qol/src/StackSizes/StackSizeBaseMaxCache.cs` (nuevo)
  - `mods/seraph-qol/src/StackSizes/StackSizeAssetsService.cs`
  - `mods/seraph-qol/src/Backpacks/BackpackAssetsService.cs`
  - `mods/seraph-qol/src/Common/AssetPolicyApplyGate.cs` (nuevo)
  - `mods/seraph-qol/src/Inventory/HotbarRefillPlanner.cs`
  - `mods/seraph-qol/src/Visuals/ResourceParticleRiseCap.cs` (nuevo)
  - `mods/seraph-qol/src/Visuals/ResourceParticlesService.cs`
  - `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
  - `mods/seraph-qol/publisher/description.html`
  - `mods/seraph-qol/publisher/metadata.md`
  - `mods/seraph-qol/changelogs/unreleased.md`
  - `odd/tasks/resource-particles-buried-loot.md`
  - `tests/SeraphQoL.Tests/StackSizeTests.cs`
  - `tests/SeraphQoL.Tests/AssetPolicyApplyGateTests.cs` (nuevo)
  - `tests/SeraphQoL.Tests/HotbarRefillPlannerTests.cs`
  - `tests/SeraphQoL.Tests/VisualIndicatorsTests.cs`
  - `tests/SeraphQoL.Tests/LocalizationTests.cs`

## Objetivo y Alcance

Corregir tres regresiones de Seraph QoL:

1. **Shift-click de stacks:** al transferir un stack a un inventario, el cliente no debe mostrar una suma que el servidor no acepta (por ejemplo, 128 + 10 mostrado como 138 y 10). El límite efectivo de stack debe ser idéntico en cliente y servidor, también tras sincronizaciones y reaplicaciones de política.
2. **Refill de hotbar:** al vaciarse un slot, debe reponerse desde la mochila cualquier ítem válido, incluida leña (`game:firewood`) y otros ítems genéricos, no solo bloques y consumibles. Los ítems del suelo no participan: el inventario siempre tiene prioridad.
3. **Altura de partículas:** las partículas de cofres arruinados, vasijas de loot y suelo con huesos no deben superar los 1,5 bloques sobre el bloque emisor. Las chispas de hierro meteórico no forman parte de este ajuste.

Fuera de alcance: cambios de balance, nuevas fuentes de refill desde el suelo, rediseño de partículas, altura de las chispas de hierro meteórico o cambios en otros mods.

## Decisiones cerradas

### 1. Base inmutable de `MaxStackSize`

- La base original de `MaxStackSize` se captura una sola vez por instancia de `CollectibleObject` dentro de cada carga del ensamblado, en una caché estática débil.
- La primera captura gana; ninguna reaplicación de política vuelve a tomar como base un valor ya modificado dentro del mismo lado.
- Toda aplicación calcula desde esa base inmutable. Aplicar `P1nksBalanced` dos veces al mismo collectible debe dar el mismo resultado (64 → 128 → 128, nunca 256).
- `Vanilla` restaura la base original (128 → 64).
- **Single-player:** el servidor integrado comparte las instancias de `CollectibleObject` con el cliente, pero cada lado carga su propio ensamblado y, por tanto, su propia caché estática. Si el cliente reaplicara la política, capturaría como base los valores ya modificados por el servidor y los duplicaría (leña 32 → 64 en servidor, 64 → 128 en cliente). El cliente no aplica políticas de assets cuando `ICoreClientAPI.IsSinglePlayer` es verdadero; el servidor integrado es el único dueño de los collectibles compartidos y reaplica en vivo en `ApplyUpdatedServerPolicyLive`.
- La misma puerta se aplica a `BackpackAssetsService`, que sufría la misma duplicación de `quantitySlots` en single-player.
- El cliente sigue recibiendo la política completa por `ServerPolicySyncPacket` y refresca mochilas/diálogos, pero no vuelve a modificar los collectibles compartidos.
- En multijugador dedicado el cliente tiene sus propias instancias y assets vanilla, por lo que sigue aplicando la política localmente.
- No se añade parche de Harmony: con límites idénticos, el merge vanilla se detiene en el mismo máximo en ambos lados y el servidor sigue siendo autoritativo.

### 2. Refill de cualquier ítem desde la mochila

- El refill por vaciado aplica a todos los `RefillItemKind`:
  - `Block`: habilitado por `RefillBlocks`.
  - `Consumable`: habilitado por `RefillConsumables`.
  - `Tool` y `Other`: siempre elegibles para reposición (los tools conservan además el intercambio preventivo por durabilidad).
- Se mantienen las reglas existentes: código exacto, slot de hotbar vacío, slot de mochila no bloqueado, blacklist, delay y validación servidor.
- La única fuente es la mochila del jugador. No se añade ninguna fuente de ítems del mundo/suelo; el refill nunca consume drops, por lo que el inventario siempre tiene prioridad.
- El ejecutor de servidor no cambia: ya acepta cualquier código si el slot de mochila coincide.

### 3. Tope de altura de partículas

- Se centraliza el cálculo en `ResourceParticleRiseCap` con `MaxRiseBlocks = 1.5f` (tope reducido desde 2,5 tras la verificación funcional en juego).
- La altura peor caso se calcula como `PosOffset.y + Velocity.y * LifeLength + Size` y debe ser `<= 1.5`.
- Envelope de `CreateRisingParticle` (cofres, vasijas y suelo con huesos):
  - `PosOffset.y = 0.20 ± 0.03`
  - `Velocity.y = 0.90 ± 0.10`
  - `LifeLength = 0.65 ± 0.05`
  - Peor caso: `0.23 + 1.00 * 0.70 + 0.23 = 1.16` bloques.
- Se mantienen `GravityEffect = 0`, `TerrainCollision = false`, `DieInLiquid = false` y el viento bajo para que la columna no se incline antes de salir.
- Las partículas con gravedad (esquirlas y motas) quedan por debajo del tope y no cambian sus parámetros de vuelo.
- `CreateMeteoricSparks` conserva su envelope y sus textos actuales; no se modifica en este ODD.
- Se elimina de código, lang y publisher cualquier promesa de “hasta 3 bloques” para cofres, vasijas y suelo con huesos.

### 4. Documentación y localización

- Actualizar el ODD existente `resource-particles-buried-loot.md` para que su objetivo, envelope, textos y notas usen 1,5 bloques.
- Actualizar las claves de lang de las cuatro locales con el nuevo tope y sin lenguaje de “visible desde la superficie”.
- Actualizar `publisher/description.html` y `publisher/metadata.md` para describir plumas de hasta 1,5 bloques.
- Añadir las entradas correspondientes en `changelogs/unreleased.md`.

## Implementación

- **Stacks:** crear `StackSizeBaseMaxCache`; sustituir el diccionario por instancia de `StackSizeAssetsService` por la caché compartida; crear `AssetPolicyApplyGate` y usarlo en `StackSizeAssetsService` y `BackpackAssetsService` para no reaplicar políticas de assets en el cliente de single-player; mantener `StackSizeCalculator` sin cambios.
- **Refill:** ajustar `HotbarRefillPlanner.IsDepletionEligible` para que `Other` y `Tool` sean elegibles y los toggles solo vetan bloques y consumibles; no tocar el monitor ni el ejecutor salvo que una prueba lo exija.
- **Partículas:** crear `ResourceParticleRiseCap`; usar sus constantes/validación solo en `CreateRisingParticle`; no tocar `CreateMeteoricSparks`.
- **Pruebas:** añadir casos de idempotencia de la caché, refill de leña/`Other`, toggles de bloques/consumibles y cálculo de altura peor caso del envelope de cofres, vasijas y suelo con huesos.
- **Documentación:** actualizar ODD de partículas, lang, publisher y changelog.

## Checklist

- [x] 1. Contratos / tipos
  - [x] `StackSizeBaseMaxCache` (bug 1)
  - [x] `AssetPolicyApplyGate` (bug 1)
  - [x] `ResourceParticleRiseCap` (bug 3)
- [x] 2. Pruebas unitarias (TDD)
  - [x] Idempotencia de la base de stacks y objetivo 64 → 128 → 128 (bug 1)
  - [x] Puerta de aplicación de assets: solo cliente single-player se omite (bug 1)
  - [x] Leña/`Other` y toggles de refill (bug 2)
  - [x] Altura ≤ 1,5 de cofres/vasijas/suelo de huesos (bug 3)
  - [x] Paridad de localización
- [x] 3. Implementación + localización
  - [x] Caché compartida de `MaxStackSize`, omisión del cliente single-player, changelog y publisher (bug 1)
  - [x] Elegibilidad de refill y textos (bug 2)
  - [x] Envelope de `CreateRisingParticle`, lang, publisher y ODD de partículas (bug 3)
- [x] 4. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1`, `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`, Zero Dead Code y búsqueda de textos “3 bloques”.
- [x] 5. Verificación funcional en juego: shift-click 128+10, refill de 32 leñas y altura visual de partículas de cofres, vasijas y suelo de huesos. Confirmada por el usuario.

## Notas

- En single-player cliente y servidor comparten las instancias de collectibles, pero no la caché estática (una por carga de ensamblado); por eso solo el servidor integrado aplica la política. En multijugador dedicado ambos lados aplican sobre instancias separadas.
- El refill no consume ítems del suelo. Si en el futuro se añade esa fuente, debe ejecutarse después de agotar la mochila.
- La verificación visual de partículas requiere un mundo con cofre enterrado, vasija de loot o suelo con huesos y no se puede automatizar por completo.
- Este ODD reconcilia el trabajo pendiente de `resource-particles-buried-loot.md`; no se duplica su checklist de implementación original.
