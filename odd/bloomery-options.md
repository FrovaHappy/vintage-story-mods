# Task: Opciones avanzadas del bajo horno (bloomery)

- **Origen:** `mods/seraph-qol` (`seraphqol`)
- **Estado:** `done`
- **Archivos clave:**
  - `mods/seraph-qol/src/Bloomery/BloomeryCalculatorModels.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryInteractionGuard.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryMenuInventory.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryService.cs`
  - `mods/seraph-qol/src/Bloomery/GuiDialogBloomeryCalculator.cs`
  - `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.Bloomery.cs`
  - `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs`
  - `mods/seraph-qol/src/Patches/BloomeryVanillaPatches.cs` (nuevo)
  - `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`
  - `mods/seraph-qol/src/Policy/SharedPolicy.cs`
  - `mods/seraph-qol/src/Policy/PolicyBuilder.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLServerConfig.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
  - `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
  - `mods/seraph-qol/publisher/description.html`
  - `mods/seraph-qol/publisher/metadata.md`
  - `mods/seraph-qol/changelogs/unreleased.md`
  - `tests/SeraphQoL.Tests/BloomeryCalculatorTests.cs`
  - `tests/SeraphQoL.Tests/BloomeryInteractionGuardTests.cs`
  - `tests/SeraphQoL.Tests/SeraphQoLConfigTests.cs`

## Objetivo y alcance

Extender el menú y el comportamiento del bajo horno vanilla (`bloomerybase`) con opciones de servidor configurables desde ConfigLib: mezcla de combustibles con una segunda casilla, una tercera casilla de mineral, apagado anticipado con acceso al menú durante la combustión y encendido acelerado. Todo cambio queda detrás de `EnableBloomeryCalculator` y de sus propias opciones; con ellas apagadas el comportamiento vanilla queda intacto.

## Decisiones cerradas

- **Mezcla de combustibles (`BloomeryMixedFuelEnabled`, default `true`):** con la opción activada el menú muestra dos casillas de combustible y acepta tipos distintos entre sí (también permite el mismo tipo repartido o fusionado). La capacidad total de combustible sigue siendo compartida y equivale a `6 × BloomeryCapacityMultiplier` entre las dos casillas, no se duplica. Cada unidad de combustible cuenta igual para `CanIgnite` y `DoSmelt`; la duración de combustión vanilla (`5/12` de día) no cambia. Con la opción desactivada se muestra una sola casilla de combustible y el bloque usa únicamente su casilla vanilla.
- **Casillas extra de mineral:** el menú tiene tres casillas reales de mineral y acepta minerales equivalentes al canónico almacenado con la misma regla de equivalencia por resultado y ratio efectivo (por ejemplo cuarzo y cuarzo limpio, o distintas rocas/grados de la misma mena). Las tres comparten la capacidad total de mineral (`ratio efectivo × capacidad de combustible`). Cada casilla conserva su propio tipo y cantidad: al cerrar el menú nunca se fusionan (60 de hematita + 60 de magnetita siguen siendo dos stacks al reabrir); recién al completar la cocción se combinan para generar el resultado (por ejemplo 6 de hierro). Un mineral no equivalente a los ya almacenados se rechaza en el menú y, si llegara al volcado, se devuelve intacto sin convertirse.
- **Almacenamiento en el bloque:** el inventario interno del bajo horno se amplía de 3 a 6 casillas; `0` combustible, `1` mineral vanilla, `2` salida, `3` segundo combustible, `4` segundo mineral y `5` tercer mineral. El inventario vanilla ya persiste todas sus casillas en el árbol del block entity, por lo que mundos existentes cargan con las casillas nuevas vacías.
- **Compatibilidad con vanilla en el bloque:** con `EnableBloomeryCalculator` activo, `CanAdd`, `TryAdd`, `CanIgnite`, `DoSmelt`, `OnBlockBroken` y `GetBlockInfo` del `BlockEntityBloomery` operan sobre las tres casillas de mineral y la capacidad compartida; con `BloomeryMixedFuelEnabled` también suman ambas casillas de combustible. `DoSmelt` reemplaza el método vanilla solo para combinar todas las casillas de mineral equivalentes al completar la combustión; `TryIgnite` mantiene su duración vanilla y se vacían las casillas de combustible usadas. Con las opciones desactivadas estos parches no alteran el resultado vanilla.
- **Acceso al menú encendido (`BloomeryAllowMenuWhileBurning`, default `false`):** permite abrir el menú mientras el horno está quemando en modo de solo lectura: muestra el contenido actual, el progreso de combustión y el estado, sin mover el contenido fuera del bloque ni aceptar movimientos de ítems. El bloque sigue tickeando vanilla durante toda la sesión. Con `BloomeryAllowEarlyExtinguish` activo, la apertura encendida queda permitida aunque `BloomeryAllowMenuWhileBurning` esté desactivado.
- **Apagado anticipado (`BloomeryAllowEarlyExtinguish`, default `false`):** con la opción activada y el horno quemando, el menú encendido muestra un botón `Apagar`; el servidor valida feature, opción, distancia (`≤ 6`), claim `Use`, bloque presente, `IsBurning` y ausencia de salida. Apagar detiene la combustión, reinicia los temporizadores (`burningUntilTotalDays` y `burningStartTotalDays` a `0`), actualiza sonido y marca el bloque dirty; el mineral y el combustible quedan intactos en el bloque, sin generar producto ni duplicar ítems. La sesión de solo lectura se cierra y el jugador puede volver a abrir el menú de preparación.
- **Salida presente:** con producto terminado en la casilla de salida el menú sigue sin abrir ni operar, igual que antes.
- **Encendido acelerado (`BloomeryFastIgnition`, default `false`):** con la opción activada el umbral de sostener el gesto de encendido de `BlockBloomery.OnTryIgniteBlock` baja de `4 s` a `1 s`; el resto de condiciones vanilla de ignición no cambia. El valor se sincroniza por la política compartida y se aplica en cliente y servidor. Con la opción desactivada el método vanilla se ejecuta sin cambios.
- **Configuración:** las cuatro opciones viven en `SeraphQoLServerConfig`, viajan en `ServerPolicySyncPacket`, se exponen en `configlib-patches.json` dentro de la sección del bajo horno y tienen claves en `en`, `es-es`, `es-419` y `ru`. `BloomeryCapacityMultiplier` conserva su rango `1`–`4` y su significado.

## Cómo se implementará

1. **Dominio puro + TDD:** ampliar `BloomeryCalculatorLogic` y `BloomeryInteractionGuard` con número de casillas de mineral (`3`) y de combustible (`2` con mezcla, `1` sin ella), capacidad compartida entre casillas de combustible, suma de combustible de ambas casillas en `EvaluateHeatStatus`, guard de apertura encendida (`AllowMenuWhileBurning`/`AllowEarlyExtinguish`), guard de apagado y umbral de ignición (`FastIgnition` → `1 s`). Mantener todo sin `ICoreAPI`.
2. **Config, política y red:** agregar `BloomeryMixedFuelEnabled` (`true`), `BloomeryAllowMenuWhileBurning` (`false`), `BloomeryAllowEarlyExtinguish` (`false`) y `BloomeryFastIgnition` (`false`) a `SeraphQoLServerConfig` con `Normalize`, `SyncConfigSettingsFrom` y `ApplySetting`; incorporarlas a `InventoryPolicy` y `PolicyBuilder`; nuevos `[ProtoMember]` en `ServerPolicySyncPacket` con valores default; entradas y textos en ConfigLib/i18n. El snapshot del bajo horno incorpora el segundo combustible, los tiempos de combustión/progreso y la marca de solo lectura; se agrega un paquete de solicitud de apagado.
3. **Integración con el bloque (Harmony acotado):** parche postfix en el constructor de `BlockEntityBloomery` para reemplazar `bloomeryInv` por un `InventoryGeneric` de 6 casillas con la misma id; parches de servidor/cliente en `CanAdd`, `TryAdd`, `CanIgnite`, `DoSmelt`, `OnBlockBroken` y `GetBlockInfo` para las casillas `3`, `4` y `5`, la capacidad compartida y la equivalencia de minerales, activos con `EnableBloomeryCalculator` y comportamiento de segundo combustible condicionado a `BloomeryMixedFuelEnabled`; `DoSmelt` se reemplaza con un prefix que combina todas las casillas de mineral equivalentes al finalizar la cocción; parche de `BlockBloomery.OnTryIgniteBlock` que solo toma el control cuando `BloomeryFastIgnition` está activo y devuelve el resultado vanilla si el block entity no existe. Los campos privados de combustión se modifican mediante accesores cacheados.
4. **Menú y sesión de servidor:** `BloomeryMenuInventory` pasa a 5 casillas (`0..2` mineral, `3..4` combustible), con validación de equivalencia de mineral/capacidad compartida, mezcla condicional y modo solo lectura que bloquea poner/quitar. En preparación se mantiene el traslado temporal bloque ↔ menú y el volcado al cerrar/desconectar/guardar, escribiendo cada mineral en su propia casilla `1`, `4` o `5` sin fusionarlos y el combustible en `0` y `3`. En combustión la sesión copia el contenido del bloque a las 3 casillas de mineral sin vaciarlo, marca las casillas como solo lectura y al cerrar/desconectar/guardar descarta la copia. El apagado valida en servidor, detiene la combustión mediante los campos privados y cierra la sesión.
5. **Cliente y UI:** `GuiDialogBloomeryCalculator` muestra tres casillas de mineral equivalente en la fila superior (con `=` y resultado pasivo) y dos casillas de combustible debajo cuando la mezcla está activa; el snapshot envía los tres minerales por separado para que al reabrir encendido se vean los stacks originales. En combustión muestra progreso/estado y, si corresponde, el botón `Apagar` que envía el paquete de apagado. El refresco de 100 ms actualiza capacidades, resultado, progreso y estado sin cerrar el diálogo. El prefijo de interacción permite abrir durante la combustión solo según la política; el resto de gestos vanilla se conserva.
6. **Cierre:** actualizar `publisher/description.html`, `publisher/metadata.md`, `changelogs/unreleased.md`, claves de idioma y pruebas de config/política; verificar con los comandos del repositorio y Zero Dead Code.

## Checklist

- [x] 1. Dominio y pruebas TDD: 3 casillas de mineral, 2 de combustible con capacidad compartida, estado con combustible sumado, guards de apertura encendida y apagado, umbral de ignición y defaults/rangos de config
- [x] 2. Config, política, paquetes y localización: cuatro opciones de servidor, `InventoryPolicy`, `PolicyBuilder`, `ServerPolicySyncPacket`, ConfigLib y los cuatro locales
- [x] 3. Inventario del bloque de 6 casillas y parches acotados de `BlockEntityBloomery` para minerales equivalentes y combustible mixto (persistencia, `CanAdd`, `TryAdd`, `CanIgnite`, `DoSmelt` combinado al finalizar, `OnBlockBroken`, `GetBlockInfo`)
- [x] 4. Menú/servidor: snapshot con tres minerales separados, sesión de solo lectura encendida sin vaciar el bloque, volcado sin fusión de minerales, paquete y handler de apagado anticipado
- [x] 5. Cliente: diálogo con tres minerales y segundo combustible condicional, modo solo lectura, progreso y botón `Apagar`; servicio rellena las tres casillas de mineral y ambas de combustible
- [x] 6. Harmony de interacción e ignición: apertura según política y umbral acelerado con fallback vanilla
- [x] 7. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1`, `scripts/package-mods.ps1 -BuildOnly`, Zero Dead Code, changelog y publisher

## Notas

- El ODD previo [`bloomery-dialog.md`](./bloomery-dialog.md) describe la base de preparación; esta tarea extiende sus decisiones de casillas, apertura y encendido sin modificar el comportamiento vanilla cuando las nuevas opciones están apagadas.
- La capacidad de mineral y de combustible no cambia por la cantidad de casillas: sigue siendo `ratio efectivo × capacidad de combustible` y `6 × multiplicador` respectivamente.
