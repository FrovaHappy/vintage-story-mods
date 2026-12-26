# Task: Revisión de cambios, deshacer y rehacer

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · beta 1.7.0 · P2 · pendiente de verificación en juego.
- **Archivos clave:** `modules/setting/src/Core/SettingManager.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`, `modules/setting/src/UI/Editors/`.
- **Depende de:** [estado del borrador](settings-state.md) y [editor JSON](../settings-json-tree-editor.md) para el historial interno.

## Objetivo y alcance

Revisar opcionalmente los cambios antes de guardar y revertir acciones durante la sesión de edición.

## Decisiones

- **Revisar cambios** agrupa por sección y muestra valor inicial → propuesto. Desglosar altas, bajas y ediciones JSON por ruta. Permitir volver a la fila o revertir un ajuste. Conservar el guardado directo.
- Registrar acciones completas, incluidos sus efectos derivados. Agrupar escritura continua al confirmar el campo; tratar el restablecimiento de sección y la aplicación de una rama como acciones individuales.
- Proporcionar botones y `Ctrl+Z` / `Ctrl+Y`. El campo de texto activo tiene precedencia. El editor secundario conserva su propio historial: cancelar lo descarta, aplicar genera una acción en el borrador principal.
- Limitar historial por acciones y memoria. Una nueva edición limpia la rama de rehacer. Reiniciar al guardar con éxito, descartar o cambiar de borrador. Invalidar acciones obsoletas ante cambios externos o pérdida de permisos. Excluir operaciones ya persistidas.

## Checklist

- [x] Mostrar la revisión como árbol plegable por pestaña, subpestaña y sección, con rutas JSON bajo el ajuste y reversión por ajuste.

- [x] Corregir el cierre en 1.22.7 al mover el puntero en Revisar cambios: reutilizar los límites de los textos y excluir áreas sin padre.

- [x] Probar diferencias de listas y mapas, eliminación de ramas, edición derivada, límites, reversión individual y pérdida de permisos.
- [x] Implementar historial en el núcleo, revisión opcional y controles de teclado con aislamiento entre diálogos.
- [ ] Verificar que rehacer recupera el valor completo, que cancelar la revisión conserva el borrador y que un rechazo del servidor permite corregirlo.
- [ ] Completar la [verificación común](index.md#settings).
