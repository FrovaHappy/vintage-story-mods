# Task: Importación y exportación de ajustes

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · beta funcional · P3. Pendiente validación en juego.
- **Archivos clave:** `modules/setting/src/Core/{SettingManager,SettingsStorage,SettingContracts}.cs`, `modules/setting/src/Runtime/SettingModuleRuntime.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`.
- **Depende de:** [revisión e historial](settings-history.md) y [estado y ámbito](settings-state.md).

## Objetivo y alcance

Compartir ajustes por mod y autoridad mediante JSON y revisar su efecto antes de aplicarlos.

## Decisiones

- Retirar la biblioteca de perfiles y los preajustes de Settings. Conservar el formato JSON y dejar intactos los archivos locales anteriores.
- Separar preferencias de cliente y reglas de servidor. Exportar únicamente ajustes visibles y autorizados del ámbito elegido. Excluir campos internos, favoritos, identificadores del mundo y datos de otros mods.
- Usar un documento versionado con identificador del mod, versión del esquema, autoridad y valores. Comprobar tamaño, profundidad, duplicados, tipos, permisos y compatibilidad antes de importar. Rechazar archivos incompatibles con un diagnóstico por clave. Conservar los valores omitidos.
- Preparar el conjunto en una copia, ejecutar normalización y mostrar diferencias. Ante un error, conservar intacto el borrador. Aplicar el perfil válido como una acción reversible. Persistir los ajustes mediante **Guardar** y respetar la autoridad del servidor.

## Checklist

- [x] Mostrar en el selector la versión de Settings y el mod anfitrión del cliente.

- [x] Probar exportación e importación equivalentes, perfiles parciales, documentos inválidos, versiones incompatibles, campos ocultos y permisos.
- [x] Ofrecer solo importación y exportación por portapapeles, revisión y aplicación conjunta al borrador.
- [x] Probar que preparar el perfil no modifica el borrador, deshacer restaura las ediciones anteriores y se rechazan claves de otra autoridad.
- [ ] Verificar en juego la cancelación y cambios de permisos durante la revisión en MP.
- [ ] Completar la [verificación común](index.md#settings).
