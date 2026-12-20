# Task: Sincronización en caliente de ajustes en SP y MP

- **Origen:** SeraphSettingLib, SeraphQoL y TradersOverhaul · P0 · 2026-12-20.
- **Estado:** `completed` · entrega aceptada y archivada el 2026-12-20.

## Cierre y verificación final

- **SP, 16:32:** las revisiones 4 → 5 → 6 confirmaron mochilas y fauna. Cliente y servidor pasaron de 28 a 22 ranuras. Se actualizaron 397 tipos de entidad.
- **MP dedicado, 17:46–17:49:** nueve guardados de SeraphQoL, revisiones 1 → 10. Cada `result=ok` del servidor tuvo una única confirmación del cliente con el mismo ID y revisión, `applied=True` y `status=saved`. TradersOverhaul recibió su estado inicial.
- **Apilado:** activar, restaurar vanilla, reactivar y restablecer junto a otros ajustes actualizó 16 800 objetos en ambos lados en cada cambio. Hubo tres guardados de mochilas, dos de fauna y uno conjunto de 28 ajustes de fauna, apilado, mochilas y botín. Sin rechazos. La optimización de cinco recorridos redundantes del cliente queda en [BR-003](../../../track-isuess.md#br-003--evitar-recalcular-el-apilado-del-cliente-cuando-cambia-otro-módulo).
- **Pruebas finales:** 1 028 aprobadas (58 de ajustes, 677 de SeraphQoL, 258 de comercio y 35 auxiliares). Release de ambos ZIP sin advertencias ni errores.

### Contrato de aplicación por módulo · 2026-12-20

- [x] El proveedor prepara los módulos afectados. Cada módulo evalúa sus datos, aplica sus correcciones y proporciona una restauración. Las operaciones irreversibles como soltar excedentes siguen después de confirmar.
- [x] Si falla la aplicación, restaurar en orden inverso incluyendo el módulo que falló. Intentar todas las restauraciones aunque una falle; bloquear escrituras si no se recupera el estado.
- [x] Comunicar claves de error localizadas por el mod, sin reglas específicas en la biblioteca. Probar rechazo, reversión, revisión y reintento.

`PreparePolicy` compone los pasos de apilado, fauna, botín y mochilas con `SettingsApplication.Combine`. La biblioteca valida permisos, esquema y revisión. Solo propaga claves `settings-error-*` del proveedor, con mensaje genérico en caso de error interno. Los cambios locales MP ya guardados son independientes. `BackpackResize` conserva los atributos iniciales y aplaza las entregas hasta la confirmación. El fallo posterior de una entrega en el mundo queda fuera de la reversión del guardado.

### MP · 17:27–17:28, 2026-12-20

Activación confirmada, revisión 1 → 2, 16 800 límites actualizados. Al reducir, `game:butterfly-dead-acmonbluefemale` (128 → 64) bloqueó cinco guardados por su límite teórico. El registro no acredita ninguna pila de más de 64.

- [x] Validar cantidades reales en inventarios de jugadores conectados, cursor y contenedores abiertos. Prueba 128 → 64: acepta 1 y 64, rechaza 65 sin modificar la pila. No se inspeccionan ni reescriben almacenes cerrados o descargados.
- [x] Compactar filas MP como SP y mantener marcadores y ayuda.
- [x] Repetir la reducción en MP. Retorno a vanilla confirmado a las 17:47:32 y 17:48:49.

### MP dedicado · 2026-12-20, 16:47–16:49

Seis rechazos `capacity`: cuatro solicitudes mixtas y dos exclusivas de apilado. Sin apilado se confirmó la revisión 1 (17 cambios de fauna, mochilas y botín). Los logs no identifican el objeto causante.

- [x] Evitar que los topes de expansión reduzcan límites de base altos, respetar límites externos mayores al activar la política y mantener el veto para reducciones reales. Registrar el primer objeto bloqueante. Reproducción sintética: base 1024 con P1nksBalanced daba 256. Falta identificar el objeto de la sesión original.
- [x] Activación confirmada en MP a las 17:27 y reducción verificada en la sesión final.

### Regresión SP · 2026-12-20, 15:59–16:09

Prueba SP de las 16:32: dos excedentes y dos entradas en barra rápida. La posible omisión de una recogida en Item Activity se conserva en [BR-001](../../../track-isuess.md).

Seguimiento 16:23: `groups=fauna,backpacks keys=16 rev=4->4 result=capacity`. El bloqueo general impidió ejecutar la protección de excedentes.

- [x] Permitir reducir mochilas junto con otros ajustes, conservar el veto independiente al reducir pilas y procesar excedentes después de confirmar la escritura. Sin destino válido, conservarlos en la mochila. Pruebas de persistencia SP/MP y extracción única con destino diferido aprobadas.
- [x] Repetir en partida con `Explorer3x` → `BiggerBackpacks2x` y `RealisticHunt`. Se confirmó el aviso de excedentes y el cambio de revisión.

El mundo pasó de revisión 2 a 4 (`Vanilla` en fauna, `Explorer3x` en mochilas). El servidor modificó 35 definiciones a las 16:05:33. Al reequipar la mochila de cuero el cliente pasó de 22 a 10 y volvió a 22 ranuras. Falta comprobar la capacidad efectiva en cada lado. La ayuda de fauna produjo dos errores de marcado.

- [x] Probar la réplica de capacidades absolutas sin multiplicar dos veces, la reanudación de una actualización fallida y el texto de ayuda.
- [x] Registrar solicitud, resultado, revisión, aplicación del cliente y tamaño del inventario en ambos lados. Correlacionar `[SeraphSettingLib:Sync]` por `id` y `[SeraphQoL:Settings]` por versión de política (revisión + 1). `mirroredBags=0` es válido si las definiciones ya coincidían.
- [x] Contrastar las ranuras antes y después en ambos lados a las 16:32.
- **Archivos clave:** `modules/setting/src/Core/{SettingManager,SettingsStorage}.cs`, `Runtime/{SettingModuleRuntime,SettingModuleHub,SettingEvents}.cs` y `UI/GuiDialogSettings.cs` dentro del módulo. Consumidores: `mods/seraph-qol/src/SeraphQoLModSystem.cs`, `mods/comerciantes/src/ComerciantesModSystem.cs`.

## Objetivo y alcance

Aplicar en partida los cambios válidos desde el editor, los atajos, las acciones administrativas y los guardados programáticos. Cada mod tiene una sola autoridad de servidor por sesión de mundo. Mantener las preferencias privadas del cliente, la herencia global de SP, los datos existentes y la elección de anfitrión por lado. El cierre de [AutoLoot](../autoloot-inaccessible-corpse.md) incluye una prueba de activación sin recargar el mundo.

## Mapa conceptual

```mermaid
flowchart TD
    UI[Editor, atajos y perfiles] --> D[Borrador y diferencias]
    D --> L[Preferencias locales]
    L --> LC[Aplicar y guardar en cliente]
    D --> S[Propuesta de servidor]
    S --> SP[SP: puente local entre lados]
    S --> MP[MP: canal de ajustes]
    SP --> Q[Cola del hilo de servidor]
    MP --> Q
    API[Acciones internas del servidor] --> Q
    Q --> V{Sesión, permisos, revisión y esquema}
    V -->|Inválido| R[Rechazo o conflicto]
    V -->|Válido| P[Preparar cambios y validar dependencias]
    P --> A[Registrar intención, verificar escritura, aplicar y confirmar]
    A -->|Fallo| B[Restaurar y verificar]
    B --> R
    A -->|Éxito| C[Publicar revisión confirmada]
    C --> T[Resultado al autor y estado a clientes]
    T --> F[Actualizar copia y refrescar interfaz]
    R --> U[Estado por ámbito y borrador]
    LC --> U
    F --> U
```

## Contratos y propiedad del estado

Implementación: `Sync/SettingsAuthority.cs` valida solicitudes y limita reenvíos; `Sync/SettingsWorkspace.Sync.cs` gestiona revisiones, cambios, recuperación y borradores; `Sync/SettingModuleRuntime.Sync.cs` conecta los transportes, los proveedores y la interfaz. Los nombres de la tabla representan responsabilidades de diseño. Cada mod prepara sus dependencias explícitamente. Las reducciones peligrosas se rechazan sin guardarlas. No hay un planificador genérico de cambios diferidos. La recuperación depende de que el almacenamiento del juego conserve la intención de escritura.

| Componente propuesto en `modules/setting/src/Sync/` | Responsabilidad |
|---|---|
| `SettingsSyncService` | Enrutar por autoridad, gestionar solicitudes pendientes y reconciliar resultados. Una instancia activa por lado y sesión. |
| `SettingsAuthority` | Serializar cambios por mundo y mod en el hilo del servidor. Mantener revisión, valores configurados, efectivos y diferidos. |
| `SettingsChangeSet` | Diferencias tipadas por clave estable, incluidas las operaciones de heredar y restablecer. Calcular el efecto final tras normalizar el conjunto completo. |
| `ISettingsTransport` | Entregar los mismos mensajes en SP y MP. El transporte proporciona la identidad del remitente. |
| `ISettingsApplier` | Preparar sin mutar, aplicar por grupo, verificar, restaurar y liberar recursos. Cada mod conoce sus servicios y sus restricciones. |
| `SettingsReplica` | Mantener la última revisión autorizada en cliente, actualizar las vistas y reconciliar borradores. |

- **SP:** el servidor integrado es dueño de la capa del mundo. Registrar un enlace explícito cliente-servidor por sesión en el puente, compatible con copias embebidas de la biblioteca. Intercambiar mensajes inmutables y encolarlos en el hilo de destino. El cliente conserva sus preferencias; el servidor fusiona las operaciones del mundo con la capa vigente, sin permitir que un guardado parcial borre claves ajenas. Promover a global e iniciar otro mundo conservan el alcance original.
- **MP:** reutilizar `seraphsettinglib` y negociar versión de protocolo, esquema por proveedor y capacidades en el arranque. Obtener estado y permisos antes de habilitar la edición de servidor. Si no hay soporte compatible, mostrar el motivo y dejar esas opciones en solo lectura. Mantener las funciones locales.
- **Ambos:** ningún consumidor relee un workspace antiguo durante la confirmación. Recibe una copia inmutable de los valores efectivos y las claves realmente modificadas. Los eventos posteriores solo notifican; el resultado de aplicación lo devuelve el proveedor antes de confirmar. Cancelar suscripciones, solicitudes y cachés al abandonar el mundo.

## Protocolo de guardado

1. Capturar la revisión sobre la que empezó el borrador y los valores enviados. Separar preferencias locales y política. Mostrar ambos resultados si uno falla. Los cambios interdependientes del servidor forman una sola operación por mod.
2. Enviar `sessionId`, `modId`, versión de esquema, `requestId`, `baseRevision` y operaciones. No aceptar privilegios aportados por el mensaje. Limitar tamaño, profundidad, cantidad de claves y frecuencia. Rechazar claves desconocidas, duplicadas o de otro ámbito.
3. Validar sesión y permisos actuales al ejecutar. En MP exigir `controlserver` para el editor. Deduplicar por sesión, autor, mod e identificador, cotejando contenido antes de validar la revisión. Conservar resultados en una caché acotada. Una repetición devuelve el resultado previo sin repetir efectos. Si caducó, reconciliar antes de reintentar.
4. Exigir la revisión vigente. Ante conflicto, devolver el estado actual y comparar base, borrador y servidor. Conservar las ediciones independientes; pedir resolución para claves incompatibles. Revalidar el conjunto antes de reenviar. Si el cambio normalizado es vacío, confirmar sin incrementar revisión ni ejecutar servicios.
5. Preparar solo los grupos afectados en orden de dependencia. Rechazar ciclos, combinaciones inválidas y operaciones sin recuperación segura. Mantener la última configuración válida mientras se prepara. Revalidar la revisión y los recursos al volver al hilo del mundo.
6. Registrar intención y estado anterior recuperable antes de mutar. Aplicar y comprobar en una sección serializada. Persistir valores, revisión y diferidos como una unidad lógica con identificador de operación. Publicar una vez al terminar. Si falla, revertir en orden inverso y verificar. Si la restauración falla, bloquear escrituras del grupo, informar del fallo y reconciliar desde el último estado comprobado. Al cargar, resolver operaciones incompletas antes de aceptar escrituras. Probar los límites reales de persistencia del mundo; la aceptación por el almacén del juego no garantiza escritura física inmediata.
7. Devolver al autor el resultado con revisión y valores normalizados. Distribuir los cambios públicos a todas las réplicas compatibles, incluidas las escrituras internas. Respetar permisos y excluir preferencias privadas. La confirmación del servidor es independiente de la entrega a cada observador.
8. Procesar resultado y actualización en cualquier orden. Ignorar duplicados y sesiones anteriores. Solicitar copia completa al detectar un salto, reconectar o agotar el plazo de respuesta. Un plazo vencido indica resultado desconocido. Consultar la operación y el estado antes de permitir otro envío. Nunca repetir automáticamente efectos de juego.
9. Conservar los cambios hechos mientras se esperaba. Actualizar la base con lo confirmado y reemplazar únicamente los campos que el usuario no volvió a editar. Cerrar la ventana no cancela una operación enviada. Mostrar «Guardado y aplicado» cuando el servidor confirmó y la réplica local incorporó esa revisión o una posterior. Si falla el refresco local, informar «Guardado en servidor; actualización local pendiente».

## Aplicación por propiedad

Compartir metadatos con [ayuda y aplicación](../settings-guidance.md): autoridad, grupo, dependencias, momento y razón. Separar el momento de activación del coste de refresco. Una opción sin contrato de aplicación verificado queda marcada como pendiente de recarga hasta validar su manejador.

| Grupo | Contrato objetivo |
|---|---|
| AutoLoot, filtros, distancia y permisos | Nueva política desde la siguiente interacción. Una operación iniciada mantiene su revisión hasta terminar. El servidor calcula la política efectiva considerando incompatibilidades y la comunica al cliente. |
| Stacks y mochilas | Apilado comprueba inventarios de jugadores conectados, cursores y contenedores abiertos. No inspecciona inventarios descargados. Mochilas conserva los atributos para restaurarlos si falla el guardado y entrega los excedentes tras la confirmación. |
| Fauna y botín | Recalcular desde valores base sin acumular multiplicadores. Aplicar perfiles a futuras generaciones, sin regenerar cuerpos. Para trabajo por lotes indicar progreso y evitar confirmación prematura. |
| Economía | Preparar precios, grupos y límites juntos. Liquidar tiempo transcurrido con reglas anteriores una vez, preservar saldos y saturación, invalidar cotizaciones antiguas y refrescar sesiones. Verificar la revisión al confirmar una venta. |
| HUD, historial y preferencias | Aplicar en el cliente. Un cambio visual no ejecuta servicios de servidor ni incrementa la revisión de política. |
| Recarga de mundo o reinicio del juego | Guardar por separado valor deseado y efectivo. Indicar la acción exacta y comprobar la activación al cargar. Cancelar el pendiente si se vuelve al valor activo. |

SeraphQoL derivará su política de la revisión confirmada en servidor. Retirar el contador competidor del cliente. Si se mantiene un paquete específico para estado derivado, vincularlo a esa misma revisión y unir ambas partes antes de publicar. Conservar redes de acciones, inventarios y comercio independientes de la configuración.

## Checklist y aceptación

- [x] Reproducir la separación entre los dos workspaces, aplicar cambios de AutoLoot con el proveedor real y comparar política, réplica y reapertura en memoria en SP y MP.
- [x] Probar revisión, reenvío, permisos, conflictos, escrituras interrumpidas, recuperación de promoción global y bloqueo si falla la restauración.
- [x] Integrar el transporte local y dedicado, los dos proveedores y los mensajes del diálogo en cuatro idiomas.
- [x] 2026-12-20: 1.005 pruebas aprobadas (53 de ajustes, 659 de SeraphQoL, 258 de comercio y 35 de módulos auxiliares). Release sin advertencias ni errores. Vintage Story 1.22.7 dedicado en `127.0.0.1:42429`, mundo temporal con ambos ZIP: `RunGame` a las 15:15:22 y cierre mediante `/stop` con código 0. Sin clientes conectados.

- [x] Verificar la restauración de módulos en orden inverso, el bloqueo si falla la recuperación y la entrega diferida de excedentes mediante pruebas automatizadas.
- [x] Contrastar las trazas de cliente y servidor por operación y revisión. Registrar las comprobaciones finales y empaquetar ambos mods.

### Límites de la verificación

La sesión MP tuvo un jugador con cuatro ranuras. No se verificaron en juego la concurrencia de dos clientes, los fallos de escritura, el cambio de precios con la tienda abierta, la interfaz en todas las escalas ni la reapertura de inventarios con pilas grandes. Las pruebas automatizadas de reapertura usan almacenamiento en memoria. No se agotó la matriz de propiedades, migraciones, versiones mixtas ni el perfilado en ráfagas. El [acceso al cadáver tras AutoLoot](../autoloot-inaccessible-corpse.md) se sigue por separado.
