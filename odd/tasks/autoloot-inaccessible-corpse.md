# P0 · AutoLoot deja inaccesible el cuerpo cosechado

- **Estado:** `in-progress` · reportado en SP el 2026-12-19.

## Plan · 2026-12-20

- [x] Aislar el corte previo a AutoLoot. Verificar que los cuatro observadores reciben los argumentos por valor y corresponden a las firmas de Vintage Story 1.22.7.
- [x] Trazar inicio, fin, cancelación y `SetHarvested` en ambos lados en los registros de depuración.
- [ ] Repetir el corte de la sesión SP de las 15:43 con cuchillo de acero sobre dos errantes de dos cabezas, uno con AutoLoot activado y otro desactivado. Correlacionar `knife`, `cut` y apertura por entidad y lado.

En 1.22.7 `OnInteract` registra el inventario en el gestor antes de crear el diálogo y gestiona su cierre. El prefijo omitía ambos pasos y la reapertura manual solo creaba el diálogo. Además, el servidor podía omitir la respuesta ante un rechazo con contenido.

- [x] Acotar la espera al último objetivo, con recuperación ante rechazo, demora o segundo clic. Probar la decisión sin GUI.
- [x] Devolver la apertura al flujo original del cliente y comprobar que el servidor abrió el inventario antes de mover ítems.
- [ ] Verificar GUI y red en juego por separado.
- [x] Pruebas de regresión y paquetes Release. El servidor dedicado aislado llegó a `RunGame` con ambos mods sin avisos de valoraciones. Queda verificar el canal de ajustes en el cliente SP.

## Implementación y síntoma original

El cliente recupera la interacción vanilla cuando quedan objetos, al repetir el clic o al pasar 1,5 s sin respuesta. Solo mantiene pendiente el último objetivo. El servidor comprueba la apertura antes de mover objetos y comunica si quedan sobrantes incluso ante un rechazo. Las pruebas cubren la decisión de reapertura, los filtros y los paquetes. Falta validar el diálogo real.

- **Síntoma:** al activar AutoLoot e interactuar con un cuerpo, el jugador no recibe el botín y tampoco puede acceder al contenido.
- **Antecedente:** [cierre de cuerpos vacíos y supresión del diálogo](archive/autoloot-empty-corpse-close-and-camera.md).

## Evidencia y límites

`server-audit.log` registra extracción manual de fibras en `harvestableContents-3288` y `3289` a las 20:21:26 y 20:21:45. No hay traza de decisión ni de entrega de AutoLoot que identifique el intento fallido. No se puede atribuir el fallo a esas entidades. Item Activity registra el resultado al recibir `AutoLootCompletedPacket`; la autorización y el movimiento se ejecutan antes.

## Hipótesis iniciales (antes de la corrección)

1. `SeraphQoLInventoryPatches.PrefixHarvestableInteract` puede omitir `OnInteract` completo en cliente. Comprobar que el servidor recibe la interacción y ejecuta `PostfixHarvestableInteract`.
2. `ShouldSuppressCreatureContents` puede ocultar la interfaz si el inventario local todavía es nulo o vacío. `TryAutoLootHarvestable` retorna sin enviar resultado si `!attempt.Applied && !empty`. Si el cliente ya suprimió el diálogo, queda sin respuesta para abrirlo. Revisar también las salidas por política, excepciones y el identificador único `_autoLootSuppressedEntityId` ante clics consecutivos.

## Criterios de cierre

- Registrar entidad, decisión local, recepción en servidor, motivo de rechazo, cantidad movida, sobrantes y recuperación del diálogo. Reproducir con AutoLoot activo e inactivo, con y sin Item Activity, en SP y MP.
- Si queda contenido o falla el intento, permitir abrirlo manualmente sin perder ni duplicar ítems. Cubrir inventario lleno, filtros, distancia, sincronización tardía y cambio rápido de objetivo.
- Conservar el cierre de cuerpos vacíos, evitar el destello al saquear todo y respetar los cuerpos sin cosechar.
