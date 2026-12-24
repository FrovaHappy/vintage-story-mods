# Seraph Atlas · Interfaz de estilo vanilla

Estas seis maquetas estáticas de 1440 × 900 ilustran la interfaz propuesta. El terreno es ficticio y las lecturas son ejemplos. Las imágenes conservan su numeración original: Atlas 3 reúne la selección de mineral y la consulta de muestras.

## Atlas 1 · Explorar el mapa

![Mapa del mundo con buscador centrado, relieve e iconos con borde negro](atlas-1-vanilla.png)

El buscador admite lugares y coordenadas. El botón de ubicación, encima de «+» y «−», vuelve a centrar el mapa en el jugador. La escala y las coordenadas se leen sobre el terreno y la barra de acceso rápido del juego queda visible bajo la ventana.

En **Ctrl+Alt+O → Seraph Atlas → Cliente → Jugador**, elige el símbolo clásico o una flecha, ajusta el tamaño (50–250 %), escribe un color como `#FFCC00` y elige un borde de 0 a 4 px. El borde se adapta al contraste. «Fijar al borde del mapa» mantiene el indicador en la dirección de tu posición cuando desplazas la vista. La flecha sigue mostrando hacia dónde miras. Los demás jugadores conservan sus símbolos. Con los valores originales se usa el dibujo del juego. Atlas cede el dibujo a Alternative Map Icon Renderer, su variante Continued y Waypoints NextGen.

**En Debug:** el buscador centrado admite `X, Z` o `X, Y, Z` relativos al origen del juego; se ignora la altura. Con la capa de marcadores visible, busca por nombre entre los recibidos del servidor. Una coincidencia exacta tiene prioridad. Pulsa Intro o «Buscar» varias veces para recorrer coincidencias.

**Prueba pendiente:** abrir el mapa con M, buscar `0, 0`, volver con el pin y comprobar que + y − conservan el centro. Buscar un nombre parcial repetido, arrastrar fuera del buscador y volver al minimapa. Verificar que los controles desaparecen y que al reabrir el mapa no hay paneles laterales. Repetir con otra escala de interfaz.

## Atlas 2 · Configurar las capas

![Panel de capas con los depósitos de arcilla y turba desplegados al 40 %](atlas-2-vanilla.png)

«Capas» abre el panel sobre el botón sin desplazar el mapa. Las casillas azules indican qué capas están visibles y las flechas abren sus ajustes. «Depósitos» permite alternar arcilla y turba por separado. Ambas comparten la opacidad, ajustada al **40 %** en el ejemplo.

La versión de prueba añade una [fila de tres iconos](../layers.md#grilla-local-en-el-mapa-completo) encima de los interruptores o a su derecha si falta altura. En SP y MP, comprobar que el borde dorado coincide con el icono pulsado, que se puede combinar sepia con viento y que cambiar a temperatura deja sepia activo. Probar de nuevo tras cerrar con M, al cambiar el zoom y fuera del área cargada.

En Debug, «Depósitos» está desplegado y el control de opacidad se aplica al soltarlo. Los cambios se conservan mientras dure la sesión del mundo. La lista de las demás capas depende de las registradas en la partida.

## Atlas 3 · Filtrar minerales y consultar muestras

La casilla del juego identifica el mineral activo. Pulsa la misma fila para desmarcarlo y volver a «Todo». Los marcadores del mapa y del minimapa conservan la sombra original. Un borde fino sigue la silueta del icono y se aclara en símbolos oscuros.

En Debug, abre **M → Capas → Prospección → …**. El interruptor de la fila controla los puntos nativos. En el panel, activa «Chunks analizados», ajusta la opacidad, busca por nombre o código y usa la rueda o las flechas. Pulsa un mineral para filtrar ambas vistas. «Todo» elimina el filtro. Vuelve con ‹ y cierra Capas para consultar las lecturas.

Si tienes **ProspectTogether 2.2.1**, activa su interruptor dentro del panel para añadir los chunks visibles de su memoria local. Al hacerlo se apaga su capa independiente para evitar el dibujo doble. Reactivar esa capa devuelve el control al mod. Reabre el panel para recoger nuevas lecturas compartidas. Atlas mantiene la última muestra propia por chunk con prioridad, conserva todos los puntos propios y nunca asigna una posición exacta a datos compartidos. El envío, los grupos y los permisos se gestionan en ProspectTogether.

La imagen es una maqueta anterior. El panel tiene fondo opaco. El relleno y el borde de cada chunk usan el color del punto de su última muestra. Las lecturas de ProspectTogether solo indican la banda de densidad, por lo que su tono es aproximado. Los marcadores personales llevan un contorno del mismo tono, aclarado u oscurecido para contrastar.

![Prospección con Todo activo, el cursor sobre Cobre nativo y puntos de colores sobre chunks neutros](atlas-3-vanilla.png)

El selector de mineral incluye búsqueda y una lista desplazable. En la imagen sigue seleccionado «Todo». Para consultar cobre, elegir «Cobre nativo».

- **Puntos de prospección:** cada punto marca la posición exacta de una muestra. En «Todo», el juego usa la concentración máxima de ese punto. Al filtrar, indica la concentración del mineral elegido.
- **Chunks analizados:** se pueden mostrar u ocultar independientemente de los puntos. La opacidad inicial es del **30 %**. Atlas recuerda la visibilidad y la opacidad al volver a la partida, incluso si ocultas los chunks. También puedes cambiarlas en **Ctrl+Alt+O → Seraph Atlas → Cliente → Prospección**. Las zonas sin medir quedan transparentes.
- **Escala:** rojo oscuro → naranja → amarillo → verde, de menor a mayor concentración. El rojo oscuro indica una lectura positiva baja. Los umbrales se mantienen al mover el mapa o cambiar el zoom y quedan pendientes de validación en el juego.

Al pasar el cursor por un chunk, un tooltip muestra las lecturas en ‰, primero el mineral filtrado y después los demás minerales y las trazas. La celda conserva su aspecto. Al salir de ella o abrir un menú, el tooltip desaparece.

## Atlas 5 · Elegir entre marcadores superpuestos

![Lista contextual de marcadores con Mina de cobre seleccionada](atlas-5-vanilla.png)

Al pulsar sobre un grupo, identificar el marcador por su nombre, icono y color. «Editar» y «Eliminar» afectan únicamente a la fila seleccionada. Si falta espacio, la lista se abre al otro lado del grupo.

**Alcance actual:** Atlas 5 es una referencia visual. Vanilla selecciona el marcador, incluso si hay varios superpuestos. Atlas no abre un segundo selector.

## Atlas 6 · Editar un marcador

![Editor de Mina de cobre con Fijado y Recordar en Recientes activados](atlas-6-vanilla.png)

El editor sustituye a la lista junto al grupo. Permite cambiar el nombre, elegir un color y buscar un icono por categoría y página. La vista previa muestra la combinación elegida.

«Fijado» y «Recordar en Recientes» son independientes. Al guardar con la segunda opción activada, el nombre, el icono y el color quedan disponibles para crear otros marcadores. «Cancelar» vuelve a la selección sin cambiar el marcador ni el historial.

**En Debug:** Atlas coloca el diálogo original de creación o edición junto al cursor una vez al abrirlo. Probar ambos bordes de pantalla, arrastre, cancelación y reapertura en SP y MP. Las categorías y Recientes son propuestas de interfaz.

## Atlas 7 · Crear un marcador desde Recientes

![Nuevo marcador con cinco filas visibles, barra de desplazamiento y Mina de cobre seleccionada](atlas-7-vanilla.png)

1. Elegir una combinación en «Recientes». La lista muestra cinco filas a la vez y permite desplazarse para consultar el resto. Cada fila indica el último uso. El nuevo marcador conserva las coordenadas del punto elegido en el mapa.
2. Pulsar «Guardar» o confirmar con Intro. En el ejemplo, «Mina de cobre» pasa por delante de «Hierro». Cerrar sin guardar conserva el orden anterior.

El historial se mantiene por mundo y perfil. Reutilizar una combinación la coloca al principio sin duplicarla. «Personalizar…» abre el editor con los valores seleccionados. Si aún no hay historial, se propone abrir directamente el editor.

**Prueba de uso:** guardar «Mina de cobre» en dos ubicaciones consecutivas y comprobar que aparece una sola vez al principio de la lista. Verificar que se mantienen el encuadre y los filtros del mapa.

## Referencias originales

1. [Mapa en color](reference-1.jpg): relieve, áreas sin explorar y símbolos pequeños sobre terreno de alto contraste.
2. [Mapa con prospección y ProspectTogether](reference-2.jpg): pestañas y ventanas independientes.
3. [Mapa parcialmente explorado](reference-3.jpg): superficie útil según la exploración y el tamaño de la ventana.
4. [Iconos con borde negro añadido por un mod](reference-4.png).
5. [Editor actual sin MoreIcons](reference-5.png).
6. [Selector de prospección](reference-6.png).
7. [Celdas y lectura de una muestra](reference-7.jpg).
8. [Atlas físico de referencia](reference-8.jpg).
