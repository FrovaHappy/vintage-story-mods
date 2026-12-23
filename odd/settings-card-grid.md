# Task: Tarjetas y selector visual compartidos

- **Origen:** Settings y Seraph Atlas
- **Estado:** `in-progress`
- **Archivos clave:** `modules/setting/src/Core/SettingDescriptor.cs`, `modules/setting/src/UI/`, `mods/seraph-atlas/src/AtlasSettings.cs`.

## Objetivo y alcance

Declarar filas de tarjeta desde cada proveedor. Mantener el diseño actual por defecto. Atlas agrupa activación y fijación, nombre e icono, color y radio. Conservar herencia, restablecimiento y permisos por campo.

El selector de texto ofrece grilla paginada, categorías, búsqueda y edición manual. Cargar el catálogo del cliente bajo demanda, también entre copias del módulo. Confirmar en el borrador. Reutilizar búsqueda y paginación en [objetos y patrones](tasks/settings-item-picker.md).

## Checklist

- [x] SA-030: Settings 1.4.1 abre una ventana hija sobre el panel visible, aísla la entrada y devuelve el foco al cerrar. Pendiente verificar Escape, rueda y foco en partida.

- [x] SA-029: separar el diálogo del panel, ajustar su altura a las filas visibles y compartir con Atlas los estilos de categorías, paginación y selección. Mantener el borrador y la posición al volver.

- [x] Probar distribución, catálogo local y remoto, búsqueda y códigos desconocidos.
- [x] Conectar el modelo a Settings y a los perfiles de Atlas.
- [x] Componer tarjeta y diálogo con SystemUI.
- [ ] Validación gráfica en partida.
- [x] Localización, documentación, pruebas y compilación. 1.250 pruebas de solución, 17 de scripts y Release limpio.
