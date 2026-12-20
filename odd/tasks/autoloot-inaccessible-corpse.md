# P0 · AutoLoot deja inaccesible el cuerpo cosechado

- **Estado:** `open` · reportado en SP el 2026-12-19. Causa pendiente de reproducción.
- **Síntoma:** al activar AutoLoot e interactuar con un cuerpo, el jugador no recibe el botín y tampoco puede acceder al contenido.
- **Antecedente:** [cierre de cuerpos vacíos y supresión del diálogo](archive/autoloot-empty-corpse-close-and-camera.md).

## Evidencia y límites

`server-audit.log` registra extracción manual de fibras en `harvestableContents-3288` y `3289` a las 20:21:26 y 20:21:45. No hay traza de decisión ni de entrega de AutoLoot que identifique el intento fallido. No se puede atribuir el fallo a esas entidades. Item Activity registra el resultado al recibir `AutoLootCompletedPacket`; la autorización y el movimiento se ejecutan antes.

## Hipótesis a comprobar

1. `SeraphQoLInventoryPatches.PrefixHarvestableInteract` puede omitir `OnInteract` completo en cliente. Comprobar que el servidor recibe la interacción y ejecuta `PostfixHarvestableInteract`.
2. `ShouldSuppressCreatureContents` puede ocultar la interfaz si el inventario local todavía es nulo o vacío. `TryAutoLootHarvestable` retorna sin enviar resultado si `!attempt.Applied && !empty`. Si el cliente ya suprimió el diálogo, queda sin respuesta para abrirlo. Revisar también las salidas por política, excepciones y el identificador único `_autoLootSuppressedEntityId` ante clics consecutivos.

## Criterios de cierre

- Registrar entidad, decisión local, recepción en servidor, motivo de rechazo, cantidad movida, sobrantes y recuperación del diálogo. Reproducir con AutoLoot activo e inactivo, con y sin Item Activity, en SP y MP.
- Si queda contenido o falla el intento, permitir abrirlo manualmente sin perder ni duplicar ítems. Cubrir inventario lleno, filtros, distancia, sincronización tardía y cambio rápido de objetivo.
- Conservar el cierre de cuerpos vacíos, evitar el destello al saquear todo y respetar los cuerpos sin cosechar.
