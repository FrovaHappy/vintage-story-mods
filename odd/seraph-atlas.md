# Task: Seraph Atlas — mapa y minimapa

- **Origen:** `mods/seraph-atlas` · `seraphatlas`
- **Estado:** `in-progress` · implementación en curso
- **Archivos clave:** [proyecto](../mods/seraph-atlas/SeraphAtlas.csproj), `mods/seraph-atlas/src/`, `mods/seraph-atlas/assets/seraphatlas/`, [pruebas](../tests/SeraphAtlas.Tests/), [validación](../mods/seraph-atlas/docs/validation.md), [plan](../mods/seraph-atlas/docs/plan.md), [capas](../mods/seraph-atlas/docs/layers.md), [maquetas](../mods/seraph-atlas/docs/ui/README.md).

## Objetivo y alcance

Construir un render propio de cliente para mapa y minimapa con una sola cartografía activa por mundo y perfil. Priorizar la reapertura, la fluidez y el guardado incremental. Usar los chunks recibidos mediante la API vanilla. Mantener la autoridad del servidor sobre marcadores y muestras, y respetar permisos y cobertura explorada. La primera entrega incluye terreno, depósitos y marcadores.

## Integración de cliente · 22/12/2026

- [x] Usar LZ4 para mapas e importaciones nuevos; respetar bases anteriores y la copia LZ4 activa.
- [x] Integrar `Setting` y `ModDebug` por fuente, probar la opción de diagnóstico y unificar la variable de desarrollo.
- [ ] Comprobar en juego el diálogo con Atlas solo y junto a los otros proveedores.

## Cómo retomar y avanzar

1. Leer el primer punto pendiente con sus requisitos cumplidos. Revisar el código, pruebas y recursos afectados. Ejecutar bloques de hasta unas 400 líneas, con prueba fallida previa para la lógica. Marcar cada punto al verificarlo y continuar sin pedir aprobación entre bloques.
2. Separar dominio, almacenamiento, render e integración con el juego. `ModSystem` y diálogos solo coordinan. Reutilizar los módulos del repositorio por fuente. Mantener las decisiones reversibles dentro de cada componente.
3. Trabajar con datos sintéticos y copias desechables. Si falta acceso al juego, dejar la comprobación funcional abierta y continuar con los bloques independientes. Agrupar las pruebas manuales en una sesión por hito. Registrar resultados en `mods/seraph-atlas/docs/`, con versión y escenario.
4. Ante una prueba fallida, corregir y repetir. Si no se puede garantizar el aislamiento del guardado, conservar vanilla y bloquear la activación. Consultar únicamente si avanzar exige cambiar el alcance, obtener acceso o autorizar una acción sobre datos reales. El consentimiento del jugador por mundo siempre es obligatorio.

5. Al cerrar cada tarea, añadir una entrada al [registro de rendimiento y almacenamiento](../mods/seraph-atlas/docs/performance.md) y resumir el resultado frente a las expectativas.

## Checklist

**Alcance acordado el 23/12/2026:** cerrados el retorno completo, el ensayo de cierre forzado y la ronda de optimización con la evidencia disponible. Las pruebas adicionales de esos puntos se omiten por decisión de alcance. Se retira la exportación e importación manual de Atlas. Se conserva la migración desde vanilla con respaldo. Prioridad actual: multijugador local; después, interfaz.

### 0 · Preparación

- [x] Reservar el proyecto y documentar el alcance, la arquitectura, las capas, las seis maquetas vanilla y las reglas de retorno.

### 1 · Entorno de pruebas y referencia vanilla

- [x] 1.1 Crear `tests/SeraphAtlas.Tests/`, incorporarlo a `VintageStoryMods.sln` y preparar datos sintéticos de dos mundos y dos perfiles con cobertura parcial, coordenadas de borde y un registro dañado.
- [x] 1.2 Definir y probar la identidad del mapa, la conversión entre bloque, chunk y tesela y la distinción entre desconocido, imagen importada y superficie observada.
- [ ] 1.3 Preparar una ruta repetible de apertura, desplazamiento, zoom, edición, salida y reentrada. Medir vanilla en copias de mundos pequeño y muy explorado según el [protocolo](../mods/seraph-atlas/docs/plan.md#5-cómo-comprobar-la-mejora).
  - [x] Ejecutar `map-v2` con 5.273 chunks y preparar la muestra independiente de 201 chunks. Verificar la migración de ambas muestras píxel a píxel en copias.
  - [x] Ejecutar `benchmark-small` con consentimiento en juego. Cuatro pasadas completas y 301 coordenadas finales coincidentes. [Resultados](../mods/seraph-atlas/docs/performance.md).
  - [x] Cerrar la ronda de mediciones con `map-v2`, `benchmark-small` y `stress-v1`.

Coordinar la entrada directa y las mediciones con [Seraph Diagnostics](seraph-diagnostics.md). Atlas compartirá la partida de Mods con QoL y Traders; la referencia vanilla se mantendrá en otra raíz de datos.

**Cierre:** pruebas reproducibles y referencia de rendimiento registrada. Con 1.1 y 1.2 se puede avanzar en 2, 3 y 4.

### 2 · Aislar la capa de terreno

- [x] 2.1 Probar la decisión de inicio: permisos, identidad, consentimiento previo y propiedad de `chunks`. Ante rechazo, conflicto o identidad tardía, mantener vanilla para esa entrada.
- [ ] 2.2 En un entorno de prueba aislado, registrar la capa propia de cliente después del registro predeterminado y antes de construir las capas. Conservar gestor, HUD, eventos de vista y sincronización de las demás capas. Liberar recursos y suscripciones al salir.
- [ ] 2.3 Verificar en local y servidor dedicado: mapa restringido, dos perfiles, conflicto de capa, redibujado, cierre y reinicio. Comprobar que en modo Atlas la base vanilla no se abre para escritura ni se recrea y que marcadores y muestras siguen sincronizados.
  - [x] Conectar el perfil Debug MP al servidor dedicado local, validar dirección y puerto y separar la identidad de SP. Solicitar consentimiento antes de migrar.
  - [x] Verificar consentimiento, reconexión y terreno en `MP: Server + Game (All Mods)`. [Validación del 23/12/2026](../mods/seraph-atlas/docs/performance.md#2026-12-23--perfil-de-multijugador-local).

**Cierre:** un único escritor del terreno cartográfico y juego intacto. 2.3 es obligatorio para habilitar la activación de la etapa 5.

### 3 · Persistencia incremental e importación de lectura

- [ ] 3.1 Probar lectura de cartografía histórica sobre copias, verificando posiciones, orientación y cobertura. Marcar las imágenes sin materiales como tales. Rechazar formatos incompatibles y orígenes de propiedad ambigua.
- [x] 3.2 Probar un almacén por mundo y perfil con índice, versión, cobertura e integridad por registro. Confirmar juntos datos e índice, agrupar cambios por chunk y recuperar la última escritura confirmada.
- [ ] 3.3 Comparar bitmap, PNG y LZ4 con los mismos datos. Elegir el formato de menor tamaño total que preserve detalle y cumpla los tiempos de apertura y guardado de referencia. Registrar la decisión antes de fijar el formato persistente.
  - [x] Comparación local de 8665 chunks y dos entradas en juego por formato. [Resultados y elección de LZ4 para el prototipo](../mods/seraph-atlas/docs/performance.md).
  - [ ] Validar los tiempos frente a vanilla (1.3) y repetir el desplazamiento de 171 secciones antes de fijar el formato de producción.
- [x] 3.4 Simular interrupción, disco lleno, registro dañado, revisiones desordenadas y salida sin cambios. Recuperar solo lo afectado y conservar los datos pendientes hasta confirmar la escritura.
  - [x] `StoreTests`: reversión durante un lote, `SQLITE_FULL` con límite de páginas y recuperación, rechazo de revisiones antiguas, salida sin cambios y reintento final acotado. La cola reside en memoria; si el fallo persiste al cerrar, solo se garantiza la última transacción confirmada.
  - [x] Recuperar en juego un registro con suma de comprobación alterada en cada una de dos copias y verificar su integridad al reentrar. [Resultados de `stress-v1`](../mods/seraph-atlas/docs/performance.md).

**Cierre:** reabrir sin reconstruir el índice, mezclar perfiles ni reescribir registros intactos. La prueba de formatos necesita 1.3 para cerrar.

### 4 · Render propio y primera vista útil

- [ ] 4.1 Capturar solo superficie autorizada de chunks cargados. Agrupar notificaciones repetidas, copiar los datos necesarios y actualizar los bordes vecinos afectados por el relieve. Probar que mover la vista no solicita nuevos chunks.
- [ ] 4.2 Dibujar teselas desde copias inmutables. Limitar colas, descartar resultados obsoletos y priorizar centro, bordes y resto cargado. Preparar escalas reducidas sin extender la cobertura.
- [ ] 4.3 Compartir páginas de textura entre ambas vistas. Comparar 256, 512 y 1024 píxeles por lado. Actualizar rectángulos modificados y limitar memoria y subidas por fotograma. Validar el dibujo en juego con [Atlas 1](../mods/seraph-atlas/docs/ui/atlas-1-vanilla.png).
  - [x] Comprobar el límite de 128 páginas durante `stress-v1`: máximo de 127 en las cuatro rutas con 5.273 chunks, muestreo de un segundo.
- [ ] 4.4 Integrar 2 y 3. Reiniciar con caché vigente: mostrar el minimapa y abrir el mapa sin muestrear ni regenerar la primera vista. Comprobar después los cambios recibidos entre sesiones y regenerar solo diferencias.
- [x] 4.5 Revisar registros vacíos y dañados por lotes, encolar recuperación desde terreno cargado, comprobar huecos y actualizar las texturas reducidas. [Pruebas y mediciones](../mods/seraph-atlas/docs/performance.md).
- [x] 4.6 Validar en juego los dos niveles de zoom de las capturas y las reparaciones al volver a visitar la zona. [Debug SP, 21/12/2026](../mods/seraph-atlas/docs/performance.md#validación-en-juego-del-zoom-y-los-huecos): 200 % y 300 % confirmados; recuperadas las cuatro posiciones de la T.

**Cierre:** mapa y minimapa navegables sobre datos de prueba, memoria estable y cero escrituras de terreno al cambiar de vista.

### 5 · Activación voluntaria, migración y retorno

Avance en Debug SP: diálogo para mapas existentes y conversión al volver a entrar. [Procedimiento y límites](../mods/seraph-atlas/docs/validation.md#importación-en-sp-aislado). Pendiente comprobar el flujo completo dentro del juego.

- [x] 5.1 Probar transiciones con archivos temporales: rechazo, mundo nuevo, respaldo verificado, conversión parcial, activación, retorno y recuperación simulada.
  - [x] Cubrir ausencia de consentimiento, solicitud interrumpida, estados incompatibles, mundo sin mapa previo, conversión parcial con recibo incompleto y reapertura desde el respaldo fijo.
  - [x] Ensayar cancelación y retorno con archivos cerrados, origen ausente o intacto, cambios externos y respaldo perdido o dañado. Conservar Atlas archivado y bloquear su reactivación automática.
  - [x] Simular archivos interrumpidos del respaldo y de la restauración, bloquear la publicación y el archivado y verificar la recuperación al reiniciar. Eliminar solo temporales reconocidos bajo bloqueo.
- [ ] 5.2 Presentar [advertencia y consentimiento](../mods/seraph-atlas/docs/plan.md#advertencia-y-consentimiento), cobertura recuperable y espacio requerido. Con origen cerrado y estable, crear un único respaldo por mundo y perfil, comprimido si ahorra espacio. Restaurarlo en temporal y verificarlo.
- [ ] 5.3 Convertir por lotes con pausa y reanudación. Tras cerrar 2, 3 y 4, comprobar de nuevo el origen, validar cobertura y activar en una entrada segura. Retirar únicamente la copia de trabajo sustituida. Mantener fijo el respaldo.
- [x] 5.4 Implementar retorno confirmado en SP aislado. Distinguir un mundo inicialmente vacío de un respaldo perdido e impedir sobrescribir cambios externos. Cierre con pruebas automatizadas.
  - [x] Integrar `.atlasreturn` con confirmación, fecha del respaldo y ejecución en la próxima entrada de SP aislado. Conservar la solicitud ante fallo recuperable.

**Cierre:** ida y vuelta completa sobre copias con y sin mapa previo. Cada interrupción conserva una versión recuperable.

### 6 · Capas y controles de la primera entrega

- [ ] 6.1 Implementar búsqueda, centrado, zoom y panel de capas de Atlas 1 y 2. Componer mundo, depósitos y marcadores en ambas vistas. Alternar arcilla y turba por separado con opacidad común. Verificar que al ocultarlas se recupera la vista base.
  - [x] Primera barra de navegación Debug: coordenadas relativas, búsqueda entre marcadores de la capa activa, centrado y zoom. 23/12/2026: 11 pruebas nuevas, 98 de Atlas, 1.156 de solución, 18 de scripts y Release sin avisos ni errores.
  - [x] Entrada MP y SP con minimapa. Reproducido el cierre al abrir el mapa completo en copia SP: desenfoque de Cairo y dibujo fuera de la fase GUI. Dos ciclos de apertura y cierre sin errores tras corregir ambos fallos (23/12/2026).
  - [x] Apertura confirmada por el usuario tras corregir el dibujo de la barra.
  - [x] 23/12/2026: distribución de Atlas 1, sustitución de pestañas y ventana de prospección por «Capas», depósitos desplegados con opacidad compartida. Restauración de píxeles probada a las tres escalas. 111 pruebas Atlas, 1.169 de solución, 18 de scripts y Release sin avisos ni errores.
  - [x] La captura del usuario confirma que se ocultaron los laterales y que «Capas» se abre sobre el mapa. Ajustados el fondo de la cabecera y el buscador, las muestras de color, el contraste y el margen para la barra rápida. 112 pruebas Atlas, 1.170 de solución, 18 de scripts y Release sin avisos ni errores.
  - [x] SA-038: recordar visibilidad y opacidad de los chunks analizados entre partidas con los ajustes de cliente. Pruebas de reapertura SP y MP con los chunks visibles y ocultos. Pendiente comprobar la interacción en partida.
  - [ ] [Validar distribución y controles](../mods/seraph-atlas/docs/ui/README.md#atlas-1--explorar-el-mapa) en SP y MP tras los ajustes, incluidos foco, arrastre, escala, capas y minimapa. Primera copia SP: dos aperturas y cierres, prospección lateral desactivada. Segunda copia bloqueada por sesión rechazada antes de entrar. Pendiente selector de minerales de Atlas 3.
  - [x] 23/12/2026: el usuario confirmó en SP la distribución anterior. Implementada la grilla de sepia, temperatura, viento, nieve visible, roca expuesta y altitud sobre terreno conocido. Ajustados follaje, terra preta y turba. 121 pruebas Atlas, 1.179 de solución, 18 de scripts y Release sin avisos ni errores.
  - [x] 23/12/2026: retirados nieve, roca y altitud a petición del usuario. Una fila con sepia, temperatura y viento. Reutilización de 16 secciones y textura de clima de 16 × 16. [Comparación de repintado y sesión SP con Diagnostics](../mods/seraph-atlas/docs/performance.md). 1.179 pruebas de solución, incluidas 121 de Atlas, 18 de scripts y Release sin avisos ni errores.
  - [ ] Validar en SP y MP los tres iconos Cairo, apertura con M, recargas y lectura local, tonos de frutales y suelo tras volver a explorar con los depósitos activados y desactivados.
  - [x] 23/12/2026: separar la espera de alturas de los intentos de captura, mostrar el terreno desde memoria y guardar al recibir el aviso estándar del mundo y al salir. 1.183 pruebas de solución, 125 de Atlas, 18 de scripts y Release sin avisos ni errores.
  - [x] 23/12/2026: el usuario confirmó en SP que dejó de observar huecos de 1–3 s incluso a máxima velocidad.
  - [x] MP local a 60 FPS: petición y finalización del guardado a las 12:36:07 con cero pendientes.
  - [x] El usuario confirmó en MP la fluidez y la carga visual del terreno al desplazarse.
  - [ ] Comprobar aviso en SP, medir memoria entre guardados y verificar persistencia al reabrir según [validación](../mods/seraph-atlas/docs/validation.md).
- [x] 6.2 Probar selección cuadrada invisible, solapamientos y anclaje al mismo bloque al caminar, desplazar y cambiar zoom. Comparar repintado parcial y completo al editar en bordes de tesela.
  - [x] `MarkerTests` y `MarkerPaintTests`: proyección, escala de interfaz, fijados, capas ocultas y comparación de cuatro teselas en memoria. Conservar el dibujo nativo al integrar 6.3. 1.191 pruebas de solución, 133 de Atlas, 16 de `sp.test.mjs` y Release sin avisos ni errores.
- [ ] 6.3 Limitar Atlas a la presentación del diálogo vanilla. El juego controla clic, selección, solapamientos, dibujo, creación, edición, eliminación y sincronización.
  - [x] Retirar selector, comandos e historial propios. Ajustar la posición inicial de las ventanas nativas y probar los límites de pantalla con `MarkerDialogLayoutTests`.
  - [ ] Validar en SP y MP que se abre un único diálogo, con foco, arrastre, cancelación y reapertura correctos. Capturar la interfaz validada para publicación.
- [x] 6.4 Cierre provisional de marcadores (23/12/2026): B y las sugerencias del diálogo nativo cubren el alta rápida. Se aplaza el historial propio de Atlas 7. Las comprobaciones visuales y de compatibilidad pendientes pasan a 7.2.

**Cierre:** validar las maquetas en ventanas pequeñas y grandes, sin clics duplicados ni escrituras de terreno al filtrar o editar. La lógica de selección e historial puede desarrollarse desde 1.2.

### 7 · Verificación de la primera entrega

**Siguiente paso:** 7.2. Registrar por separado lo ya comprobado en SP y MP y las pruebas que requieren una nueva sesión.

- [x] 7.1 Cerrar la optimización con las [mediciones disponibles](../mods/seraph-atlas/docs/performance.md) y sus límites documentados.
- [ ] 7.2 Cerrar la matriz funcional local y multijugador de las etapas 2 a 6. Verificar que siguen funcionando el rechazo y el retorno después de reiniciar.
- [ ] 7.3 Verificar localización `en`, `es-es`, `es-419`, `ru`, configuración compartida y documentación visible para el jugador. Preparar el empaquetado de prueba de Atlas y comprobar su contenido.
- [ ] 7.4 Revisar código sin uso, actualizar `changelogs/unreleased.md` y materiales de `publisher/`, ejecutar la verificación del repositorio y recomendar versión. Dejar publicación y operaciones Git a decisión del usuario.

**Cierre:** todas las comprobaciones anteriores superadas y resultados reproducibles. Terminar aquí la primera entrega.

### 8 · Ampliaciones posteriores

- [ ] Prospección (Atlas 3): muestras exactas, selector desplazable, escala fija validada, chunks independientes y lecturas en ‰ al pasar el cursor.
  - [x] SA-033: conservar puntos y operaciones de OreMapLayer, filtrar por mineral y pintar chunks con leyenda fija. Lectura opcional de ClientStorage.Data de ProspectTogether 2.2.1, sin ocultos y con prioridad local. Red, grupos y consentimiento siguen en ProspectTogether. 1.272 pruebas de solución, 214 de Atlas, 17 de scripts y Release limpio.
  - [x] SA-034: panel opaco por encima de los puntos, relleno y borde del color de la última muestra, contornos de marcadores del mismo tono que el icono. 1.274 pruebas de solución, 216 de Atlas, 17 de scripts y Release limpio.
  - [x] SA-035: restaurar la sombra nativa y el fondo oscuro bajo el contorno de color. Casilla nativa por mineral visible; desmarcar restaura «Todo». 1.275 pruebas de solución, 217 de Atlas, 17 de scripts y Release limpio. Pendiente confirmar contraste y selección en partida.
  - [x] SA-036: retirar el disco oscuro tras revisar la captura del pico. Mantener sombra nativa y contorno fino con más luz en símbolos oscuros. 1.275 pruebas de solución, 217 de Atlas, 17 de scripts y Release limpio. Pendiente revisión visual en partida.
  - [ ] Validar en SP y MP la rueda, el filtro, los colores y la alternancia con la capa de ProspectTogether. Confirmar lectura compartida al reabrir el panel. Los puntos en «Todo» conservan el máximo vanilla en lugar de la media de la maqueta.
- [ ] Evaluar nieve estacional y roca subyacente.
- [x] Añadir ajustes de cliente para posición del diálogo, tamaño de marcadores y marcado opcional por acción, categoría, radio, coordenadas y fijación. Usar los iconos registrados y ceder cada función coincidente a More Waypoint Icons, Auto Map Markers o AltMap.
- [ ] Validar en SP y MP la creación, los duplicados, la selección y la edición con los tres mods, por separado y juntos.
- [x] SA-020: 36 perfiles con nombre, icono, color, fijación y radio. Ocho iconos propios y fondo oscuro graduable. Atajos para marcar el objetivo, colocar tres marcas y abrir el editor vanilla más cercano. Ajustes locales por mundo SP con herencia global. 1.224 pruebas de solución, incluidas 166 de Atlas, 17 de scripts y Release sin avisos ni errores.
- [x] SA-021: paginar los iconos registrados por categoría en ambos diálogos nativos, con vista previa, color HSV, paleta de sesión y contorno en caché. Conservar las operaciones vanilla y ceder la interfaz a los selectores externos. 1.233 pruebas de solución, incluidas 175 de Atlas, 17 de scripts y Release sin avisos ni errores.
- [x] SA-022: alinear colores e iconos, alternar Preajustes y Mezcla arriba, acceder a grupos en cuadrícula y editar una copia descartable. 1.235 pruebas de solución, incluidas 177 de Atlas, 17 de scripts y Release sin avisos ni errores.
- [x] SA-023: una fila de símbolos para ocho grupos, contraste blanco o negro por luminancia y 204 SVG privados en Debug. 1.242 pruebas de solución, 184 de Atlas, 17 de scripts. Release sin avisos ni errores y solo ocho SVG propios.
- [x] SA-024: integrar los 204 SVG en el proyecto. Verificar por hash los 212 iconos de Debug y Release. 1.243 pruebas de solución, 185 de Atlas, 17 de scripts. Release sin avisos ni errores.
- [x] SA-025: centrar la paginación entre dos líneas bajo las categorías. Validar las zonas de clic en ambos diálogos. 1.244 pruebas de solución, 186 de Atlas, 17 de scripts y Release sin avisos ni errores.
- [x] SA-026: conservar el centro fraccionario y la escala nativa del contorno en reposo. Ocultar seis símbolos duplicados y la gota de resina defectuosa sin cambiar los identificadores guardados. 1.246 pruebas de solución, 188 de Atlas, 17 de scripts y Release limpio. Pendiente ver el contorno en partida.
- [x] SA-027: ocultar la sombra negra desplazada del juego solo al dibujar un fondo blanco. Verificada instalación y retirada del parche en dos ciclos y restauración del alfa nativo. 1.247 pruebas de solución, 189 de Atlas, 17 de scripts y Release limpio. Pendiente validación visual en partida.
- [x] SA-028: [tarjetas y selector compartido](settings-card-grid.md) para los 36 perfiles automáticos. 1.250 pruebas de solución, 192 de Atlas, 17 de scripts y Release limpio. Pendiente validar en partida el desplazamiento, la selección, la cancelación y el guardado.
- [x] SA-029: diálogo modular compacto y dibujo compartido con el selector del mapa. 1.251 pruebas de solución, 193 de Atlas, 17 de scripts y Release limpio. Pendiente comprobar las páginas cortas y la vuelta a la tarjeta en partida.
- [x] SA-030: 48 perfiles, 7 grupos con icono y color reversibles, 12 frutales, ayuda contextual y B para marcar y editar tras sincronizar. La tecla reutiliza coincidencias del jugador dentro del radio. 1.254 pruebas de solución, 196 de Atlas, 17 de scripts y Release limpio. Pendiente probar en SP y MP la ventana superpuesta, B y la detección de ramas y hojas.
- [x] SA-031: nombres de familia estables, valores automáticos visibles en Ajustes, catálogo JSON de bloques y entidades y alta manual en la posición del jugador al pulsar B sin coincidencia. 1.263 pruebas de solución, 205 de Atlas, 17 de scripts y Release limpio. Pendiente comprobar en partida los colores, las reglas con mods externos y la creación con B en SP y MP.
- [ ] Verificar en SP y MP creación, edición, cancelación, color personalizado tras reabrir, botones visibles con escala de interfaz alta y contornos en ambas vistas. Repetir con Waypoints NextGen activo para comprobar la cesión del selector.
- [ ] Validar en SP y MP la legibilidad del fondo, el filtro de cultivos, el desembarco, la edición y los atajos con Atlas solo. Verificar la herencia de ajustes en dos mundos SP.
- [x] SA-037: rasterizar los iconos a 80 px, sustituir la sombra desplazada por un borde de 0 a 4 px y compartir escala al pasar el cursor. 1.277 pruebas de solución, 219 de Atlas y Release limpio. Pendiente comparar visualmente el cofre y la mochila en ambas vistas.
- [x] SA-039: personalizar el indicador local con símbolo clásico o flecha, tamaño, color, borde y fijación al borde del mapa. Pruebas de persistencia, proyección e instalación del parche. Pendiente verificar orientación, escala, bordes y otros jugadores en partida SP/MP.
- [x] SA-040: corregir la inversión de 180° de la flecha sin cambiar el símbolo clásico. Cuatro pruebas de rotación; pendiente confirmar los rumbos en partida.
- [x] SA-041: registrar translocadores estáticos descubiertos y unir extremos conocidos. Persistencia por identidad, interruptor y detalle al pasar el cursor. Pruebas de privacidad, corrección y lectura incompleta.
- [ ] SA-041: verificar un viaje real, reconexión, recorte en minimapa y visibilidad de la capa en SP y MP.
- [x] SA-042: reutilizar el marcador vanilla `spiral` en ambos extremos con tamaño y contorno de los marcadores. Pendiente verificar visualmente.
- [ ] Evaluar por separado las [capas ambientales](../mods/seraph-atlas/docs/layers.md#capas-ambientales-futuras).

## Perfiles de información · antes de ampliar las capas

- [ ] Completar las etapas 1–8 del [ODD de perfiles, terreno y capas](seraph-atlas-profiles-and-layers.md). Mantener allí el detalle de implementación, dependencias y pruebas de aceptación.
- [ ] Entregar por separado las ampliaciones de recursos, clima, navegación, análisis y presentación de la etapa 9.
- [ ] Después de la primera versión, seguir el [roadmap de perfiles y colaboración](seraph-atlas-profiles-and-layers.md#roadmap-posterior-a-la-primera-versión): perfiles con nombre tras renovar Settings, restricciones del servidor, marcadores y prospección compartidos y sincronización de dos perfiles.

## Verificación por etapa

Probar la lógica con pruebas automatizadas. Validar el render y los controles del juego mediante compilación y prueba funcional. Incluir localización y documentación al introducir cada función visible. Tras la última edición ejecutar:

```powershell
dotnet test VintageStoryMods.sln --no-restore -m:1
pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly
```

Comprobar que se ejecutan las pruebas de Atlas desde 1.1. Mientras Atlas esté fuera del empaquetado, verificar también su proyecto directamente. La compilación por sí sola no cierra pruebas funcionales.
- [x] SA-032: retirados los tres perfiles numerados y sus teclas. Viajes conserva balsa y velero; B y las sugerencias nativas siguen disponibles. 1.264 pruebas de solución, 206 de Atlas, 17 de scripts y Release limpio. Pendiente verificación visual en partida.
