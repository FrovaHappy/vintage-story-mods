# Item Activity V2: cobertura de contenedores

**Estado:** `completed` · verificación de las regresiones y archivo el 2026-12-20 · [ODD principal](item-event-history.md).

## Verificación final · Vintage Story 1.22.7

| Sesión del 20/12 (hora local) | Resultado observado en `client-debug.log` |
|---|---|
| SP 12:14–12:18 | Ocho cargas de dos centenos, saldo 94 → 78. Cada `exactKey=False` produjo su `Store`. Se confirma que las claves diferían, aunque el log no identifica el atributo. Se recuperaron 15 de 15 unidades soltadas. |
| MP dedicado local 12:11–12:13 | 38 de 38 unidades recuperadas: 20 pepitas de malaquita, 14 minerales, 2 sílex y 2 obsidianas. Bajo horno: depósito y retirada de 6 carbones; 348 pepitas depositadas desde posesión y 348 retiradas en varios movimientos. |

Los 7 candidatos `OutOfRange` de SP y los 16 de MP coinciden por ID con recogidas registradas. Sin duplicados, desbordamientos ni errores de consumidores en los contadores. MP se contrastó con `server-audit.log` del servidor dedicado local. No se probó la competencia entre dos jugadores. Las secciones siguientes conservan el diagnóstico y la matriz previa a la corrección.

## Segundo ajuste y criterios de aceptación

- Solo en `BlockEntityTrough` de vanilla, una salida de la barra y una entrada al bloque en la misma llamada pueden diferir en atributos si coinciden clase, ID, código y cantidad. Se conserva la identidad de la mano. Comprobar `exactKey` en la traza nueva: la diferencia de atributos es una hipótesis. Esperado: 17 depósitos de 2 y saldo 94.
- El monitor relee el único slot del cursor cada tick y cuando cambia un slot externo, incluso sin aviso del cursor. Esperado en creativo: 6 carbones y dos depósitos de cobre de 6 y 114 si se observan ambos estados intermedios. Repetir en supervivencia.
- En MP se admiten candidatos cercanos rastreados con ganancia local exacta y sin otros jugadores próximos. Esperado en solitario: 11 y 8 recogidas, saldo 15 cada vez. Repetir con un segundo jugador recogiendo junto al primero y comprobar que no se atribuyen sus ganancias al cliente local.

## Verificación del 20/12 después del primer cambio

Fuentes locales: SP `VintagestoryData/Logs/Archive/2026-12-20_02_51_33`; MP `VintagestoryData/Logs/client-debug.log` (11:49–11:55) y `seraphqol-local-server/Logs/server-audit.log`. Horas locales.

- **SP, comedero:** 02:55:18–22, centeno 128 → 110; 03:23:41–43, 110 → 94. Las 17 acciones muestran `LeavingPlayer qty=2` y `BlockEntityTrough:0:511989,3,511930 delta=2 playerChanges=1`. Ningún `Store`. En la segunda tanda `expired` pasa de 40 a 48 y `journal` permanece en 50. El parche sí captura ambas partes. En `ResolveBlock`, una clave ausente devuelve el cambio a pendientes. Es la hipótesis principal: falta registrar qué campo de `ItemKey` difiere y la causa de descarte. Conservar la distinción entre variantes. Control: el cofre sí registra depósito y retirada de 55 de centeno a las 02:55:31–33.
- **MP, bajo horno en creativo:** 11:54:28, el servidor registra 8 → 2 carbones en el cursor y 0 → 6 en el horno. El cliente solo observó la primera unidad creada en el cursor y la entrada de 6 al horno; falta `Store`. A las 11:54:58–59 el servidor registra dos depósitos de cobre (6 y 114); el cliente ve un único descenso de 120 en el cursor y confirma 120, saldo 8. Verificar cambios de cantidad sin cambio de pila en el cursor y repetir con existencias de supervivencia. La cesta sí registra 4 fresas a las 11:53:38. Sin evidencia de interacción con comedero en esta sesión MP.
- **MP, recogidas rápidas:** 11:51:43 y 11:51:48. Tras soltar 11 y 8 piedras de basalto según el servidor, el inventario vuelve a 15 en ambas tandas. El historial registra 6 y 4 recogidas, respectivamente. Coinciden con 6 y 4 `PickedUp`; las otras 5 y 4 entidades aparecen como `OutOfRange`, señal descartada en MP por `WorldObserver`. Validar con dos jugadores antes de cambiar la atribución. No contar una desaparición por sí sola como recogida local.

## Implementación posterior a la traza

- `BlockTransferPatches` observa llamadas de interacción de las entidades y comportamientos compatibles de `VSSurvivalMod`. La captura se limita al jugador local y al bloque que recibe la acción, incluida la cabeza del comedero doble. La comparación usa cantidades netas por identidad y conserva la referencia al inventario si desaparece la pila. Solo se registra lo que coincide con el cambio inverso de posesión durante la misma llamada. El log de depuración incluye `block=Tipo:dimensión:x,y,z`, `delta` y `playerChanges`.
- `ItemTrackingMonitor` sigue todos los inventarios externos abiertos y evita capturar dos veces una instancia suscrita. Excluye las cuatro vistas temporales de Comerciantes y `seraphqol-bloomery-preview`. Los cinco slots de `bloomerymenu` representan entradas reales gestionadas por `ServerInventoryExecutor.Bloomery.cs`.
- `BlockTransferTests` aplica los parches a la instalación local y prueba el reparto de una retirada, el reordenamiento interno de cajas, las 16 cargas de limonita, la separación de acciones y los descartes. `ItemActivityInventoryTrackingTests` comprueba los filtros.
- Límites: las interacciones directas que solo modifican el inventario al llegar una actualización posterior del servidor quedan sin confirmar. Una predicción local revertida por el servidor requiere verificación en MP. No se generaliza a métodos propios de otros mods ni a conversiones de volumen. La matriz inferior recoge la sesión **anterior** a la corrección.

Sesión SP del 19/12/2026, 20:34–21:11, Vintage Story 1.22.7 estable, con mods y acciones en creativo. Fuentes: `VintagestoryData/Logs/client-debug.log` (ItemActivity), `server-audit.log` (acciones), `client-main.log` y `server-main.log`. Se revisaron también `assets/survival/blocktypes` y las clases de `VSSurvivalMod.dll` instaladas. Los horarios son locales. La revisión estática identifica rutas que probar; solo la columna de evidencia indica lo observado.

## Incidencias reproducibles a partir de la traza

| Hora | Evidencia | Diagnóstico |
|---|---|---|
| 20:41:39–41 | Se conecta `bloomerymenu` con cinco slots. Salen 9 `xskills:everlastingcharcoal`; la auditoría dice `into black hole slot`. No hay delta del menú. | Destino indeterminado. Repetir el Shift+clic en supervivencia y comprobar el contenido real del horno. La línea sola no demuestra pérdida ni depósito. |
| 20:42:57–20:43:12 | `hotbar[5]`: 51 limonitas → 0 en 16 cambios (7×1 + 8×5 + 4). `hotbar[2]`: combustible 128 → 125 en tres cambios. Sin extremo externo ni `commit`. `expired` pasa de 63 a 79 y luego a 82. | Omisión del historial en la carga directa reportada del bajo horno. La suma local cuadra. La auditoría no identifica el destino de cada unidad. |
| 20:44:29–38 y 20:49:29 | Entran 128 de centeno desde creativo; salen 1 a las 20:44:32 y la observación caduca. Al romper un comedero grande el servidor informa de 1 `rot`. Nunca se conecta un inventario `trough`. | Compatible con el problema reportado. Falta evidencia que vincule ese grano al comedero. No se puede atribuir la podredumbre a ese depósito. |
| 20:49:43–20:50:08 | El servidor registra `Took` y `Put` de leña en `Ground storage`. El cliente registra, entre otros, ocho salidas de 8 (64 → 0), sin `Store` ni `Retrieve`. También se crean 16 y 32 de leña en creativo. | Omisión confirmada en almacenamiento sobre el suelo. Separar las creaciones y las operaciones sin variación de posesión al comparar cantidades. |
| 21:03:02–08 | Cofre, 1 `lava-still-7`: la auditoría coincide con `Store`, `Retrieve`, `Store`, `Retrieve` (secuencias 524–527). | Control positivo de intercambio con interfaz, incluida la mochila. |
| 21:04:04–06 | El servidor registra un clic desde el cursor a `comerciantessell[1]` con 19 esmeraldas. El historial genera `Store` 534 y `Retrieve` 535 al devolverlas. | Falso positivo confirmado. El menú temporal de venta se acepta como almacén. El movimiento tampoco acredita una venta. |

**Causa en la versión analizada:** `Client/ItemTrackingMonitor.cs` elegía el primer inventario externo admisible de `OpenedInventories`. Una interacción directa puede modificar el bloque sin abrir ese inventario. `IsExternalContainerInventory` dejaba pasar `comerciantessell`. El menú de la calculadora y el inventario real del horno son distintos: `BloomeryService` abre el menú y `BloomeryVanillaPatches.PrefixTryAdd` transfiere al inventario de `BloomeryBlockAccess` cuando interviene la calculadora. `TryAdd` incluso puede responder `true` sin mover unidades (`comb == null`).

## Matriz de cobertura y pruebas pendientes

| Familia y ejemplos de la instalación | Ruta que comprobar | Evidencia de la sesión |
|---|---|---|
| `GenericTypedContainer` y `LabeledChest`: cofres, etiquetados, baúles, cestas fijas, vasijas normales y decoradas | Interfaz, cursor, Shift+clic, cierre inmediato y cambio entre dos inventarios. Comprobar identidad del bloque: varias familias usan `chest`. | Cofre verificado en el control; `basket` conectado. Variantes pendientes. |
| `Crate`: caja abierta, cerrada, etiquetada y de distintas maderas | Probar depósito y retirada permitidos en cada estado, parcial, llena y vacía. La caja moderna usa `game:crate` con atributo `lidState: "closed"`. Cambiar la tapa o la etiqueta debe ser silencioso. Separar `legacy/woodencrate`. | Sin traza de caja. Una entrada en `ContainerWhitelistPolicy` solo afecta a Store Nearby. |
| `Trough`: pequeño y grande | Probar grano y ración múltiple desde ambos extremos. En `trough-large.json` solo `*-head-*` declara `Trough`; resolver la cabeza una vez. Excluir consumo animal y deterioro. | Indicios, falta confirmar el destino. |
| `Bloomery` | Carga manual de mineral y combustible con calculadora activa e inactiva; menú por separado. Probar capacidad restante, mezcla, rechazo y horno encendido. | Faltan los eventos de carga directa. |
| `GroundStorage`, pilas de leña, carbón, turba, lingotes, placas y tablas | Crear pila, cambiar de altura, retirar la última unidad y destruirla. Capturar antes de que desaparezca el bloque. | Omisión confirmada para leña sobre el suelo. |
| Estantes, librerías, vitrinas, armarios con `Display`, soportes de herramientas, moldes, pergaminos y astas, maniquíes | Colocar, intercambiar y retirar; comprobar también inventarios en comportamientos del bloque. | Pendiente. |
| Barril, hoguera, estufa, horno de pan, fragua, horno de pozo, cementación, molino, pulverizador, prensa, yunque en montaje | Probar interfaz y carga directa por separado. Excluir cocción, transformación, combustión y producción automática. | Pendiente. |
| Tolvas, conductos y tornillo de Arquímedes (`ItemFlow`) | Distinguir transferencia manual de transporte entre bloques. | Pendiente. |
| Cubos, calderas, condensadores, vasijas de alimento, ollas, platos, queso y recipientes portátiles | Distinguir transferencia de stacks de cambios de contenido, volumen, porciones o atributos. No contar litros como ítems. | Pendiente de validar semántica. |
| Nidos, cestas y trampas, macetas, resonador, mesa de juego, cultivo muerto y bloques especiales de creativo | Revisar entrega o retirada manual frente a colocación, captura, cosecha o generación automática. | Pendiente de clasificar por operación. |
| Entidades y mods: `harvestableContents`, AutoLoot, comercio, BetterCrates y menús virtuales | Separar inventario real, vista previa y confirmación del servidor. Evitar duplicar el paquete de AutoLoot. | 12 conexiones a `harvestableContents`, 20 registros `loot:`. [Acceso al cadáver](autoloot-inaccessible-corpse.md) cerrado el 20/12/2026. Comercio mal clasificado. |

## Criterios para la corrección

1. Priorizar bajo horno, comederos, cajas y suelo. Observar la acción del jugador sobre el bloque y contrastar el cambio efectivo del destino con la variación inversa de posesión. Registrar dimensión, posición del bloque propietario, operación, identidad y cantidades antes/después. No recorrer todos los bloques cercanos.
2. Unificar señales de bloque, interfaz y confirmación de servidor en el resolver existente. Una transferencia parcial de 3 sobre 5 solicitadas produce un solo evento de 3. Sin evidencia suficiente, conservar el cambio de posesión y registrar el motivo de descarte en depuración. Evitar inferencias basadas únicamente en el bloque apuntado.
3. Excluir vistas de venta y simulación de la ruta de almacenamiento. Repetir con dos interfaces abiertas, cancelar una oferta y verificar que no genera depósito, retirada ni venta. Mantener el comercio confirmado para la fase 9.
4. Validar en supervivencia SP y MP con otro jugador usando el mismo contenedor. Contrastar movimientos aceptados, rechazados, repetidos y diferidos con el historial y el overlay. Verificar que abrir, cerrar, cambiar tapa, consumir automáticamente o sincronizar no genere eventos.

## Otros hallazgos

- Los 55 candidatos `OutOfRange` tienen un `commit` por ID, sin ID de entidad repetido entre las recogidas. Es un control favorable de la corrección anterior; no verifica por sí solo todas las cantidades.
- Última muestra (21:10:47): `pending=0`, `peak=16`, `expired=368`, `overflow=0`, `duplicate=0`, `consumerErrors=0`. Las caducidades incluyen acciones sin transferencia verificable. `journal=50` corresponde a la retención, no al total de eventos (556 registros en la traza).
- Los logs principales informan de `es-419.json` inválido tras `abilitydesc-signaturegarb` (línea 718), etiquetas `<i>` y `<strong>` mal anidadas y canal `seraphsettinglib` desconocido por el servidor. Revisar el recurso de idioma y el registro del canal por lado. Sin relación causal demostrada con los depósitos.
