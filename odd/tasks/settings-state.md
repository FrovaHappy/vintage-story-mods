# Task: Cambios pendientes, ámbito y herencia

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `completed` · P1.
- **Archivos clave:** `modules/setting/src/Core/SettingManager.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`, `tests/Setting.Tests/Engine/`.

## Objetivo y alcance

Mostrar qué opciones cambiaron, dónde se guardan y quién puede modificarlas. Proporcionar la misma información a los [filtros](settings-search.md) y la [revisión](settings-history.md).

## Decisiones

- Separar tres datos: cambio pendiente respecto al borrador inicial, valor guardado distinto del predeterminado y origen del valor efectivo. Obtener la capa guardada del workspace, sin inferirla únicamente por igualdad de valores.
- Mostrar marca y texto accesible por fila, contadores por sección y total en el pie con **Descartar** y **Guardar (N)**. Contar cada ajuste visible una vez, incluidos cambios derivados de la normalización. El total se mantiene al filtrar.
- En un jugador, mostrar en la ayuda los valores predeterminado, global, del mundo y pendiente cuando correspondan. Distinguir **Heredar del global**, **Restablecer por defecto** y **Promover a global**. Confirmar cualquier acción que persista inmediatamente y explicar su alcance.
- En multijugador, diferenciar preferencias locales y reglas del servidor. Indicar el motivo de solo lectura y omitir acciones globales de un jugador.

## Checklist

- [x] Probar cambios revertidos, valores iguales en capas distintas, colecciones, normalización y permisos con `SettingsDraft.DirtyKeys`, `IsDirty` y `SettingsWorkspace`.
- [x] Implementar el modelo de estado y enlazar filas, navegación y pie. Recalcular tras edición, descarte, guardado o actualización del servidor.
- [x] Usar `#D9A35C` para el globo y ≈ activos. En un jugador, vincular los ajustes editables de una sección con su globo y aplicar la herencia al guardar.
- [x] Verificar en el motor que preparar y abandonar una acción conserva los cambios previos, que un guardado fallido mantiene las marcas y que un guardado confirmado actualiza la referencia.
- [x] Validar con el usuario la presentación en juego: ayuda sobre el nombre, contador junto al título y globo al borde derecho.
- [x] Completar las pruebas automatizadas, la compilación y la documentación de ambos mods. Dejar la renovación de capturas en las guías de publicación.
