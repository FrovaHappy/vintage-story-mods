# Task: Búsqueda y filtros rápidos

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · planificación · P1.
- **Archivos clave:** `modules/setting/src/UI/GuiDialogSettings.cs`, `modules/setting/src/Core/{SettingRegistry,SettingManager}.cs`, `modules/setting/src/Runtime/SettingLocalization.cs`.

## Objetivo y alcance

Encontrar ajustes desde la selección de mods o dentro del mod abierto. Combinar texto y filtros sin perder ediciones ni posición.

## Decisiones

- Indexar los descriptores visibles por nombre traducido, ayuda, categoría, identificador y `JsonKey`. Ignorar mayúsculas y acentos. Actualizar el índice al cambiar idioma o proveedores.
- Buscar en todos los mods desde el inicio y dentro del mod activo durante la edición. Agrupar por mod y sección, mostrar recuento y ruta. Abrir el resultado en su fila, con foco y contexto.
- Ofrecer **Todos**, **Modificados**, **Personalizados** y **Servidor** con el [estado de cada ajuste](settings-state.md). El ODD de [preferencias](settings-preferences.md) incorpora **Favoritos**. Combinar el filtro seleccionado con el texto.
- Preservar el borrador, la navegación lateral y el desplazamiento al limpiar. Con cero coincidencias, ofrecer limpiar filtros. Mantener visibles las restricciones de edición.

## Checklist

- [ ] Probar búsqueda por traducción, acento, clave técnica y categoría; excluir campos ocultos y distinguir claves iguales de distintos mods.
- [ ] Implementar índice, buscador, navegación por teclado, resultados agrupados y filtros. Evitar reconstruir el índice por fotograma.
- [ ] Verificar que editar un resultado y quitar el filtro conserva el valor, la posición inicial y el total de cambios pendientes.
- [ ] Completar la [verificación común](index.md#settings).
