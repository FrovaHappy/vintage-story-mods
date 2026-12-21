# Task: P0 · AutoLoot V2 y acceso al cuerpo cosechado

- **Estado:** `completed` · reportado en SP el 2026-12-19 y archivado el 2026-12-20.

- **Origen:** SeraphQoL · [BR-002](../../../track-isuess.md#br-002--acceso-al-cadáver-después-de-autoloot).
- **Archivos clave:** `mods/seraph-qol/src/{Loot,Network,Patches}`, `SeraphQoLModSystem.cs`, `tests/SeraphQoL.Tests/Loot`.

## Objetivo y alcance

Conservar el corte, la generación del botín y la autorización de apertura de Vintage Story. Coordinar la recogida por jugador, entidad y operación. Aplazar solo la presentación del diálogo. Mantener el acceso manual a los sobrantes y comunicar a Item Activity únicamente transferencias efectivas.

## Checklist · AutoLoot V2

- [x] Verificar en 1.22.7 el corte, `SetHarvested`, la apertura, el diálogo y el cierre por inventario vacío.
- [x] Probar correlación, caducidad, duplicados, cambio de objetivo, resultados parciales y contrato de red.
- [x] Coordinar la solicitud y la apertura vanilla en servidor. Consumir una sola apertura, comprobar política vigente, inventario y alcance; conservar filtros, ranuras protegidas y orden mochila → barra rápida.
- [x] Integrar la presentación tras `OpenInventory`, recuperar el diálogo sin repetir la transferencia y liberar el inventario local al terminar. Validar el punto de integración contra el ensamblado del juego.
- [x] Actualizar publicación, registro, pruebas completas, limpieza y paquetes Release. 2026-12-20: 1 039 pruebas aprobadas; ambos ZIP sin advertencias ni errores. Arranque dedicado aislado con `EnableAutoLoot=true`, ambos mods, `RunGame` y cierre normal sin jugadores.
- [x] Contrastar cortes en SP/MP, activación en caliente en SP, transferencias parciales y acceso manual en los registros de juego.

## Contrato de interacción

`AutoLootGate` combina una apertura vanilla y una solicitud por conexión y entidad, en cualquier orden, durante 1 s. El servidor consume ambas antes del movimiento. La secuencia de solicitud aumenta por cliente; una respuesta antigua no cambia la presentación de otra operación. `OperationId` identifica las entregas en Item Activity. Desconectar descarta el estado del jugador.

`AutoLootController` mantiene un diálogo pendiente. Un segundo clic, un rechazo con contenido o una espera de 1,5 s permiten recuperar la apertura manual. Al cambiar de objetivo se sincroniza el cierre del anterior. Si el servidor ya cerró un cadáver vacío, solo se cierra la copia local.

## Verificación del corte

- [x] Comparar `7913eab` con su padre y AutoLoot V2: revisar publicación de políticas, registro compartido SP, observadores del cuchillo y apertura después de `OpenInventory`.
- [x] Capturar en `OnHeldInteractStop` los resultados originales de mano secundaria, objetivo, elegibilidad, velocidad, duración y umbral. Identificar parches y ejecución del original sin repetir consultas ni cambiar decisiones.
- [x] Probar la inserción contra 1.22.7 y conservar el cuerpo original ante un patrón desconocido.
- [x] Repetir en SP y contrastar con MP. El 20/12 a las 19:23–19:26 se confirmó en SP la prioridad vanilla del engranaje temporal en la mano secundaria. La misma cabra 3649 pasó de `temporal=True` sin corte a `harvested=True` con entrega parcial al retirar el engranaje. Cuatro cortes completados en SP, nueve en la sesión MP anterior. Conservar la prioridad vanilla.

- [x] Aislar el corte previo a AutoLoot. Verificar que los cuatro observadores reciben los argumentos por valor y corresponden a las firmas de Vintage Story 1.22.7.
- [x] Trazar inicio, fin, cancelación y `SetHarvested` en ambos lados en los registros de depuración.
- [x] Retirar la instrumentación temporal del cuchillo y `SetHarvested` tras confirmar la causa. Conservar los registros de solicitudes, transferencias y recuperación del diálogo.

- [x] Acotar la espera al último objetivo, con recuperación ante rechazo, demora o segundo clic. Probar la decisión sin GUI.
- [x] Devolver la apertura al flujo original del cliente y comprobar que el servidor abrió el inventario antes de mover ítems.
- [x] Revisar las doce respuestas de la sesión MP y las once transferencias manuales de tres inventarios de cadáveres en SP a las 19:51–19:54.

## Implementación y síntoma original

El cliente recupera la interacción vanilla cuando quedan objetos, al repetir el clic o al pasar 1,5 s sin respuesta. Solo mantiene pendiente el último objetivo. El servidor comprueba la apertura antes de mover objetos y comunica si quedan sobrantes incluso ante un rechazo. Las pruebas cubren la decisión de reapertura, los filtros y los paquetes.

- **Síntoma:** al activar AutoLoot e interactuar con un cuerpo, el jugador no recibe el botín y tampoco puede acceder al contenido.
- **Antecedente:** [cierre de cuerpos vacíos y supresión del diálogo](autoloot-empty-corpse-close-and-camera.md).

## Alcance del cierre

El [indicador de interacción](interaction-indicator.md) advierte de la prioridad del engranaje antes del corte. El intento original del 19/12 carece de datos de la mano secundaria. Los registros acreditan acceso manual y saqueo. Quedaron sin verificar en partida todas las combinaciones de cámara, recuperación del diálogo, concurrencia de dos jugadores, latencia, inventario lleno, filtros e Item Activity activo e inactivo.

## Criterios de cierre

- Registrar entidad, decisión local, recepción en servidor, motivo de rechazo, cantidad movida, sobrantes y recuperación del diálogo. Reproducir con AutoLoot activo e inactivo, con y sin Item Activity, en SP y MP.
- Si queda contenido o falla el intento, permitir abrirlo manualmente sin perder ni duplicar ítems. Cubrir inventario lleno, filtros, distancia, sincronización tardía y cambio rápido de objetivo.
- Conservar el cierre de cuerpos vacíos, evitar el destello al saquear todo y respetar los cuerpos sin cosechar.
