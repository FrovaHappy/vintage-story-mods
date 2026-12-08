# Task: Partículas sutiles para loot enterrado (cofres, vasijas y suelo con huesos)

- **Origen:** `mods/seraph-qol` (`seraphqol`), sistema existente de partículas de recursos.
- **Estado:** `completed` (implementado; verificación visual confirmada por el usuario; ajuste final al tope de 1,5 bloques completado en `archive/seraphqol-inventory-and-particle-bugfixes.md`)
- **Archivos clave:**
  - `mods/seraph-qol/src/Visuals/ResourceParticlesPolicy.cs`
  - `mods/seraph-qol/src/Visuals/ResourceParticlesService.cs`
  - `mods/seraph-qol/src/Patches/SeraphQoLResourceParticlePatches.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
  - `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
  - `tests/SeraphQoL.Tests/VisualIndicatorsTests.cs`
  - `tests/SeraphQoL.Tests/SeraphQoLConfigTests.cs`
  - `tests/SeraphQoL.Tests/LocalizationTests.cs`
  - `mods/seraph-qol/changelogs/unreleased.md`
  - `mods/seraph-qol/publisher/description.html`
  - `mods/seraph-qol/publisher/metadata.md`

## Objetivo y Alcance

Añadir tres categorías de partículas nativas sutiles a bloques de exploración que suelen quedar enterrados, con un alcance máximo de 1,5 bloques:

- **Cofre arruinado:** cofres de madera y de junco en sus variantes arruinadas (`collapsed1..4`, `aged`, `aged2`) y el montón de restos vacío (`clutter` con tipo `chestrubble`). El estado vacío también emite para no delatar si el cofre conserva loot.
- **Vasija de loot:** `lootvessel-*` (todas las variantes de `loottype`).
- **Suelo con huesos:** `bonysoil` (bloque completo). Desactivado por defecto.

Las partículas nacen en la cara superior del bloque y ascienden sin gravedad ni colisión; el terreno las oculta hasta que emergen. No se escanea el mundo ni se consulta la profundidad. La intensidad debe ser baja, de pista ambiental que premia la exploración, no de baliza.

Fuera de alcance: `clayshattered-*`, `bonyremains-*`, `clutter-skeleton-*`, `clutter-pile-bones*`, `carcass-*`, `drycarcass-*`, cambios de servidor, red o mundo.

## Decisiones cerradas

### Categorías y reglas

| Categoría | Coincidencia | Toggle |
|---|---|---|
| `RuinedChest` | `chest-*`, `stationarybasket-*` y `clutter`, filtrados por tipo de block entity | `HighlightRuinedChestParticles` (`true`) |
| `CrackedVessel` | `lootvessel-*` | `HighlightCrackedVesselParticles` (`true`) |
| `BonySoil` | `bonysoil` exacto | `HighlightBonySoilParticles` (`false`) |

Todas las categorías quedan condicionadas por `EnableResourceParticles`.

### Filtrado por posición de los cofres

- Los cofres de madera y de junco comparten un único código de bloque por orientación; el tipo (`collapsed1..4`, `aged`, `aged2`) vive en `BlockEntityGenericTypedContainer.type`.
- El montón vacío es un bloque `clutter`; su tipo vive en `BEBehaviorShapeFromAttributes.Type` y debe ser `chestrubble`.
- `ResourceParticlesPositionPolicy` centraliza:
  - `IsRuinedChestType(string?)` para `collapsed1..4`, `aged`, `aged2` y `chestrubble`.
  - `ShouldEmitRuinedChestParticles(Block, IBlockAccessor, BlockPos)` para leer el tipo del block entity o behavior.
- Las partículas se adjuntan a los block types completos (`chest-*`, `stationarybasket-*`, `clutter`) y un postfix de Harmony en `Block.ShouldReceiveClientParticleTicks` decide por posición si el bloque debe emitir.
- `CaptureOriginals()` incluye esos wildcards para poder restaurar los bloques al apagar el toggle.

### Envelope de partículas

- Columna ascendente de 1,5 bloques como máximo: `PosOffset.y ≈ 0.20 ± 0.03`, `Velocity.y ≈ 0.90 ± 0.10`, `LifeLength ≈ 0.65 ± 0.05`; el peor caso con tamaño incluido queda en ~1,2 bloques.
- `GravityEffect = 0`, `TerrainCollision = false`, `DieInLiquid = false`.
- `WindAffectednes ≈ 0.15` para que la columna no se incline antes de salir.
- `OpacityEvolve` cuadrática negativa; desvanecimiento en el último tercio.
- Helper local `CreateRisingParticle(...)` para compartir el envelope.

### Paletas e intensidad

- **Cofre:** polvo dorado apagado (H40±5, S170±25, V190±25, A140±30; cantidad 0.20±0.05; tamaño 0.18±0.04; Quad) y brillo escaso (H45±5, S60±30, V240±15, A200±30; cantidad 0.025±0.008; tamaño 0.07±0.015; Cube).
- **Vasija:** polvo terracota (H22±5, S150±25, V155±20, A140±30; cantidad 0.22±0.05; tamaño 0.19±0.04; Quad) y esquirlas cerámicas (H32±8, S90±25, V190±25, A180±30; cantidad 0.04±0.012; tamaño 0.08±0.02; Cube, gravedad 0.05, encogen).
- **Suelo con huesos:** polvo hueso pálido (H38±5, S25±10, V215±15, A110±25; cantidad 0.18±0.04; tamaño 0.18±0.04; Quad) y motas (H35±5, S20±10, V230±15, A170±30; cantidad 0.025±0.008; tamaño 0.07±0.015; Cube, gravedad 0.02, encogen).

### Implementación

- Tabla única `ResourceParticleRule` compartida por `ResourceBlockClassifier` y `ResourceParticlesService` para las categorías que se identifican por código.
- `ResourceParticlesService` adjunta las partículas de cofre a los wildcards de posición y registra con `ModDebug` cuántos bloques encuentra cada wildcard.
- El postfix de Harmony solo actúa en cliente y solo sobre `BlockGenericTypedContainer` y `BlockClutter`.
- `BonySoil` busca con wildcard `bonysoil*` y filtra con un matcher exacto para excluir las capas `bonysoil-1..7`.
- Añadir las tres propiedades a `SeraphQoLClientConfig` y sus casos en `ApplySetting`.
- Añadir los tres controles a `configlib-patches.json` con pesos entre `10.900` y `11.0`.
- Añadir claves en los cuatro idiomas, mencionando el alcance máximo de 1,5 bloques y que el cofre vacío también emite.
- Actualizar changelog `unreleased.md`, `publisher/description.html` y `publisher/metadata.md`.

## Checklist

- [x] 1. Contratos / tipos: ampliar `ResourceCategory`, `ResourceParticlesOptions`, la tabla de reglas y la política por posición; añadir propiedades de configuración.
- [x] 2. Pruebas unitarias (TDD): clasificador por código, política de tipos arruinados, exclusión de `clayshattered-*`, defaults y `ApplySetting`, paridad de localización.
- [x] 3. Implementación + localización: servicio, filtro por posición, ConfigLib, lang, changelog y publisher.
- [x] 4. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1`, `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` y Zero Dead Code.
- [x] 5. Verificación visual en juego: partículas visibles, filtradas por tipo y sin emitir en cofres normales. Confirmada por el usuario.
- [x] 6. Reajuste del envelope y los textos al tope de 1,5 bloques completado en `archive/seraphqol-inventory-and-particle-bugfixes.md` (P0 cerrado).

## Notas

- El alcance máximo de 1,5 bloques es difuso por diseño: una partícula puede escapar desde un bloque algo más profundo, pero la emisión se extingue antes de ser visible desde la superficie a profundidades mayores.
- El estado vacío del cofre de madera se consigue porque las variantes `collapsed1..4` cambian a `clutter` con tipo `chestrubble` al vaciarse.
- Las vasijas de loot no tienen estado vacío persistente: al romperse/saquearse desaparecen.
- Reconciliado con `archive/seraphqol-inventory-and-particle-bugfixes.md`: el nuevo tope de 1,5 bloques se aplica solo a cofres, vasijas y suelo con huesos; las chispas de hierro meteórico quedan fuera de alcance.
- Esta ODD cierra la feature original. El ajuste final de envelope, textos y verificación funcional del tope de 1,5 bloques quedó completado en `archive/seraphqol-inventory-and-particle-bugfixes.md`.
