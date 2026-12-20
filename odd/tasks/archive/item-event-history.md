# Task: Item Activity V2 — historial y notificaciones de ítems

- **Origen:** `mods/seraph-qol` (`seraphqol`) · P2 · 2026-12-19.
- **Estado:** `completed` · entrega local aceptada y archivada el 2026-12-20. [Resultados SP/MP](item-activity-containers.md) · [Referencia V1](item-event-history-v1.md).
- **Entrega:** fases 0–8, resolución local en SP y MP. **Extensión futura:** fase 9, autoridad por jugador sobre [política compartida](../shared-policy-authority.md) y [estado por jugador, 6B](player-state-authority.md).
- **Ámbito:** `mods/seraph-qol/src/` y `tests/SeraphQoL.Tests/ItemActivity/`. Ver [QA visual anterior](../item-pickup-and-drop-history.md).

## Objetivo y alcance

Registrar una vez cada transferencia confirmada del jugador y avisar al instante a sus consumidores. El historial conserva el detalle disponible; el overlay agrupa y presenta las actividades a su propio ritmo. El jugador debe poder consultar el historial después de desaparecer las tarjetas o con el overlay desactivado.

Cubrir recogidas, drops, depósitos, retiradas y movimientos internos. Distinguir cambios estructurales de transferencias. Reservar comercio confirmado para la fase 9. Quedan fuera el historial entre sesiones, el seguimiento de recetas, los cambios de balance y el rediseño visual.

## Diagnóstico que motiva el reemplazo

El síntoma reportado en V1 fue la falta de notificaciones perceptibles durante recogidas masivas pese a aparecer entradas en el historial. La revisión identifica estos mecanismos; falta reproducir en juego cuánto contribuye cada uno.

| Evidencia en V1 | Riesgo | Decisión V2 |
|---|---|---|
| `ItemTrackingMonitor.Tick` drena slots y vuelve a recorrer inventarios si hay pendientes. | Trabajo repetido en ráfagas; los cambios intermedios pueden quedar agregados. | Leer el slot afectado y conservar evidencia por operación. |
| `ItemTrackingSystem.Flush` descarta observaciones sin pareja; `ItemEventReconciler` compara cantidades por ítem en todo el lote. | Una señal tardía o ajena puede invalidar otra transferencia. | Pendientes acotados entre ciclos y conservación por operación. |
| `RemoveDirectDropShadows` retiene cantidades sin vencimiento explícito. | Una salida futura puede consumirse como duplicado. | Vincular la evidencia a la acción concreta y caducarla. |
| `ResyncBaseline` reconstruye el pasado desde la posesión actual. | Una corrección silenciosa puede cambiar totales históricos. | Capturar el total comprobable al registrar cada entrada. |
| `PruneExpired` usa `ItemActivityDisplayDurationMs` y el renderer calcula edad desde el evento. | Desaparecen filas al expirar tarjetas; una tarjeta en espera puede agotar su vida útil. | Retenciones independientes y reloj desde primera presentación. |
| `WorldItemLedger` usa motivo de desaparición y proximidad. | En MP, el objeto puede haberlo recogido otra persona. | Exigir evidencia atribuible al jugador; autoridad por operación en fase 9. |

## Mapa conceptual

```mermaid
flowchart TD
    subgraph Fuentes["Fuentes locales"]
        I[InventoryObserver]
        W[WorldObserver]
        C[ContainerObserver]
        A[ActionObserver]
    end
    I --> O[ItemActivityObserver]
    W --> O
    C --> O
    A --> O
    K[ItemIdentityResolver] --> O
    O -->|Cambios de posesión| P[PossessionState]
    O -->|Observaciones normalizadas| R[ActivityResolver]
    P -->|Antes y después| R
    R -->|Transferencia comprobada| U[AuthorityRouter]
    S[Servidor · fase 9] --> G[NetworkGateway]
    G --> B[ServerActivitySource]
    B --> U
    U --> T[ActivityCommitter]
    T --> J[(ItemActivityJournal)]
    J --> E[ActivityCommitted]
    J -->|Consulta| H[HistoryService]
    E --> H
    E --> N[NotificationService]
    E --> D[ActivityDiagnostics]
    R -.->|Descartes y vencimientos| D
    H --> V[History Dialog]
    N --> Q[NotificationQueue]
    Q --> L[Overlay Renderer]
```

**Regla de dependencia:** las fuentes conocen el juego; el núcleo recibe datos inmutables; la presentación consume modelos preparados. `SeraphQoLModSystem` ensambla y desmonta la sesión. Solo `ActivityCommitter` añade entradas al journal. Ningún consumidor produce transferencias.

## Módulos y contratos

Distribución propuesta bajo `src/ItemActivity/`. Los nombres expresan responsabilidades; se pueden agrupar tipos pequeños.

| Área | Responsable | Contrato |
|---|---|---|
| `Sources/` | `InventoryObserver`, `ContainerObserver` | Suscripción por inventario e instancia. Captura inicial silenciosa; después, leer solo el slot señalado y comparar con su valor anterior. Separar posesión y contenedor externo. |
| `Sources/` | `WorldObserver`, `ActionObserver` | Conservar entidad, actor, contexto y resultado de operaciones explícitas, incluidos drops y acciones del mod. Distinguir intento, cancelación y éxito. |
| `Core/` | `ItemActivityObserver`, `ItemIdentityResolver` | Normalizar, secuenciar e identificar la sesión y los extremos. Separar variante estable de estado mutable. |
| `Core/` | `PossessionState` | Mantener cantidades por slot y totales por identidad, incluso ante cambios sin evento visible. Excluir inventarios externos y evitar contar dos vistas del mismo slot. |
| `Core/` | `ActivityResolver` | Asociar evidencia, reservar y consumir cantidades, expirar pendientes y explicar descartes. Reloj inyectable para reproducir trazas. |
| `Authority/` | `AuthorityRouter`, `ServerActivitySource` | Elegir una autoridad por tipo de acción y sesión. En fases 0–8 solo existe la ruta local. |
| `Core/`, `Storage/` | `ActivityCommitter`, `ItemActivityJournal` | Validar, deduplicar, asignar secuencia, guardar y publicar en ese orden. Capacidad circular independiente de la UI. |
| `History/` | `HistoryService` | Consultar por secuencia, filtrar, presentar una fila por transferencia visible y refrescar el diálogo abierto. |
| `Notifications/` | `NotificationService`, `NotificationQueue` | Agrupar, encolar y gestionar tiempos y animación. Entregar `NotificationView` al renderer. |
| `Diagnostics/` | `ActivityDiagnostics` | Contadores y trazas acotadas por sesión, sin dependencia del dominio en `ModDebug`. |

### Datos de dominio

| Tipo | Datos mínimos e invariantes |
|---|---|
| `ItemKey` | Clase, identificador, código y variantes estables explícitas. Excluir nombre localizado, temperatura, durabilidad, transición, contenido de mochila y atributos reescritos por la GUI. Validar variantes de mods. |
| `ItemEndpoint` | Tipo, propietario, instancia de inventario, slot o entidad según proceda. Distinguir posesión, mundo, contenedor, comercio y origen desconocido. |
| `ActivityObservation` | Sesión, secuencia de captura, fuente, instante monotónico, actor, operación si existe, extremo, identidad, cantidad, dirección y evidencia antes/después cuando exista. Copiar valores al capturar. |
| `ItemActivity` | `ActivityId`, `SessionId`, `Sequence`, instante de ocurrencia, tipo, `ItemKey`, cantidad positiva, origen, destino y autoridad. El signo se deriva de la dirección respecto al jugador. |
| `JournalEntry` | Actividad inmutable y `PossessionAfter` opcional. La secuencia expresa orden de registro. Un total desconocido se omite; cero es un valor válido. |
| `NotificationView` | Identidad visual, nombre, cantidad con signo, total opcional, color, progreso y opacidad. |

## Decisiones de funcionamiento

### 1. Captura y posesión

- Al entrar al mundo, incorporar un inventario o recuperar una desincronización explícita, inicializar en silencio el ámbito afectado. Registrar el motivo de cada lectura completa. Prohibido el escaneo periódico para descubrir actividades.
- Ante `SlotModified`, capturar el cambio antes de sobrescribir el valor cacheado. Preservar el orden de cambios observables en un mismo slot. Si la fuente solo ofrece el estado final, conservar la diferencia comprobable.
- Actualizar la posesión **una vez** desde cambios reales de slots. Una actividad confirmada por otro canal no aplica un segundo delta. Conservar las revisiones necesarias para vincular el total a la operación.
- Al abrir un cofre, sembrar su estado sin sumar contenido a la posesión. Al cerrar, procesar las capturas ya recibidas, desvincular la instancia e impedir emparejamientos con otro cofre. Creativo y catálogo del vendedor quedan excluidos.
- Si cambia la estructura de inventarios, invalidar solo el ámbito afectado. Al salir del mundo, cancelar suscripciones y vaciar estado, pendientes, deduplicación, journal y tarjetas. Rechazar callbacks de sesiones anteriores.

### 2. Resolución por operación

```text
Observada ── evidencia suficiente ────────────────► Confirmada ──► Registro único
    ├────── evidencia incompleta ──► Pendiente ────────┘
    │                                    └──► Vencida / ambigua
    └────── cambio estructural ──────────────► Ignorada
```

1. Priorizar confirmación del servidor habilitado, operación explícita completada, transferencia comprobada y, finalmente, observaciones correlacionadas. Un cambio aislado actualiza posesión sin producir una transferencia visible.
2. Usar el identificador de operación cuando exista. En su ausencia, exigir una asociación inequívoca por sesión, actor, entidad o extremos, dirección, identidad y cantidades. La proximidad temporal solo limita la búsqueda.
3. Admitir ambos órdenes de llegada y varios ciclos. Confirmar en cuanto la evidencia esté completa, sin espera global. Cada pendiente vence desde su primera captura; la llegada de más señales no prolonga el plazo.
4. Permitir división y combinación de stacks dentro de una operación. Consumir cada unidad de evidencia una sola vez y exigir igualdad de cantidades en los extremos comprobados. Aislar los conflictos; nunca equilibrar todas las operaciones de un ítem en bloque.
5. Acotar cantidad de pendientes, evidencia consumida y tiempo de retención. Al saturarse, descartar primero pendientes vencidos y luego el más antiguo con diagnóstico. Un descarte no genera actividad. Si se perdió continuidad del estado, resincronizar el ámbito afectado silenciosamente.
6. Si varias explicaciones siguen siendo posibles, abstenerse de atribuir la acción. Dos recogidas distinguibles producen dos registros. Si solo se prueba una transferencia agregada, registrar su cantidad una vez sin inventar operaciones individuales.

| Caso | Evidencia requerida | Resultado |
|---|---|---|
| Mundo → jugador | Recogida atribuible al jugador y ganancia compatible, o confirmación explícita completa. | `Pickup` |
| Jugador → mundo | Drop completado con cantidad real y destino confirmado. Asociar la salida de slot a esa acción, incluso si llega después. | `Drop` |
| Jugador ↔ cofre | Ambos extremos de la misma transferencia o confirmación autoritativa completa. | `Store` / `Retrieve` |
| Hotbar ↔ mochila ↔ equipamiento | Movimiento dentro de la posesión. | `InternalMove`, sin fila ni tarjeta. |
| Reescritura de mochila, apertura de GUI, cambio de temperatura o deterioro | Cambio estructural o mutable. | Solo actualizar estado. |
| Comercio | Resultado confirmado por servidor en fase 9. | `Trade` por transferencia de ítem; excluir previsualizaciones. |

### 3. Registro, deduplicación y totales

- Mantener un escritor por sesión. Deduplicar por identidad estable de operación y transferencia antes de asignar una nueva secuencia. Si falta ID externo, asignar identidad local al resolver la evidencia compartida. Un ID nuevo por callback no identifica duplicados.
- Separar el control de repetición de la retención de filas. Acotar la memoria con secuencias por autoridad y una ventana de reordenamiento definida en el contrato; rechazar mensajes demasiado antiguos. La expulsión o limpieza de una fila no rehabilita su operación.
- Guardar antes de emitir `ActivityCommitted(JournalEntry)`. Aislar fallos de consumidores: si falla el overlay, el registro sigue disponible y los demás consumidores reciben la actividad. Diagnosticar el fallo sin repetir la escritura.
- Capturar `PossessionAfter` únicamente si corresponde a la revisión posterior a esa transferencia. Con un lote agregado sin orden intermedio comprobable, omitir los totales inciertos. Nunca recalcular filas antiguas al cambiar la posesión.
- Mantener el historial hasta limpieza explícita, sustitución por capacidad o fin de sesión. Limpiar vacía filas y tarjetas, conserva posesión y deduplicación y establece un corte para impedir la reaparición de pendientes anteriores.

### 4. Presentación y ráfagas

- `HistoryService` lee el journal al abrir y actualiza la vista si está abierta. Una fila por actividad visible, sin fusiones. Los filtros no alteran el registro.
- `NotificationService` recibe cada entrada por evento. Agrupar solo identidad, tipo y dirección compatibles dentro de la ventana visual. Usar el último total comprobable correspondiente al grupo; nunca sumar totales. Mantener separados drop y recogida.
- Separar cola FIFO de espera y tarjetas visibles. `ItemActivityMaxVisibleEntries` limita la pantalla. `ItemActivityDisplayDurationMs` empieza al mostrar cada tarjeta por primera vez. Limitar la extensión de un grupo activo para garantizar turnos.
- Si se llena la cola, reservar un resumen con el número de actividades adicionales sin mezclar cantidades de ítems diferentes. El historial conserva su propia capacidad. Desactivar el overlay vacía su cola y mantiene el registro habilitado; reactivarlo no reproduce el pasado.
- El renderer solo dibuja. Ejemplo con capacidad de historial ≥ 100: 100 transferencias distinguibles agrupadas en 14 tarjetas y 10 plazas producen 100 filas, 10 tarjetas visibles y 4 en espera si la cola tiene espacio.

### 5. Autoridad por jugador (fase 9)

Reutilizar `SettingsService`, `NetworkGateway` y el versionado existente. Negociar capacidades por sesión y tipo de operación. Con soporte del servidor, priorizar comercio, contenedores, AutoLoot y operaciones ejecutadas por el servidor. Las observaciones locales de esos tipos mantienen posesión sin confirmar actividades en paralelo.

Validar versión, sesión, destinatario, secuencia, identidad y cantidades. Definir detección de huecos, reordenamiento, reenvío y resincronización antes de activar la ruta. Un retraso aislado no habilita una segunda autoridad. Al reconectar, establecer un nuevo límite de sesión. Sin soporte negociado se conserva la ruta local conservadora. No crear otro journal ni canal de red.

## Migración y fases de entrega

- [x] **0–2 · Contratos, identidad y registro.** Trazas de regresión, posesión incremental y registro único por sesión.
- [x] **3–4 · Fuentes y resolución.** Captura por eventos, comprobación del cursor y correlación acotada por operación.
- [x] **5–6 · Historial y notificaciones.** Historial independiente del tiempo de presentación y agrupación visual.
- [x] **7 · Sustitución.** Una ruta local activa en `SeraphQoLModSystem`, con reutilización de la clasificación de pares.
- [x] **8 · Cierre local.** Pruebas automatizadas, compilación Release y revisión de las sesiones del usuario en SP y MP dedicado local.

**Fuera del cierre:** fase 9 (6B), contrato de red y validación con dos jugadores.

## Implementación y cierre local · 2026-12-20

- `ItemTrackingMonitor` captura slots por evento y vuelve a comprobar los modificados en el siguiente ciclo. Relee el cursor cada ciclo y ante cambios externos. Revisa la estructura cada 200 ms. Si cambia el conjunto de inventarios abiertos, renueva el ámbito y conserva las suscripciones vigentes. Las lecturas completas de inventarios suscritos se limitan al alta y cambio de tamaño. `WorldObserver` exige cercanía, ausencia de otro jugador próximo y una ganancia compatible con `PickedUp` o con la excepción `OutOfRange` descrita abajo.
- `BlockTransferPatches` compara únicamente el inventario del bloque receptor al entrar y salir de una interacción directa local. `ActivityResolver.ResolveBlock` exige cantidades netas inversas por identidad dentro de la llamada. Los inventarios ya suscritos siguen la ruta de interfaz.
- `ActivityResolver` mantiene hasta 512 señales durante 1000 ms, recuerda los últimos 4096 identificadores y admite una pérdida tardía del mismo slot durante 100 ms tras un drop completado. Reutiliza la clasificación de pares de `ItemEventReconciler`; el resolver de lotes V1 queda fuera de la ruta activa. AutoLoot envía un identificador opcional en el paquete existente y distingue cada transferencia por índice. Los paquetes antiguos carecen de esa protección contra repetición.
- `ItemActivityJournal` conserva 10–200 filas (50 por defecto). `HistoryService` lee las filas sin agrupar. `NotificationService` agrupa durante 500 ms desde el último cambio, sin extender la duración visible. Admite 1–20 plazas, 128 tarjetas en espera y un resumen de exceso. `ItemActivityOverlayEnabled` permite ocultar solo las tarjetas.
- Pruebas reproducibles: `dotnet test VintageStoryMods.sln --no-restore -m:1` (977 aprobadas, 652 de SeraphQoL) y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`. `BlockTransferTests` comprueba los parches, el cursor y la conservación de cantidades. `ActivityResolverTests` y `ActivityJournalTests` cubren correlación, limpieza, límites, fallos de consumidores y la ráfaga 100/14/10.
- Resultados: 15/15 recogidas en SP, 38/38 en MP, 8 cargas de comedero y 6 carbones depositados y retirados en el bajo horno. Sin duplicados, desbordamientos ni errores de consumidores en los contadores revisados. La matriz conserva los criterios originales; las sesiones no acreditan todos los escenarios, perfiles de memoria o recogidas simultáneas con dos jugadores.

### Regresión de recogidas rápidas · SP, 2026-12-19

En `client-debug.log` a las 20:19:43 el slot pasó de 4 a 15 diamantes. De las entidades 3112–3122, cinco llegaron con `PickedUp` y seis con `OutOfRange`. A las 20:19:45 ya habían vencido seis señales sin desbordamiento. A las 20:22:33 las dos fibras (3303 y 3304) llegaron ambas con `OutOfRange`. El filtro anterior descartaba esas señales antes de resolverlas.

Excepción local al requisito de `PickedUp`: en SP y MP se admite `OutOfRange` de una entidad ya rastreada a un máximo de cuatro bloques (o el radio configurado si es menor), sin contenedor abierto. Se descarta si se observa otro jugador a cuatro bloques o dentro del radio configurado, el mayor de ambos. Solo se consume una ganancia residual exacta del mismo ítem y ámbito a menos de 350 ms, después de resolver transferencias e internos. Es una inferencia: la traza original no guarda la posición final de las entidades `OutOfRange`. Repetir en juego y contrastar `world-candidate`, `slot` y `commit` por identificador y cantidad. Ver [regresiones SP/MP](item-activity-containers.md).

## Matriz de aceptación

En cada caso comprobar cantidades, orden, filas, tarjetas y estado final. Registrar observaciones recibidas, confirmaciones, descartes por motivo, máximos de pendientes y cola, lecturas completas y latencia hasta la primera presentación. Los límites se fijan en fase 0 con trazas reales.

| ID | Escenario | Resultado exigido |
|---|---|---|
| A01 | Dos recogidas distinguibles del mismo ítem; invertir el orden de las señales y separar ciclos. | Dos filas, suma exacta, agrupación solo visual. |
| A02 | Drop + cambio de slot + recogida inmediata; repetir con drop cancelado y con señal tardía. | Una salida y una entrada si se completan; ninguna salida por cancelación. Una evidencia vencida no consume un movimiento posterior. |
| A03 | Guardar y recoger simultáneamente el mismo ítem; añadir una observación incompleta independiente. | Cada transferencia comprobable se registra una vez; la incompleta vence sin bloquear las demás. |
| A04 | Dividir y combinar stacks, cerrar y reabrir otro cofre. | Cantidades conservadas por operación, sin cruces de instancias. |
| A05 | Abrir creativo y vendedor, cambiar mochila, ropa, temperatura y durabilidad, mover entre hotbar y mochila. | Cero filas y tarjetas por cambios estructurales o internos; posesión correcta. |
| A06 | 100 transferencias identificables, 14 grupos, 10 plazas; repetir excediendo la capacidad de espera. | Resultado del ejemplo de ráfaga; al saturar, resumen y memoria acotada. Ninguna tarjeta expira esperando. |
| A07 | Expirar tarjetas, desactivar overlay, abrir historial, limpiar y recibir un duplicado. | Historial independiente; tras limpiar, sin reaparición ni alteración de la posesión. |
| A08 | Corregir posesión sin evento, llegar a cero y expulsar filas antiguas. | Totales históricos estables; distinguir cero de desconocido. |
| A09 | Cambiar de mundo y repetir aperturas de inventario; inyectar callback antiguo y fallo del overlay. | Sin suscripciones acumuladas, contaminación entre sesiones ni pérdida de registro por fallo visual. |
| A10 | Otro jugador recoge cerca; el cliente recibe solo una diferencia agregada. | Sin atribución por proximidad ni desglose ficticio. Documentar la evidencia insuficiente. |
| A11 | Reposo prolongado, señales incompletas continuas y ráfagas de grupos repetidos. | Sin barridos periódicos, límites respetados, vencimiento independiente y turnos para los grupos en espera. |
| A12 | Fase 9: comercio, AutoLoot, entrega duplicada, retraso, hueco, reconexión y servidor sin soporte. | Un registro por transferencia confirmada del jugador correcto, recuperación sin doble autoridad y modo local compatible. |

**Criterio de cierre:** A01–A11 con evidencia automatizada y comprobación en juego de los flujos aplicables para la entrega local. A12 y repetición de los casos anteriores con autoridad negociada para cerrar 6B. Una prueba sintética aprobada no sustituye la verificación en juego.
