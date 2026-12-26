# Task: Búsqueda y filtros rápidos

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · beta implementada, pendiente de validación en partida · P1.
- **Archivos clave:** `modules/setting/src/UI/GuiDialogSettings.cs`, `modules/setting/src/Core/{SettingRegistry,SettingManager}.cs`, `modules/setting/src/Runtime/SettingLocalization.cs`.

## Objetivo y alcance

Encontrar ajustes desde la selección de mods o dentro del mod abierto. Combinar texto y filtros sin perder ediciones ni posición.

## Decisiones

- Mostrar resultados en un desplegable sobre el panel intacto, anclado al campo. Hasta cinco filas con etiqueta y ruta juntas. El teclado, la rueda y los clics del desplegable no deben editar los controles de fondo.

- Indexar los descriptores visibles por nombre traducido, ayuda, categoría, identificador y `JsonKey`. Ignorar mayúsculas y acentos. Actualizar el índice al cambiar idioma o proveedores.
- Buscar en todos los mods desde el inicio y dentro del mod activo durante la edición. Agrupar por mod y sección, mostrar recuento y ruta. Abrir el resultado en su fila, con foco y contexto.
- Ofrecer **Todos**, **Modificados**, **Personalizados** y **Servidor** con el [estado de cada ajuste](settings-state.md). El ODD de [preferencias](settings-preferences.md) incorpora **Favoritos**. Combinar el filtro seleccionado con el texto.
- Preservar el borrador, la navegación lateral y el desplazamiento al limpiar. Con cero coincidencias, ofrecer limpiar filtros. Mantener visibles las restricciones de edición.

## Checklist

Plan: probar el índice sobre esquemas y borradores, integrar una vista de resultados paginada en el diálogo existente y volver a la fila original al limpiar. Revisar traducciones, documentación y compilación. El pulido visual de la grilla y del buscador queda para después de completar las funciones.

- [x] Probar búsqueda por traducción, acento, clave técnica y categoría; excluir campos ocultos y distinguir claves iguales de distintos mods.
- [x] Implementar índice, buscador, navegación por teclado, resultados agrupados y filtros. Evitar reconstruir el índice por fotograma.
- [ ] Verificar que editar un resultado y quitar el filtro conserva el valor, la posición inicial y el total de cambios pendientes.
- [ ] Completar la [verificación común](index.md#settings).

Prueba en partida: comprobar el campo fijo en la cabecera del inicio y de cada mod. Con un carácter se mantiene la vista original. Con dos, sin contar espacios, se abre el panel de resultados en vivo. Borrar hasta dejar uno y verificar el retorno. Seleccionar con ↑/↓ y Enter. Dentro del mod, editar dos filas y buscar una por clave con Modificados. Abrirla, cambiar su valor y limpiar filtros. Comprobar posición de ambos paneles, total y valores. En MP sin permisos verificar que las reglas de servidor sigan en solo lectura. Pendientes capturas y pulido.
