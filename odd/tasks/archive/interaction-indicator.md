# Task: Indicador de interacción

- **Origen:** SeraphQoL · cuchillo y engranaje temporal
- **Estado:** `completed` · aceptado y archivado el 2026-12-20.
- **Archivos clave:** `mods/seraph-qol/src/Visuals/InteractionIndicator*.cs`, `tests/SeraphQoL.Tests/Visuals/InteractionIndicatorTests.cs`

## Objetivo y alcance

Anticipar la acción del cuchillo al apuntar a un cadáver aprovechable. Mostrar el SVG monocromático Knife Blood Fill de Remix Design y «Cosechar» sobre el torso animado. En modelos sin torso identificable usar el centro superior de la caja del cadáver. El engranaje temporal tiene prioridad: advertir del daño y consumo antes de actuar. Observar el uso local en SP/MP sin parches, mensajes de red ni dependencia de AutoLoot.

Barra horizontal bajo el texto durante el uso. Tipografía del HUD con sombra, sin fondo ni marco. Ocultar el progreso al cancelar y desvanecerlo al alcanzar la duración prevista. El tiempo estimado no confirma un resultado del servidor.

## Checklist

- [x] Proyectar las esquinas del torso y la grupa, centrar la fila sobre el borde superior proyectado y reservar espacio para la ayuda vanilla.
- [x] Reservar un espacio fijo bajo la mira para el engranaje con o sin objetivo. Separar el trazado del icono de los textos y su sombra.

- [x] Revisar las capturas de la cabra montés alpina y corregir el desplazamiento de la etiqueta y la diagonal que cruzaba el aviso.

- [x] Detectar cuchillo y engranaje equipado sin exigir objetivo, uso iniciado ni comportamiento de estabilidad cargado. Mostrar el aviso bajo la mira cuando no haya cuerpo al que anclarlo. La prueba de regresión cubre también el modo de solo avisos.

- [x] Probar prioridad, cancelación, duración y filtros del indicador.
- [x] Integrar el renderizado de cliente y los ajustes locales en cuatro idiomas.
- [x] Verificar solución, empaquetado y documentación. SVG y licencia comprobados en el ZIP. Claves de idioma verificadas en los cuatro archivos.

## Cierre

1 044 pruebas aprobadas en la solución, incluidas nueve del indicador. Compilación Release sin advertencias ni errores. La última corrección de posición y trazado se verificó mediante pruebas de geometría y compilación. Quedó sin confirmar visualmente en SP/MP desde ambos lados, a distintas distancias y escalas, al cambiar de mano u objetivo y al cancelar o completar el uso.

El aviso explica la prioridad del engranaje documentada en [AutoLoot V2](autoloot-inaccessible-corpse.md). Las demás acciones prolongadas quedan en el [roadmap](../../../roadmap.md#ideas).
