# Iconos en línea en SystemUI

Objetivo: admitir `texto <<icon:gear>> texto` en el mismo bloque enriquecido, incluidos SVG de otros dominios y objetos o bloques registrados en el mundo. Conservar fuente, tamaño, color del texto, espacios y saltos. Las referencias ausentes deben quedar legibles. No interpretar archivos externos.

- [x] Probar el análisis de texto mixto, etiquetas incompletas, códigos y rutas.
- [x] Integrar en `UiRichTextBuilder.Text`, conservar la API fluida y usar componentes nativos en línea.
- [x] Sustituir símbolos vulnerables en Settings y comprobar la solución y Release.
- [x] Integrar navegación y confirmación en Settings, lotes y devoluciones en Comerciantes, leyenda y navegación en Atlas e indicadores de sexo en QoL. Mantener texto simple en tooltips.
- [x] Corregir la N de brújula en tendencias, la devolución y el bajo contraste del engranaje en la captura de venta.
- [ ] Comprobar en partida la alineación, el ajuste de línea, los iconos de mods y el escalado.
