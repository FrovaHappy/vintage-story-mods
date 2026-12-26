# Task: Selector de objetos y patrones

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · beta funcional · P3. Pendiente validación en juego.
- **Archivos clave:** `modules/setting/src/UI/Editors/`, `modules/setting/src/Core/SettingDescriptor.cs`, `mods/comerciantes/src/Config/ComerciantesSettingsProvider.cs`, `mods/seraph-qol/src/Common/CodePatternMatcher.cs`.
- **Depende de:** [editor en árbol](../settings-json-tree-editor.md).

## Objetivo y alcance

Elegir objetos y bloques por icono, nombre traducido o código, y comprobar qué elementos abarca un patrón antes de aplicarlo.

## Decisiones

- Reutilizar [tarjetas y grilla de Settings](../settings-card-grid.md) para distribuir campos y paginar resultados. Añadir el renderizado de objetos y la validación de patrones en esta tarea.

- El proveedor habilita el selector por ruta y declara si acepta códigos exactos o patrones. Aplicarlo a entradas de `SaturationGroups` y claves de `ItemValueOverrides` compatibles con sus reglas. Mantener ocultos los ajustes internos de Seraph QoL.
- Mostrar cuadrícula con iconos, selector **Todos / Objetos / Bloques**, búsqueda y detalle del elemento seleccionado. **Usar objeto en mano** copia el código si es admisible. Conservar la entrada manual y los códigos ausentes del catálogo local.
- Para campos con comodines, reutilizar la semántica del proveedor. Mostrar recuento y ejemplos paginados sobre el catálogo local, indicando el alcance de la vista previa. Preservar el patrón al aplicar, sin expandirlo a una lista fija.
- Separar el catálogo del juego de la búsqueda y validación puras. Limitar las miniaturas a elementos visibles y liberar recursos al cerrar. Confirmar en el editor local; mantener la validación autoritativa del servidor.

## Checklist

- [x] Probar catálogos simulados, dominios de mods, duplicados, mano vacía, códigos desconocidos, comodines admitidos y campos de coincidencia exacta.
- [x] Implementar selector, adaptación del catálogo y vista previa con el validador compartido con Comerciantes. La grilla local muestra 15 elementos por página. Elegir una muestra en la vista previa conserva el patrón.
- [ ] Verificar navegación con teclado, catálogos grandes, cancelación, solo lectura y persistencia del código elegido.
- [ ] Completar la [verificación común](index.md#settings).
