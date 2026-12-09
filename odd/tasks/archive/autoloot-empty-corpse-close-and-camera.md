# Task: Autoloot cierra cuerpos vacíos y sin sacudida de cámara

- **Origen:** `seraph-qol`
- **Estado:** `completed`
- **Archivos clave:** `mods/seraph-qol/src/SeraphQoLModSystem.cs`, `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs`, `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`, `mods/seraph-qol/src/Loot/AutoLootPlanner.cs`, `mods/seraph-qol/src/Loot/ServerAutoLootService.cs`, `tests/SeraphQoL.Tests/`

## Objetivo y Alcance

Con AutoLoot activo, el contenido de animales y monstruos debe cerrarse siempre, incluso cuando el cuerpo no tiene loot. Además, la cámara no debe sacudirse con el destello del diálogo de contenido al vaciar el cuerpo con AutoLoot.

## Decisiones cerradas

### Cierre de cuerpos vacíos

- El servidor cierra el inventario del cuerpo (`IInventory.Close(player)`) cuando tras el autoloot queda vacío, sin depender de que el cliente reciba un paquete puntual.
- El cierre ocurre también si el cuerpo ya estaba vacío al interactuar y AutoLoot está activo.
- El cierre se limita a cadáveres ya cosechados (`IsHarvested`): en un cuerpo sin cortar el inventario todavía está vacío porque los drops se generan al cortarlo, y `Close` dispararía `EntityBehaviorDeadDecay.DecayNow()` y lo haría desaparecer antes de poder cortarlo. El autoloot tampoco intenta nada en cuerpos sin cosechar.

### Sin destello del diálogo

- La causa de la sacudida es que el cliente crea `GuiDialogCreatureContents` de forma local en `EntityBehaviorHarvestable.OnInteract` y el paquete de autoloot lo cierra después de un viaje de red, dejando un destello de un frame o más.
- Cuando AutoLoot aplica al cuerpo, el cliente no abre el diálogo: un prefijo del parche de interacción omite esa rama del cliente; el servidor sigue autorizando y vaciando el inventario.
- Si el servidor no puede mover todo el contenido (inventario lleno, lista negra), el paquete de resultado indica que quedan ítems y el cliente abre el diálogo de contenido con el mismo constructor vanilla, enviando la apertura del inventario al servidor.

### Decisión pura y pruebas

- **Decisión pura y pruebas:** la elegibilidad del cliente reutiliza `AutoLootPlanner.BuildPlan` con `AutoLootPlanner.FromPolicy`, que traduce la política efectiva sin duplicar reglas; el gate cliente solo compara el jugador local, la distancia, el sneak y el inventario vacío.
- Pruebas unitarias de esa función pura; el cableado de GUI y red se valida por compilación y prueba funcional.

### Excepción declarada (AGENT §2.3)

El alta del diálogo cliente y el cierre de inventario servidor son APIs del juego (GUI/red) y se validan por compilación y prueba funcional, no por xUnit.

## Checklist

- [x] 1. Función pura de elegibilidad cliente y sus pruebas en rojo.
- [x] 2. Cierre servidor del inventario vacío tras autoloot.
- [x] 3. Supresión del diálogo cliente y reapertura cuando quedan ítems.
- [x] 4. Localización, changelog y publisher si aplica.
- [x] 5. Verificación completa (599 pruebas en verde + `-BuildOnly` sin errores) y QA en juego confirmada por el usuario.
