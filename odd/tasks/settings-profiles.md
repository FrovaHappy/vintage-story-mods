# Task: Perfiles, importación y exportación

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · planificación · P3.
- **Archivos clave:** `modules/setting/src/Core/{SettingManager,SettingsStorage,SettingContracts}.cs`, `modules/setting/src/Runtime/SettingModuleRuntime.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`.
- **Depende de:** [revisión e historial](settings-history.md) y [estado y ámbito](settings-state.md).

## Objetivo y alcance

Guardar conjuntos reutilizables por mod y autoridad, compartirlos mediante JSON y revisar su efecto antes de aplicarlos.

## Decisiones

- Ofrecer perfiles de proveedor de solo lectura y perfiles locales que se pueden crear, duplicar, renombrar y eliminar con confirmación. Mostrar **Personalizado** al apartarse de los valores del perfil seleccionado.
- Separar preferencias de cliente y reglas de servidor. Exportar únicamente ajustes visibles y autorizados del ámbito elegido. Excluir campos internos, favoritos, identificadores del mundo y datos de otros mods.
- Usar un documento versionado con identificador del mod, versión del esquema, autoridad y valores. Comprobar tamaño, profundidad, duplicados, tipos, permisos y compatibilidad antes de importar. Rechazar archivos incompatibles con un diagnóstico por clave. Conservar los valores omitidos.
- Preparar el conjunto en una copia, ejecutar normalización y mostrar diferencias. Ante un error, conservar intacto el borrador. Aplicar el perfil válido como una acción reversible. Persistir los ajustes mediante **Guardar** y respetar la autoridad del servidor.

## Checklist

- [ ] Probar exportación e importación equivalentes, perfiles parciales, archivos inválidos, versiones incompatibles, campos ocultos y cambios de permisos.
- [ ] Implementar catálogo local, perfiles del proveedor, intercambio JSON, revisión y aplicación conjunta al borrador.
- [ ] Verificar que cancelar o deshacer restaura las ediciones anteriores y que un perfil de cliente nunca altera reglas de servidor.
- [ ] Completar la [verificación común](index.md#settings).
