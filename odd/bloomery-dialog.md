# Task: Menú de diálogo para bajo horno (bloomery) en Seraph QoL

- **Origen:** `mods/seraph-qol` (`seraphqol`)
- **Estado:** `done`
- **Archivos clave:**
  - `mods/seraph-qol/src/Bloomery/BloomeryCalculatorModels.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryInteractionGuard.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryService.cs`
  - `mods/seraph-qol/src/Bloomery/GuiDialogBloomeryCalculator.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryMenuInventory.cs`
  - `mods/seraph-qol/src/Bloomery/BloomeryFlameElement.cs`
  - `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`
  - `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.Bloomery.cs`
  - `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLServerConfig.cs`
  - `mods/seraph-qol/src/Policy/SharedPolicy.cs`
  - `mods/seraph-qol/src/Policy/PolicyBuilder.cs`
  - `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
  - `mods/seraph-qol/assets/seraphqol/lang/{en,es-es,es-419,ru}.json`
  - `mods/seraph-qol/publisher/description.html`
  - `mods/seraph-qol/publisher/metadata.md`
  - `tests/SeraphQoL.Tests/BloomeryCalculatorTests.cs`
  - `tests/SeraphQoL.Tests/BloomeryInteractionGuardTests.cs`

## Objetivo y alcance

Agregar un menú de diálogo para el bajo horno vanilla (`bloomerybase`) en `seraphqol`, limitado a la etapa de preparación (sin quemar y sin producto terminado dentro). Desde el diálogo se puede agregar y retirar mineral y combustible antes del encendido. El encendido queda 100% vanilla: sin botón de ignición, con antorcha por el gesto vanilla, y sin modificar el tiempo de quemado.

## Decisiones cerradas

- **Apertura:** clic derecho plano sobre el bajo horno abre el diálogo, con cualquier ítem en la mano (incluido vacío). Excepciones que dejan pasar el comportamiento vanilla intacto:
  - Bloque de chimenea en la mano: coloca la chimenea como vanilla.
  - Ítem ignitable (antorcha) en la mano: flujo de encendido vanilla intacto.
  - `Ctrl` + clic derecho: agregado rápido vanilla (+5).
- **Solo etapa de preparación:** el diálogo no abre una vez encendido el horno; tampoco abre ni permite operar cuando el slot de salida tiene producto. Después de cocido, el material se obtiene destruyendo el bloque, como en vanilla. El guard de servidor rechaza igualmente cualquier ajuste si está quemando o si hay salida.
- **Encendido 100% vanilla:** no existe botón de encendido en el diálogo; el tiempo de quemado vanilla no se modifica bajo ninguna configuración (el multiplicador de capacidad no extiende la duración).
- **Equivalencia de minerales:** dos casillas de mineral que alimentan el único slot de mineral vanilla. Dos minerales son equivalentes cuando producen el mismo resultado con la misma ratio efectiva: misma clave de `SmeltedStack` + ratio efectiva (`bloomeryFuelRatio` del stack ?? `SmeltedRatio`) + mismo comportamiento `mergeUnitsInBloomery`. Ejemplo cerrado: cuarzo y cuarzo limpio (mismo vidrio, ratio 4). El servidor convierte el mineral equivalente agregado al tipo canónico ya presente en el slot (1:1); al retirar, sale el tipo canónico. Si el slot está vacío, el primer mineral agregado define el canónico.
- **Combustible:** una sola casilla, un solo tipo, como vanilla; el agregado se clampea a `ceil(mineral / ratio)` igual que vanilla.
- **Disposición (imagen de referencia):** dos casillas reales de inventario para mineral en la fila superior, un signo `=` y una casilla pasiva con el resultado previsto; la casilla real de combustible queda debajo y aparece un mensaje cuando el horno está listo para encender. Sin botones: drag-and-drop y clic se comportan como en cualquier inventario vanilla (clic sin ítem en el cursor no hace nada; con ítem en la casilla, lo retira al cursor; con ítem en el cursor, lo agrega). Cada casilla respeta tipo, equivalencia y capacidad. El combustible mantiene la capacidad vanilla de 6 (× multiplicador) y puede cargarse antes que el mineral. Al abrir el menú se abre también el inventario vanilla del jugador para poder arrastrar desde hotbar/mochila.
- **Fuentes y destinos:** los ítems se mueven desde el inventario del jugador con el protocolo de inventarios vanilla (cursor y drag-and-drop). El servidor mantiene la copia autoritativa del menú: mueve temporalmente el contenido del bloque a un inventario de sesión por jugador y bloque, aplica cada movimiento en su lado y vuelca el resultado al bloque al cerrar, al desconectarse o antes de guardar el mundo. No se confía en stacks enviados por el cliente; distancia ≤ 6, claim `Use`, etapa de preparación, tipo/equivalencia y capacidad se revalidan en servidor.
- **Capacidad:** un único multiplicador entero de servidor expuesto en ConfigLib, `BloomeryCapacityMultiplier` (default `1` = vanilla; rango cerrado `1`–`4`). Afecta a la vez al combustible (efectivo = 6 × multiplicador) y al mineral (efectivo = ratio × combustible efectivo). Es el único cambio numérico: no toca tiempo de quemado ni proporciones. Al cerrar, el combustible sobrante por encima de `ceil(mineral / ratio)` vuelve al jugador para que el horno quede encendible.
- **Activación:** interruptor único de servidor `EnableBloomeryCalculator` (default `true`) sincronizado con el cliente vía el policy compartido existente; no hay toggle de cliente. Con la feature apagada, el juego vanilla queda intacto.
- **Lectura de estado:** como el contenido del bajo horno vanilla no es público, el estado (quemando, chimenea presente, salida presente, mineral/combustible dentro, capacidades y ratio efectivas) llega al cliente por paquete de escaneo construido en el servidor; la apertura solo muestra el diálogo si el snapshot confirma etapa de preparación.

## Cómo se implementará

1. **Dominio puro + TDD:** clasificación mineral/combustible con los umbrales vanilla (punto de fusión `[1000,1500)` con `SmeltedStack`; combustible con `BurnTemperature >= 1200` y `BurnDuration > 30`), clases de equivalencia, capacidad efectiva desde el multiplicador, resultado previsto, estado según `CanIgnite` vanilla (preparación / vacío / falta combustible / chimenea ausente / listo) y guard de interacción (activado, distancia, claim, no quemando, sin salida). Sin `ICoreAPI` en el núcleo.
2. **Config:** `EnableBloomeryCalculator` y `BloomeryCapacityMultiplier` en `SeraphQoLServerConfig` (con `Normalize`/clamp y handler `ApplySetting`), incorporados a `InventoryPolicy` y sincronizados con el paquete de policy existente; entradas en `configlib-patches.json` y claves de idioma en los cuatro locales. Búsqueda cercana: reutilizar la config cliente del alloy sin claves nuevas.
3. **Red y servidor:** paquetes de escaneo y cierre del bloomery en `SeraphQoLPackets.cs`, registrados con throttling en `SeraphQoLModSystem`; handlers en `ServerInventoryExecutor` que crean una sesión de inventario por jugador y bloque, mueven temporalmente el contenido del bloque a ella y la vuelcan de vuelta al cerrar, al desconectarse o antes de guardar el mundo. `MarkDirty` sobre el bloque tras el volcado.
4. **Cliente:** `BloomeryService` (snapshot por posición, apertura del inventario de sesión) y `GuiDialogBloomeryCalculator : UiDialogBase` con la disposición cerrada (2 mineral reales / `=` / resultado pasivo / combustible real, sin botones). Usa `AddItemSlotGrid` y `AddPassiveItemSlot`, por lo que drag-and-drop, clic izquierdo/derecho y Shift funcionan como en vanilla. Un tick de 100 ms refresca capacidades, resultado y mensaje de listo sin cerrar el diálogo. Abre también el inventario vanilla del jugador para arrastrar desde hotbar/mochila. Prefijo Harmony en `BlockBloomery.OnBlockInteractStart`, consciente del lado, con las excepciones vanilla cerradas; no abre si `IsBurning` ni si el snapshot trae salida.
5. **Capacidad (solo en el diálogo):** el multiplicador se aplica en las casillas y en la validación de servidor; no se parchea la capacidad vanilla. El agregado rápido vanilla (`Ctrl` + clic derecho) y la ignición siguen usando los topes vanilla; sin tocar `CanIgnite`, `DoSmelt` ni tiempos de quemado.
6. **Cierre:** documentación visible en `publisher/description.html` y `metadata.md`, entrada en `mods/seraph-qol/changelogs/unreleased.md`.

## Checklist

- [x] 1. Exploración y decisiones cerradas con el usuario (alcance, apertura, equivalencia, capacidad, disposición)
- [x] 2. Contratos puros y pruebas (TDD: clasificación, equivalencia cuarzo/cuarzo limpio, capacidad ×multiplicador, guard quemando/salida/distancia/claim, clamp de config)
- [x] 3. Config de servidor sincronizada + ConfigLib + localización (`bloomery-*`, cuatro locales)
- [x] 4. Paquetes de red, guard y sesión de inventario en servidor (movimiento autoritativo y volcado al bloque/cierre/guardado)
- [x] 5. Cliente: servicio de snapshot, diálogo con casillas reales de inventario (drag-and-drop), apertura bloqueada al quemar o con salida
- [x] 6. Harmony: apertura con excepciones vanilla (chimenea, ignitable, `Ctrl`/`Shift`)
- [x] 7. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1`, `scripts/package-mods.ps1 -BuildOnly`, Zero Dead Code, changelog y publisher
