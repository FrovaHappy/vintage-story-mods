# Task: Favoritos y modos básico y avanzado

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · beta funcional · P3. Pendiente validación en juego.
- **Archivos clave:** `modules/setting/src/Core/{SettingDescriptor,SettingsStorage}.cs`, `modules/setting/src/Runtime/{SettingProviderBridge,RemoteProviderAdapter}.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`.
- **Depende de:** [búsqueda y filtros](settings-search.md).

## Objetivo y alcance

Reducir la cantidad de opciones visibles para quien empieza y facilitar el acceso a los ajustes de uso frecuente.

## Decisiones

- Cada proveedor clasifica sus ajustes visibles en básicos o avanzados. **Básica** reúne controles habituales; **Avanzada** incluye todos los visibles. Mantener accesibles los descriptores antiguos sin clasificación. Conservar la vista completa en instalaciones existentes.
- Incorporar estrella por fila, sección de favoritos y filtro **Favoritos**. Identificar cada referencia por mod e identificador estable. Mostrar la categoría de origen y compartir el mismo borrador entre ambas presentaciones.
- Persistir modo y favoritos como preferencias locales de interfaz, separados del guardado de mundo, perfiles, inventario y red. Ignorar referencias ausentes u ocultas sin modificar los datos del mod.
- Al filtrar, indicar cuántas coincidencias o modificaciones quedan en avanzado y permitir cambiar de modo. Conservar el total de cambios y los permisos de cada opción.

## Checklist

- [x] Probar identificadores repetidos entre mods, etiquetas traducidas, proveedor ausente y serialización de preferencias.
- [x] Incorporar metadatos de nivel, selector de modo, favoritos y acceso desde los resultados de búsqueda.
- [x] Separar las estrellas y el modo del borrador. Persistir en `seraph-settings-ui.json`.
- [ ] Probar favoritos avanzados, cambio de idioma y conservación del borrador al cambiar de vista y reiniciar el juego.
- [ ] Completar la [verificación común](index.md#settings).
