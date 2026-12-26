# Task: Editor JSON con contrato TypeScript

## Cambio de alcance vigente

- [x] Trasladar los comentarios a tooltips en ambas vistas y resaltar la declaración TypeScript al señalar una clave JSON.
- [ ] En partida: comprobar el tooltip sobre `CycleDays`, un patrón de `SaturationCaps` y su `MaxUnits`, también en modo de solo lectura y con distintas escalas de interfaz.

- [x] Sustituir la vista visual por un editor JSON único con contrato TypeScript a la derecha, generado a partir del esquema. Mostrar comentarios traducidos, rangos, opcionales, nulabilidad y colecciones. Tamaños de fuente: 16 para JSON, 15 para TypeScript.
- [x] Conservar validación, resaltado, formato, borrador, permisos y confirmaciones. Retirar los controles y textos exclusivos del árbol.
- [ ] Verificar pruebas, compilación y presentación en partida.
- [ ] **Seguimiento posterior:** revisar todos los contratos con personas no técnicas; simplificar términos, explicar unidades y consecuencias, y aportar ejemplos de valores válidos.

El alcance anterior relativo al árbol queda sustituido por esta sección.

- **Origen:** `modules/setting`, Comerciantes y Seraph QoL · opción D.
- **Estado:** `beta` · implementado para los cinco ajustes de Comerciantes. Pendiente validación en partida y capturas.
- **Archivos clave:** `modules/setting/src/Core/{SettingDescriptor,SettingManager,SettingPrimitives}.cs`, `modules/setting/src/Runtime/{SettingProviderBridge,RemoteProviderAdapter,SettingModuleRuntime,SettingsPackets}.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`, `modules/ui/src/`, `mods/comerciantes/src/Config/ComerciantesSettingsProvider.cs`, `mods/seraph-qol/src/Config/SeraphQoLSettingsProvider.cs`.
- **Referencias:** `odd/shared-settings-library.md`, `AGENT.md`.

## Objetivo y alcance

Editar un ajuste complejo desde Configuración mediante un árbol desplegable con controles tipados. El mismo diálogo ofrece una pestaña JSON editable para usuarios avanzados. Ambas vistas trabajan sobre una única copia local del valor seleccionado. Mantener el estilo vanilla, la navegación de SystemUI y el flujo de guardado de Settings.

La primera entrega cubre los cinco ajustes complejos visibles de Comerciantes. El componente vive en `modules/setting` y puede utilizarse desde cualquier proveedor. Seraph QoL conserva la visibilidad de sus ajustes y sirve para verificar la convivencia entre proveedores. Quedan fuera la edición del archivo completo, perfiles, importación desde disco, exposición automática de campos ocultos y cambios de formato de persistencia o paquetes.

## Recorrido del jugador

1. En la fila del ajuste, mostrar un resumen localizado («3 niveles», «12 entradas», «Sin entradas») y **Editar**. En solo lectura, ofrecer **Ver** e indicar el motivo. Respetar la activación de la sección.
2. Abrir el editor con el valor actual del borrador, incluso si ya se modificó. Mostrar mod, nombre del ajuste y ámbito. Iniciar en **Visual** con la raíz abierta. Mantener visibles las acciones **Cancelar** y **Aplicar**.
3. Expandir ramas con contador de elementos. Mostrar etiqueta, ayuda y control en cada hoja. Mantener foco, desplazamiento y ramas expandidas al modificar otra fila. Para niveles profundos, limitar la sangría y mostrar la ruta completa de la selección.
4. En **JSON**, editar texto multilínea formateado. Al cambiar de vista, transferir los cambios válidos sin perder precisión, tipos ni orden de listas. Con errores, conservar el texto o campo incompleto, indicar el problema y permitir corregir o descartar el cambio local. Nunca sustituir la entrada inválida por valores predeterminados.
5. Mostrar errores junto al campo y un resumen que lleve al primer error, abriendo sus ramas. En texto, indicar línea y columna para errores de sintaxis. Si el proveedor solo identifica un error del conjunto, mostrarlo en la raíz.
6. **Aplicar** valida el ajuste completo y actualiza el borrador principal con `SettingsDraft.SetValue`. Si falla, mantener abierto el editor. **Cancelar**, Escape o cerrar descartan solo la sesión local, previa confirmación si hay cambios. Al volver, restaurar fila, foco y desplazamiento del diálogo principal.
7. **Guardar** en Configuración ejecuta `SaveDraftAndSync`. Ninguna acción del editor secundario escribe en disco ni envía cambios al servidor.

## Diseño técnico

### Esquema y sesión

- Añadir a `SettingDescriptor` un esquema de edición opcional, declarativo y serializable. Definir en `Core/` los tipos de nodo, claves de traducción, campos fijos, tipo de elemento, restricciones, nulabilidad y plantilla para altas. El esquema debe permitir crear la primera entrada de una colección vacía.
- Declarar las propiedades en cada proveedor sin reflexión. Mantener las reglas de negocio en el dominio del mod y reutilizar sus validadores para el diagnóstico y el codec. El núcleo desconoce los nombres de los ajustes de cada mod.
- Transportar el esquema opcional mediante `SettingProviderBridge` y `RemoteProviderAdapter`. Conservar la normalización remota del proveedor dueño del ajuste. Si faltan metadatos o son incompatibles, ofrecer una vista de consulta segura. Verificar la elección del host y actualizar la versión de implementación compartida al publicar la capacidad.
- Mantener en `Core/` una sesión independiente del motor con copia profunda del valor inicial, candidato, entrada incompleta y errores por ruta. Diferenciar segmentos de propiedad e índices; soportar claves con puntos, barras y corchetes. Usar identificadores estables para conservar la selección al renombrar o eliminar entradas.
- Separar presentación en `modules/setting/src/UI/Editors/`. Componer con `modules/ui`; alojar allí los controles genéricos reutilizables. Construir filas de ramas abiertas al cambiar el estado, evitar trabajo por fotograma y liberar recursos y callbacks al cerrar.

### Controles y operaciones

| Nodo | Interacción |
| --- | --- |
| Booleano, entero, decimal, texto o elección | Casilla, entrada numérica, texto o selector según el esquema. Mostrar límites y unidades cuando proceda. |
| Objeto fijo | Expandir sus campos declarados. Conservar nombres y tipos. |
| Lista fija | Editar posiciones etiquetadas, con longitud invariable. |
| Lista variable | Agregar y quitar elementos; reordenar si el orden tiene significado. |
| Diccionario | Agregar, renombrar y eliminar claves con valores escalares o ramas. Validar claves antes de sustituir entradas. |
| Campo opcional | Activar o quitar el valor explícito. Distinguir ausencia, `null` y cero según el contrato. |

### Integración de Comerciantes

| Ajuste | Comportamiento verificable |
| --- | --- |
| `Prosperity` | Mostrar `Levels`, `Capital` y `Capacity` agrupados visualmente por nivel, conservando los tres arrays originales. Impedir altas y bajas. Exigir tres umbrales estrictamente crecientes, multiplicadores no decrecientes y `RequiredFamilies <= MaxPerCycle`. |
| `Requests` | Mostrar días, proporciones, unidades y fondos con sus rangos. Permitir `OrderDays = 0` y rechazar `EventDays = 0`. |
| `SaturationGroups` | Editar un mapa de listas de texto con altas y bajas en ambos niveles y validación del registro de grupos. |
| `SaturationCaps` | Editar límites opcionales por clave. Exigir al menos un límite definido; aceptar `MaxUnits = 0` y rechazar `MaxUnits = 21`. |
| `ItemValueOverrides` | Editar un mapa de precios entre 0 y 1 000 000. Crear la primera entrada desde `{}` y permitir volver a `{}`. |

El proveedor declara la agrupación visual por nivel y la correspondencia con las rutas originales. Verificar las reglas con `mods/comerciantes/src/Economy/{TraderProsperity,MarketRequest,SaturationCapRegistry,SaturationGroupRegistry}.cs` y los codecs del proveedor.

### Validación, permisos y persistencia

- Aplicar límites explícitos de tamaño, profundidad y cantidad de nodos antes de construir la interfaz. Cubrir los límites y sus valores adyacentes con pruebas y comprobar que admiten las configuraciones reales de ambos mods.
- Rechazar JSON mal formado, duplicados, colisiones tras normalizar claves, tipos incorrectos, números no finitos y propiedades ajenas al esquema fijo. Proteger las primitivas escalares frente a objetos y arrays inesperados. Preservar las claves ajenas al ajuste en el documento principal.
- Validar estructura y reglas del proveedor antes de aplicar. Si la normalización cambia el significado del valor, mostrar el resultado y pedir confirmación. Un error deja intactos el borrador principal y los demás ajustes.
- Comprobar visibilidad, sección y permisos al abrir y al aplicar. En solo lectura permitir explorar y copiar. Impedir aplicar sobre un borrador sustituido o un valor actualizado externamente; ofrecer recargar el valor actual.
- Conservar las capas global y de mundo en un jugador y la autoridad del servidor en multijugador. El servidor vuelve a comprobar autorización, límites y validez del contenido recibido. Mantener los contratos existentes de `SettingsPackets.cs`.

## Checklist

### Corrección de la beta · capturas de Prosperity

- [x] Corregir el ajuste de líneas antes de conocer el ancho, compactar arrays cortos y conservar la edición al colorear claves, valores y signos.
- [x] Alinear pestañas, ramas y límites del árbol. Mostrar los tres niveles de Prosperity en una tabla.
- [ ] Repetir capturas en partida y comprobar cursor, selección, colores, escala y formato con `{ }`.

Cada bloque funcional sigue Red → Green → Refactor. Marcar cada punto al completarlo y dividir la implementación en entregas de hasta unas 400 líneas modificadas.

- [x] 1. **Contratos:** probar esquema opcional, colecciones vacías, compatibilidad con proveedores anteriores y transporte local/remoto en `tests/Setting.Tests/{RemoteProviderBridgeTests,SettingModuleHubTests}.cs`. Implementar descriptores y puente.
- [x] 2. **Sesión y validación:** probar copia independiente, rutas especiales, operaciones de colección, entradas inválidas, límites, cambios de vista y cancelación en `tests/Setting.Tests/`. Implementar el modelo puro y los diagnósticos.
- [x] 3. **Proveedor:** añadir pruebas de los cinco casos de la tabla en `tests/Comerciantes.Tests/`, incluida la ida y vuelta visual → JSON → visual. Declarar esquemas y reutilizar las reglas del mod.
- [x] 4. **Interfaz:** integrar resumen, árbol, texto, errores, foco y cierre en SystemUI. La prueba de renderizado se registra en el punto 7.
- [ ] 5. **Persistencia y permisos:** cubrir aplicar sin guardar, cancelar con cambios previos, guardar y reabrir, ámbito de mundo, actualización externa, administrador y cliente sin permisos en `tests/Setting.Tests/Engine/`. Verificar que Seraph QoL conserva sus campos ocultos con ambos órdenes de elección del host.
- [x] 6. **Localización:** probar y añadir textos comunes en `modules/setting/assets/seraphsettinglib/lang/` y etiquetas del proveedor en los recursos de Comerciantes para `en`, `es-es`, `es-419` y `ru`. Retirar claves sin uso.
- [ ] 7. **Prueba en juego:** verificar escalas de interfaz, traducciones largas, teclado, desplazamiento, colecciones grandes, corrección de errores y apertura/cierre repetidos en un jugador y multijugador.
- [ ] 8. **Entrega:** actualizar `publisher/description.html`, `publisher/metadata.md`, capturas y `changelogs/unreleased.md` según el impacto en cada mod y el módulo. Revisar código muerto, compatibilidad y recomendación de versión.
- [x] 9. **Verificación final:** `dotnet test VintageStoryMods.sln --no-restore -m:1` (1341 pruebas correctas) y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` (0 errores, 0 advertencias).

Se verificaron los cinco esquemas locales y remotos, la cancelación sobre un borrador pendiente, el guardado y la reapertura, y el rechazo de cambios sin permisos o de tipos incorrectos en servidor. Quedan por comprobar en partida los cambios externos con el editor abierto, la convivencia con QoL en ambos órdenes de carga, el punto 7 y las capturas. Documentación y changelogs actualizados. Settings 1.6.0; se recomienda versión menor para los mods que lo integran.
