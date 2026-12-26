# Seraph Atlas · Rendimiento y almacenamiento

## 2026-12-26 · Traducciones de Settings

El análisis de estilos ocurre al construir cada mensaje. Solo se clonan fuentes
para tramos con estilo. No se añade trabajo al renderizado del mapa.

## 2026-12-26 · Preferencias e intercambio de ajustes

El selector consulta el anfitrión del cliente al componer el menú. La importación y exportación usan el portapapeles bajo demanda. Se validan los ajustes al revisar y confirmar la importación. El buscador dibuja la textura existente por encima de los iconos y las barras de desplazamiento.

La vista básica filtra los descriptores antes de medir y componer las filas. La vista completa añade un botón de estrella por fila. El catálogo de objetos se construye solo al abrir un selector compatible y compone hasta 15 miniaturas por página. Atlas no declara campos de ese tipo. Falta medir con el juego abierto.

## 2026-12-26 · Historial y revisión de Settings

La ayuda usa VTML en el tooltip compartido. El movimiento del puntero reutiliza el texto mientras la ayuda no cambie.

El borrador compara los valores tras normalizar cada edición y conserva copias de los cambios. Cada historial admite hasta 64 acciones con un presupuesto estimado de 4 MiB. El editor JSON mantiene otro historial mientras está abierto. La revisión omite las secciones plegadas al calcular diferencias y muestra hasta trece filas del árbol por página. Pendiente medir con documentos grandes en juego.

## 2026-12-25 · Editor JSON compartido

El resaltado utiliza una textura del tamaño de la página visible que se vuelve a dibujar al editar o recomponer. El cursor y la selección siguen a cargo del control del juego.

El editor se crea al abrir un ajuste compatible. La sesión mantiene una copia del ajuste y genera el contrato TypeScript al abrir. Al repintar el JSON se registran las posiciones de las claves visibles y su declaración. El panel lateral actualiza su textura al desplazarse, recomponer o cambiar la propiedad resaltada. El tooltip reutiliza su textura mientras el cursor sigue sobre la misma propiedad. Atlas no añade campos editables ni trabajo al renderizado del mapa. Falta medir la apertura con colecciones grandes en partida.

## 2026-12-25 · Índice SVG

Los siete colores de prospección se dibujan al componer el fondo del panel. Se eliminan siete elementos de texto. Las flechas usan iconos del juego. Falta medir la apertura del panel en partida.

El índice se calcula al compilar. Atlas conserva 212 iconos elegibles en el mapa y 2 de Settings (1 965 959 bytes sin comprimir). El cliente no recorre el catálogo compartido. Falta comprobar el renderizado en partida.

## 2026-12-25 · Buscador compartido de Settings 1.5.0

Atlas con Settings 1.5.0, Debug y Release. El índice se construye al abrir el buscador y se reutiliza entre consultas. El desplegable dibuja hasta cinco resultados y conserva la textura entre cambios de selección o consulta sin recomponer la configuración al escribir. No cambia la persistencia de terreno. Pendientes la latencia en partida y una nueva comparación de B/chunk con las mismas copias de terreno.

## 2026-12-24 · Espiral de translocadores (SA-042)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó 5.273 chunks SP en copias compactadas a 4 KiB: vanilla 12.304,31 B/chunk y Atlas LZ4 4.611,01 B/chunk. Los extremos comparten una máscara de espiral y su contorno. Pendiente medir el coste gráfico en ambas vistas en SP y MP.

## 2026-12-24 · Translocadores (SA-041)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó 5.273 chunks SP en copias compactadas a 4 KiB: vanilla 12.304,31 B/chunk y Atlas LZ4 4.611,01 B/chunk. El archivo independiente ocupa 8 B de cabecera y 13 B por extremo sin confirmar o 25 B por extremo enlazado. Se inspeccionan hasta cuatro posiciones locales cada 250 ms. Pendiente medir en SP y MP el coste de dibujo con muchos enlaces y las pausas al guardar descubrimientos.

## 2026-12-24 · Orientación de la flecha (SA-040)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los mismos 5.273 chunks SP píxel a píxel en copias compactadas a 4 KiB. Vanilla: 12.304,31 B/chunk; Atlas LZ4: 4.611,01 B/chunk. Solo cambia el ángulo de dibujo. Pendiente comprobar la orientación y medir el tiempo por fotograma en ambas vistas.

## 2026-12-24 · Indicador del jugador (SA-039)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los mismos 5.273 chunks SP píxel a píxel en copias compactadas a 4 KiB. Vanilla: 12.304,31 B/chunk; Atlas LZ4: 4.611,01 B/chunk. Las máscaras del jugador se reutilizan al girar y cambiar de color. Pendiente medir el coste por fotograma en ambas vistas y la memoria gráfica a distintas escalas en SP y MP.

## 2026-12-24 · Preferencias de prospección (SA-038)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los mismos 5.273 chunks SP píxel a píxel en copias compactadas a 4 KiB. Vanilla: 12.304,31 B/chunk; Atlas LZ4: 4.611,01 B/chunk. Las preferencias se guardan fuera de la base de datos del mapa al soltar el control. Pendiente medir la latencia de guardado y comprobar la restauración visual en SP y MP.

## 2026-12-24 · Resolución y borde de marcadores (SA-037)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` comparó los mismos 5.273 chunks SP píxel a píxel en copias compactadas a 4 KiB. Vanilla: 12.304,31 B/chunk (BLOB 11.264,00); Atlas LZ4: 4.611,01 B/chunk (BLOB 3.673,15). El cambio afecta al dibujo, sin modificar el almacenamiento. Pendiente medir la preparación inicial de máscaras, memoria de vídeo y tiempo por fotograma con muchos iconos en SP y MP.

## 2026-12-23 · Contorno sin disco oscuro (SA-036)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los píxeles de los mismos 201 chunks SP en copias compactadas a 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %). Se elimina el dibujo del disco por marcador. Pendiente comprobar el contraste del pico en partida y medir el coste con muchos marcadores.

## 2026-12-23 · Sombra de marcadores y casillas de minerales (SA-035)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los píxeles de los mismos 201 chunks SP en copias compactadas a 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %). Se reutiliza la textura circular para la sombra de todos los iconos. Pendiente medir el dibujo adicional con muchos marcadores y la apertura del panel de seis filas.

## 2026-12-23 · Relleno y contornos de color (SA-034)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó píxeles de los mismos 201 chunks SP en copias compactadas a 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %). Se reutiliza una textura blanca para teñir las celdas. Pendiente medir los cuatro segmentos adicionales de borde en celdas visibles de al menos 12 px con opacidad parcial y comprobar el orden visual en partida.

## 2026-12-23 · Prospección y ProspectTogether (SA-033)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los píxeles de los mismos 201 chunks SP en copias compactadas a 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %). El índice de prospección reside en memoria. Queda medir en partida la apertura del selector y el coste de dibujar muchos chunks, con y sin ProspectTogether.

## 2026-12-23 · Retirada de los tres perfiles numerados (SA-032)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` verificó los píxeles de los mismos 201 chunks SP en copias compactadas a 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %). Queda comprobar en partida la apertura de Viajes con los dos perfiles de embarcaciones.

## 2026-12-23 · Familias y reglas JSON (SA-031)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip`, 201 chunks SP iguales, copias compactadas a 4 KiB y píxeles verificados: Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). El catálogo JSON se lee al iniciar los controles y se evalúa por acción en orden de archivo. Falta medir la respuesta de B con catálogos grandes y el coste de los indicadores de color en partida.

## 2026-12-23 · Grupos y ventana flotante (SA-030)

Atlas `0.1.0-dev.0` Debug, Vintage Story 1.22.7. El selector conserva el panel de 48 perfiles y 7 grupos mientras está abierto. B espera hasta 15 s la sincronización del marcador propio. Pendiente medir memoria y tiempo de apertura en partida y latencia de B en MP. `OptionalLocalSnapshotRoundTrip`, mismos 201 chunks SP en copias compactadas a 4 KiB, píxeles verificados: Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %).

## 2026-12-23 · Diálogo compacto (SA-029)

La grilla comparte el dibujo con el mapa y conserva una textura para la página visible. Pendiente medir la navegación en partida. `OptionalLocalSnapshotRoundTrip`, Debug en Vintage Story 1.22.7, 201 chunks SP idénticos, copias compactadas a 4 KiB y píxeles verificados: Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %).

## 2026-12-23 · Tarjetas de marcadores (SA-028)

Los 36 perfiles comparten un catálogo por composición del panel. El diálogo muestra hasta 24 opciones por página. Pendiente medir la apertura en partida. `OptionalLocalSnapshotRoundTrip` en Debug, Vintage Story 1.22.7, 201 chunks SP idénticos, copias compactadas a 4 KiB y píxeles verificados: Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %).

## 2026-12-23 · Sombra nativa sobre fondo blanco (SA-027)

Atlas 0.1.0-dev.0 Debug, Vintage Story 1.22.7. El parche ajusta el alfa de la sombra nativa una vez por fondo blanco dibujado. Pendiente medir el coste con muchos marcadores y comprobar visualmente ambos mapas. `OptionalLocalSnapshotRoundTrip` mide terreno: 201 chunks SP idénticos, copias compactadas a 4 KiB, píxeles verificados. Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %).

## 2026-12-23 · Contorno y símbolos del selector (SA-026)

Atlas 0.1.0-dev.0 Debug, Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip`: mismos 201 chunks SP, copias compactadas a 4 KiB, píxeles verificados. Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). El ensayo mide terreno. Pendiente comparar visualmente el contorno en ambos mapas al cambiar el zoom y la escala de interfaz.

## 2026-12-23 · Paginación bajo las categorías (SA-025)

Atlas 0.1.0-dev.0 Debug, Vintage Story 1.22.7. La banda ocupa 24 unidades adicionales en la textura del selector. Pendiente comprobar en partida el escalado y el espacio para los botones inferiores. `OptionalLocalSnapshotRoundTrip`: 201 chunks SP idénticos, copias compactadas a 4 KiB y píxeles verificados. Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). El ensayo solo mide terreno.

## 2026-12-23 · Recursos de iconos integrados (SA-024)

Atlas 0.1.0-dev.0, Debug, Vintage Story 1.22.7. Los 204 SVG se incluyen desde el proyecto en ambas configuraciones (1.963.522 B sin comprimir), con el mismo contenido que en el ensayo local. Queda pendiente medir el coste de carga de los iconos en partida.

`OptionalLocalSnapshotRoundTrip`: mismos 201 chunks SP, copias compactadas a 4 KiB y píxeles verificados. Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). El almacenamiento de terreno es independiente de los SVG.

## 2026-12-23 · Categorías y contraste automático (SA-023)

Debug, Vintage Story 1.22.7. Los 204 SVG locales de Waypoints NextGen 2.1.2 (1.963.522 B) se verificaron por hash en la salida Debug. Se conservan 25 variantes con prefijo `wng_` para evitar colisiones con el juego. La barra usa 32 unidades en vez de 60. El cálculo de luminancia reutiliza una tabla sRGB de 256 entradas y la misma máscara para ambos fondos. Pendientes: tiempo de apertura, coste de texturas y contraste visual en SP y MP.

`OptionalLocalSnapshotRoundTrip`: mismos 201 chunks SP, compactación a 4 KiB y píxeles verificados. Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). Las imágenes locales no forman parte de la base de terreno.

## 2026-12-23 · Pestañas y edición provisional (SA-022)

Debug, Vintage Story 1.22.7. Una copia del marcador por apertura de edición. La cuadrícula reserva las filas que necesita el grupo más grande, hasta tres. Falta medir la apertura y el cambio de pestaña dentro del juego.

`OptionalLocalSnapshotRoundTrip`: 201 chunks SP idénticos, compactación a 4 KiB y píxeles verificados. Vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). Esta medición corresponde al terreno.

## 2026-12-23 · Selector y contornos (SA-021)

Debug, Vintage Story 1.22.7. El selector muestra hasta 24 iconos por página y reutiliza su textura hasta que cambia la interfaz. Se prepara como máximo una silueta visible por tick. La caché admite 256 máscaras de 32 × 32 RGBA (1 MiB de píxeles como máximo), además del fondo circular compartido. Falta medir en partida la primera apertura y la navegación con muchos iconos en SP y MP.

`OptionalLocalSnapshotRoundTrip`: los mismos 201 chunks SP, copias compactadas a 4 KiB y píxeles verificados. Vanilla: 2.482.176 B (12.349,13 B/chunk); Atlas LZ4: 942.080 B (4.686,97 B/chunk; −62,05 %). Esta prueba solo mide terreno.

## 2026-12-23 · Perfiles y contraste de marcadores (SA-020)

El fondo reutiliza una textura RGBA de 32 × 32 (4.096 B de píxeles). Al cambiar la opacidad se vuelve a cargar. Con opacidad cero se omite el recorrido; con la capa visible se proyecta cada marcador y se dibuja un fondo por icono en pantalla. Queda por medir el coste en partida con listas extensas, tanto en el minimapa como en el mapa completo.

`OptionalLocalSnapshotRoundTrip`, 201 chunks SP idénticos, copias compactadas a 4 KiB y píxeles verificados: vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). El ensayo mide exclusivamente el almacenamiento de terreno.

## 2026-12-23 · Selección y repintado de marcadores en memoria

Atlas `0.1.0-dev.0` Debug, `MarkerPaintTests`: 200 símbolos sintéticos translúcidos en cuatro teselas de 256 × 256. Mediana de 31 repeticiones, parcial/completo en µs: borrar en el cruce 64,3/401,9; mover con zonas superpuestas 173,1/441,6; mover hasta el borde exterior 81,5/411,8. Los cuatro búferes coincidieron byte por byte en cada caso. Se midió CPU con símbolos cuadrados, sin texturas del juego ni subida a GPU. Se mantiene el dibujo nativo para la integración inicial. Queda comprobar el clic y el coste real en SP y MP.

`OptionalLocalSnapshotRoundTrip`: mismos 201 chunks SP verificados píxel a píxel en copias compactadas a 4 KiB sin auxiliares ni respaldo. Vanilla 2.482.176 bytes (12.349,13 B/chunk), Atlas LZ4 942.080 bytes (4.686,97 B/chunk; −62,05 %). Lectura agrupada mediana/p95 5,90/6,73 ms.

## 2026-12-23 · MP local con límite de 60 FPS

`mp-diag` `244507a175c9459d8b006a8033bd4369`, Basic, VS 1.22.7, Atlas `0.1.0-dev.0` Debug activo, sesión completa sin pérdidas. El usuario indicó un límite de 60 FPS. Los metadatos iniciales registran 241 y el perfil al salir 61. Se analiza la navegación con el límite indicado, sin comparar FPS con SP sin limitar. En 14.428 fotogramas: 60,76 FPS, mediana/p95/p99 de 16,4/18,1/19,3 ms, cuatro por encima de 33,33 ms y ninguno por encima de 50 ms.

El jugador confirmó en MP que el desplazamiento fue fluido y que no observó huecos al cargar terreno. Hubo 25 secuencias de captura agotadas y cero rechazos por cobertura inferior al 90 %.

A las 12:36:07 Atlas registró la petición y la finalización del guardado del mundo con cero pendientes. La resolución del registro no permite medir la duración exacta. Queda verificar la persistencia al reabrir. Referencia de almacenamiento de la misma compilación sin cambios de código: 201 chunks SP idénticos compactados a 4 KiB, Vanilla 12.349,13 frente a Atlas 4.686,97 B/chunk (−62,05 %). No se midió almacenamiento en esta sesión MP.

## 2026-12-23 · Terreno en movimiento y guardado del mundo

Validación posterior en SP, Atlas `0.1.0-dev.0` Debug, sesión `ddb77844000a42b1b8f511b7124b33c6`: el jugador dejó de observar huecos incluso a máxima velocidad. Diagnostics completó la sesión sin pérdidas: 10.434 fotogramas de navegación, mediana/p95/p99 de 3,0/8,7/12,1 ms, ninguno por encima de 33,33 ms. El escaneo inicial comprobó 836 registros sin daños. A las 11:41:13 se registraban 845 reintentos y cero secuencias agotadas. No se midió el tiempo hasta el primer píxel por chunk ni se registró un aviso de autoguardado. Referencia de almacenamiento de la misma compilación sin cambios de código: 201 chunks SP compactados a 4 KiB, Vanilla 12.349,13 frente a Atlas 4.686,97 B/chunk (−62,05 %).

Antes del cambio, SP `427ab1bafc12490daff5b0c31e6f7c58`, VS 1.22.7: a las 02:47:42 se acumulaban 2.159 lecturas sin alturas, 1.812 reintentos y 71 secuencias agotadas. Son contadores de operaciones. El jugador observó huecos de 1–3 s. A las 02:47:52 coinciden el autoguardado de `server-main.log` y `Saving game world....` en el grupo −1 de `client-chat.log`.

Atlas `0.1.0-dev.0` Debug: se consultan hasta 32 esperas de alturas por tick en rotación durante 45 s. La imagen más reciente por coordenada se conserva en memoria y se publica antes del guardado. El aviso estándar del servidor activa lotes de 16 en segundo plano; al salir se vacía la cola. Si se omite o cambia el aviso, aumenta la memoria con los chunks distintos pendientes y una caída puede perder cambios. La confirmación de Atlas es independiente de la transacción del mundo.

`OptionalLocalSnapshotRoundTrip`: mismos 201 chunks SP con igualdad de píxeles, copias compactadas a 4 KiB sin auxiliares ni respaldo. Vanilla 2.482.176 bytes (12.349,13 B/chunk); Atlas LZ4 942.080 bytes (4.686,97 B/chunk; −62,05 %). Lectura agrupada mediana/p95 5,48/7,42 ms. Pendiente medir en SP y MP tiempo hasta ver el chunk al caminar, memoria entre guardados y duración del guardado tras el aviso.

## 2026-12-23 · Recargas de filtros y temperatura/viento

Antes del cambio, sesión SP `atlas-diag` `4e5ebbf567e14481af20c395152203d2`, VS 1.22.7, Diagnostics Basic, completa y sin pérdidas. Navegación: 176.614 fotogramas, mediana/p95/p99 3,3/5,6/7,5 ms, cuatro por encima de 33,33 ms y ninguno por encima de 50 ms. El log de Atlas marca 219 ms para la primera vista de terreno (puede incluir el minimapa), seis recargas de cuatro secciones en 32–47 ms y 63 ms al pedir 36 secciones al 25 %. Basic no identifica el filtro pulsado, la primera imagen visible ni los tiempos por función.

Atlas `0.1.0-dev.0` Debug instrumentado, `OptionalLocalSnapshotRoundTrip`. Mismos 201 chunks SP, copias compactadas a 4 KiB sin auxiliares ni respaldo: Vanilla 2.482.176 bytes (12.349,13 B/chunk), Atlas LZ4 942.080 bytes (4.686,97 B/chunk), −62,05 %. Lectura agrupada mediana/p95 5,39/6,20 ms.

Repintado sepia, cuatro secciones, 21 pares alternados con igualdad de píxeles: mediana/p95 de CPU 11,569/12,339 ms al releer SQLite y 5,586/7,718 ms al reutilizar los 201 chunks sin consultas. La caché retiene hasta 16 secciones (1.024 chunks, hasta 5 MiB de píxeles y máscaras más objetos). Las texturas de terreno se siguen reconstruyendo al cambiar el tinte. Viento y temperatura pasan de 512 × 512 a 16 × 16 píxeles (1 KiB RGBA), con el mismo muestreo por chunk.

Pendiente repetir en partida apertura con M, zoom y filtros. Comparar `Full map controls ready`, `Cached view ready`, secciones solicitadas y chunks reutilizados. El ensayo de CPU excluye GUI, esperas entre fotogramas y GPU.

## 2026-12-23 · Sepia y capas locales

Atlas `0.1.0-dev.0` Debug, VS 1.22.7, `OptionalLocalSnapshotRoundTrip`: mismos 201 chunks SP en copias compactadas a 4 KiB, sin auxiliares ni respaldo y con igualdad de píxeles. Vanilla: 2.482.176 bytes (12.349,13 B/chunk). Atlas LZ4: 942.080 bytes (4.686,97 B/chunk; −62,05 %). Lectura agrupada mediana/p95: 5,23/6,31 ms. Esta referencia de importación no mide la compresión de nuevas capturas con el follaje y suelo ajustados.

El sepia reutiliza la ruta de repintado. La capa local activa utiliza un búfer RGBA de 512 × 512 (1 MiB) y una textura aparte. Se procesan hasta 16 chunks por fotograma, comprobando el presupuesto de 1 ms entre chunks, y se espera 1,5 s entre barridos. Pendiente medir en partida las subidas a GPU, el coste de muestreo, los fotogramas y la respuesta al desplazar o cambiar de capa.

## 2026-12-23 · Ajustes de contraste y margen

Referencia de 201 chunks SP, mismas copias compactadas a 4 KiB, sin auxiliares ni respaldo y con verificación de píxeles. Vanilla 12.349,13 B/chunk; Atlas LZ4 4.686,97 B/chunk (−62,05 %). Lectura agrupada mediana/p95: 5,28/6,03 ms. No se midió el coste de dibujo.

## 2026-12-23 · Controles sobre el mapa

Al cambiar los depósitos se invalidan las texturas de las tres escalas. La vista vuelve a cargar los datos desde la caché local. La opacidad se aplica al soltar el control para evitar recargas durante el arrastre. Falta medir el repintado en mapas grandes.

`OptionalLocalSnapshotRoundTrip`, mismos 201 chunks SP en copias compactadas a 4 KiB con píxeles verificados, sin auxiliares ni respaldo: Vanilla 2.482.176 bytes (12.349,13 B/chunk), Atlas LZ4 942.080 bytes (4.686,97 B/chunk), ahorro del 62,05 %. Lectura agrupada mediana/p95: 5,36/7,34 ms. Estas cifras miden almacenamiento y lectura.

## 2026-12-23 · Cierre al abrir el mapa con M

VS 1.22.7, Atlas `0.1.0-dev.0` Debug, copias temporales de SP. Al abrir el mapa completo, el proceso terminó con `0xC0000005` en `Cairo.GaussianBlur.boxBlurH_4RGBPartial` desde `GuiElementDialogBackground.ComposeElements`. Al sustituir el fondo sombreado apareció una segunda excepción: `Can't set uniform on not active shader gui!` en `PostRenderInteractiveElements`. Se trasladó el dibujo a `RenderInteractiveElements`, después del terreno. Dos ciclos automáticos de apertura y cierre con `ToggleMap` sin errores (01:02:07–01:02:13). El ensayo terminó por límite de tiempo y se retiraron los callbacks temporales. Quedan pendientes M en MP, interacción y tiempos de la barra.

`OptionalLocalSnapshotRoundTrip`: los mismos 201 chunks de referencia SP en copias compactadas a 4 KiB, píxeles verificados, sin auxiliares ni respaldo. Vanilla 2.482.176 bytes (12.349,13 B/chunk), Atlas 942.080 bytes (4.686,97 B/chunk), ahorro del 62,05 %. Lectura agrupada mediana/p95: 5,36/7,00 ms.

## 2026-12-23 · Inicio con minimapa

El registro MP termina a las 00:46:52 tras activar LZ4, sin traza de la excepción. Se difiere la creación de controles hasta abrir el mapa completo. Pendiente repetir la entrada y medir la apertura en el juego. Atlas `0.1.0-dev.0` Debug, VS 1.22.7: `OptionalLocalSnapshotRoundTrip` con los mismos 307 chunks MP en copias temporales, píxeles verificados, compactación a 4 KiB sin auxiliares ni respaldo. Vanilla 12.328,03 B/chunk, LZ4 4.656,36 B/chunk (−62,23 %). Lectura agrupada mediana/p95: 6,72/8,59 ms.

## 2026-12-23 · Barra de navegación

Vintage Story 1.22.7, Atlas `0.1.0-dev.0` Debug, `OptionalLocalSnapshotRoundTrip` sobre copias temporales del mismo mapa MP cerrado. 307 chunks con píxeles verificados, bases compactadas a 4 KiB por página, sin respaldo ni auxiliares. Vanilla: 3.784.704 bytes (12.328,03 B/chunk). Atlas LZ4: 1.429.504 bytes (4.656,36 B/chunk), ahorro del 62,23 %. Lectura agrupada en CPU: 9,03/12,76 ms (mediana/p95). Esta prueba cubre almacenamiento. Quedan por medir en el juego la apertura del mapa y la búsqueda con muchos marcadores.

## 2026-12-23 · Perfil de multijugador local

Vintage Story 1.22.7, Atlas `0.1.0-dev.0` Debug. El registro de las 00:17 mostró que el cliente cargó Atlas sin perfil de diagnóstico. Se configuró el destino de pruebas MP y se comprobó la importación con `OptionalLocalSnapshotRoundTrip` en una copia temporal del mapa local de esa sesión. Mismos 307 chunks y píxeles, bases compactadas con páginas de 4 KiB: vanilla 3.784.704 bytes (12.328,03 B/chunk), Atlas LZ4 1.429.504 bytes (4.656,36 B/chunk), ahorro del 62,23 %. Lectura agrupada en CPU 8,11/9,38 ms (mediana/p95). Se excluyen el respaldo y los archivos auxiliares.

Prueba en servidor dedicado local: consentimiento registrado a las 00:27:53. Tras reconectar, el cliente verificó la migración y el respaldo y activó la capa LZ4 a las 00:29:11. Escaneo de 307 chunks, cero dañados o vacíos. Primera vista en caché a zoom 2: 437 ms. Al terminar, los SHA-256 del mapa vanilla y del respaldo coincidían con el recibo de migración. Esto comprueba el contenido final; queda verificar permisos restringidos, perfiles distintos y sincronización de marcadores y muestras.

Se cierran por alcance la ronda de optimización, el retorno completo en SP y el corte forzado del proceso. Los ensayos de interrupción fueron simulados; no se atribuyen resultados a las pruebas omitidas.

## 2026-12-22 · 5.1 y 5.4 · Reinicio y solicitud de retorno

Atlas `0.1.0-dev.0` Debug, .NET 10. En archivos temporales se reprodujeron restos de respaldo y restauración incompletos. Se bloqueó la publicación y después, en otro ensayo, el archivado tras restaurar el original. El siguiente intento conservó la fecha del respaldo y la del original restaurado, respectivamente. Se enumeran los archivos del directorio de migración bajo un bloqueo por identidad. El retorno se ejecuta al entrar y puede prolongar la carga.

`OptionalLocalSnapshotRoundTrip`: mismos 201 chunks verificados píxel a píxel, bases compactadas con páginas de 4 KiB. Vanilla 12.349,13 B/chunk, Atlas LZ4 4.686,97 B/chunk (−62,05 %, sin variación). Lectura agrupada en CPU 5,23/6,30 ms (mediana/p95). Se excluyen archivos auxiliares y respaldo. Pendientes la latencia y el espacio máximo del retorno en juego, así como el corte real del proceso durante una escritura.

## 2026-12-22 · 5.1 · Migración y retorno en archivos temporales

Atlas `0.1.0-dev.0` Debug, .NET 10. `HistoryTests` verificó la reanudación tras convertir uno de dos chunks, la recuperación del original byte a byte y la lectura de ambos registros vanilla. El retorno conserva el directorio de Atlas como `.returned`. Si el original sigue intacto conserva también su fecha. El ensayo de mundo nuevo deja el mapa vanilla ausente. Se rechazaron cambios externos, diarios pendientes, respaldo ausente o alterado y recibo inválido.

`OptionalLocalSnapshotRoundTrip`, mismos 201 chunks, píxeles verificados, bases compactadas con páginas de 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %, sin variación). Lectura agrupada en CPU 5,31/6,67 ms (mediana/p95). Las cifras excluyen respaldo y temporales. El retorno requiere espacio para descomprimir una copia incluso si el original existe. Pendientes el pico de disco, los cortes durante la restauración y el flujo en juego. El alta de mundos nuevos y el retorno solo se invocaron desde pruebas.

## 2026-12-22 · 3.4 · Recuperación de escrituras

Atlas `0.1.0-dev.0` Debug, .NET 10. `StoreTests` en bases temporales: interrupción simulada mediante `RAISE(ROLLBACK)` en el segundo registro y reapertura con el estado anterior. Un límite de páginas provocó `SQLITE_FULL` (13) en una base bitmap. El lote de dos capturas quedó pendiente y se confirmó completo al elevar el límite en el reintento final. Se rechazaron revisiones antiguas y la salida sin cambios conservó bytes y fecha de modificación.

Al cerrar se permite un reintento adicional por sesión ante interrupción o fallo de E/S, incluido disco lleno. Si persiste, se registra el número de capturas sin confirmar. No se ensayó un corte eléctrico ni se persiste la cola en memoria tras salir.

`OptionalLocalSnapshotRoundTrip`, misma referencia de 201 chunks, terreno idéntico píxel a píxel y bases compactadas con páginas de 4 KiB: Vanilla 12.349,13 B/chunk y Atlas LZ4 4.686,97 B/chunk (−62,05 %), sin variación frente a la medición anterior. Lectura agrupada de Atlas en CPU 5,41/7,15 ms (mediana/p95), con la suite en ejecución. Pendiente medir la latencia de cierre en juego.

## 2026-12-22 · `stress-v1` con 5.273 chunks

Ensayo `trial-a96481c0-d115-48e9-90ad-ec9559e764f0`, Atlas `0.1.0-dev.0` Debug instrumentado, Vintage Story 1.22.7, 1296 × 889, visión 320, VSync desactivado y límite configurado de 241 FPS. Dos copias independientes, dos entradas por copia. Cada ruta duró unos 228 s e incluyó 162 posiciones de barrido. Cero muestras descartadas.

| Copia | Entrada | FPS mapa | p50 / p95 / p99 (ms) | RAM pico del proceso (MiB) | Páginas pico | Reparaciones | Crecimiento (B) |
|---|---:|---:|---:|---:|---:|---:|---:|
| 1 | 1 | 207,84 | 4,7 / 6,2 / 7,9 | 4.511,79 | 127 | 0 | 45.092.222 |
| 1 | 2 | 210,62 | 4,7 / 6,1 / 8,1 | 4.591,79 | 127 | 1 | 0 |
| 2 | 1 | 211,28 | 4,7 / 6,2 / 7,8 | 4.618,13 | 127 | 0 | 45.088.126 |
| 2 | 2 | 215,77 | 4,5 / 6,1 / 7,6 | 4.271,77 | 127 | 1 | 0 |

Se cumplieron los criterios funcionales en ambas copias: 5.273 coordenadas conservadas, integridad del registro alterado verificada en disco al reentrar y máximo observado inferior al límite de 128 páginas (906 muestras, aproximadamente una por segundo). El muestreo puede omitir picos breves. Durante la navegación hubo cinco fotogramas por encima de 16,67 ms y ninguno por encima de 33,33 ms.

El crecimiento incluye partida, mapa y respaldo. El saldo de cero bytes al reentrar es compatible con reparaciones en el espacio ya asignado. Sin nueva comparación compactada en B/chunk: las copias se alteraron para ensayar recuperación. RAM y tiempos quedan como referencia inicial de `stress-v1`, pendientes de repetición para definir umbrales. Quedan pendientes interrupciones, disco lleno y validación visual.

## 2026-12-22 · Cuatro pasadas de `benchmark-small`

Ensayo local `trial-b5653c67-8214-487c-b171-db86b16fba63`. Atlas `0.1.0-dev.0` Debug instrumentado, Vintage Story 1.22.7, `map-v2`, Basic, 1296 × 889, visión 320, VSync desactivado, límite configurado 241 FPS. Cuatro sesiones completas sin pérdidas de muestras. Atlas activo en ambas entradas.

| Perfil | Entrada | FPS mapa | p50 / p95 / p99 mapa (ms) | RAM pico (MiB) | Crecimiento (MiB) |
|---|---:|---:|---:|---:|---:|
| Atlas | 1 | 203,99 | 4,8 / 6,5 / 7,9 | 4.861,32 | 8,15 |
| Atlas | 2 | 213,49 | 4,6 / 6,0 / 7,2 | 4.621,07 | 0,03 |
| Vanilla | 1 | 211,98 | 4,6 / 6,2 / 8,4 | 4.694,71 | 7,37 |
| Vanilla | 2 | 209,14 | 4,7 / 6,1 / 7,5 | 4.640,75 | 0,01 |

Con la misma instantánea inicial, Atlas registró +0,2 ms de mediana y +166,61 MiB de RAM pico. Al reentrar las diferencias cambiaron de signo. Una pareja por escenario no demuestra una ventaja sostenida. La prueba anterior de 5.273 chunks rondaba los 60 FPS; repetirla con estos ajustes antes de atribuir diferencias al tamaño del mapa.

Comprobación sobre copias: ambos mapas conservaron las 201 posiciones originales y terminaron con las mismas 301 coordenadas. El mapa Vanilla del perfil Atlas conservó el hash del original. En la primera entrada Atlas creó 1.282.048 B de base y 742.162 B de respaldo; Vanilla añadió 1.228.800 B de mapa. En la segunda solo crecieron las partidas. Se mantiene la comparación compactada de 201 chunks de la sección siguiente; faltan verificar los píxeles finales y compactar antes de comparar B/chunk para 301.

Pendientes: edición, primera imagen, vista completa, tiempos del guardado cartográfico y `stress-v1`. Basic en `map-v2` registra navegación sin contadores internos de Atlas.

## 2026-12-22 · Muestra pequeña de 201 chunks

Atlas `0.1.0-dev.0` Debug, .NET 10, `OptionalLocalSnapshotRoundTrip` en una copia de la referencia pequeña de Vanilla SP. Migración LZ4, 201 coordenadas e imágenes de terreno idénticas píxel a píxel y reapertura correcta. Bases compactadas con páginas de 4 KiB:

| Formato | Base (B) | B/chunk de base | B/chunk binarios |
|---|---:|---:|---:|
| Vanilla | 2.482.176 | 12.349,13 | 11.264,00 |
| Atlas LZ4 | 942.080 | 4.686,97 | 3.484,70 |

Reducción del 62,05 % sobre la base de terreno, sin sumar respaldos. CPU de Atlas sin ventana: lectura individual 17,94/19,00 ms y agrupada 4,80/6,08 ms (mediana/p95). El ahorro de espacio y la mejora al agrupar lecturas se mantienen en la muestra pequeña.

La primera lectura de cobertura dejó un WAL vacío en la copia Atlas y la prueba rechazó el origen. Se midió con la segunda copia idéntica. Tras aislar la consulta en una copia auxiliar se repitió la preparación: las dos carpetas de mapas contienen únicamente la base. Pendiente [benchmark-small](../../seraph-diagnostics/README.md#comparar-vanilla-y-atlas-desde-vs-code) con consentimiento, cuatro entradas, FPS, RAM y crecimiento. Los tiempos de CPU anteriores no miden la apertura en pantalla.

## 2026-12-22 · Escenario `stress-v1`

Compilación de la solución con `SeraphInstrumentation=true` correcta, sin advertencias ni errores. Pruebas reservadas para el cierre.

Debug instrumentado, dos copias Atlas con reentrada. [Protocolo](../../seraph-diagnostics/README.md#estrés-y-recuperación-de-atlas). Referencia funcional: conservar coordenadas, recuperar un registro invalidado por copia y mantener como máximo 128 páginas muestreadas. El refresco inicial puede adelantarse al escaneo; se comprueba el registro en disco independientemente del contador. Pendientes mediciones con VSync desactivado, validación visual, pruebas automatizadas y empaquetado final. Los resultados de `map-v2` no son una referencia temporal comparable.

## 2026-12-22 · Benchmark completo con 5 273 chunks

Vintage Story 1.22.7, Debug instrumentado, `map-v2`, visión de 320 bloques. Cuatro pasadas completas en el orden indicado, cero muestras perdidas. Migración y respaldo verificados, Atlas LZ4 activo en ambas entradas. Cada mapa conservó sus 5 273 coordenadas al reentrar.

| Perfil | Entrada | FPS mapa | p50 / p95 / p99 mapa (ms) | RAM pico (MiB) | Crecimiento (MiB) |
|---|---:|---:|---:|---:|---:|
| Atlas | 1 | 60,03 | 16,7 / 18,4 / 19,7 | 4 529,24 | 42,99 |
| Atlas | 2 | 59,89 | 16,7 / 18,3 / 19,8 | 4 610,08 | 0,00 |
| Vanilla | 1 | 60,05 | 16,6 / 18,3 / 19,4 | 4 654,64 | 0,00 |
| Vanilla | 2 | 59,89 | 16,6 / 18,4 / 20,1 | 4 541,56 | 0,02 |

Solo las primeras entradas parten de la misma instantánea. Atlas menos Vanilla: +0,1 ms en p50 y p95, −125,40 MiB de RAM pico. La diferencia de RAM cambia de signo al reentrar. El crecimiento inicial incluye la base de Atlas (24 739 840 B) y el respaldo (20 339 503 B); el mapa Vanilla se conserva. Una pareja no establece una regresión ni un ahorro sostenido. Pendiente repetir con la muestra pequeña.

## 2026-12-22 · Apertura de Atlas en el ensayo

Vintage Story 1.22.7, Debug instrumentado, 18:16:54: SQLite devolvió el error 14 al iniciar Atlas. El cliente usó Vanilla y se descartó la comparación. La ruta de la base en `staging` medía 279 caracteres; con `map.db` mide 218. Se conserva la identidad completa en el directorio y en la base.

Prueba local .NET 10 Debug, `OptionalLocalSnapshotRoundTrip`, con un duplicado de la muestra del ensayo y la misma longitud de ruta raíz: 5 273 fragmentos idénticos píxel a píxel y reapertura correcta. Tras compactar las copias con páginas de 4 KiB: Vanilla 64 880 640 B, Atlas LZ4 24 313 856 B. Pendiente confirmar la activación en el cliente y medir ambas entradas de Atlas.

## 2026-12-22 · Ensayo interrumpido después de Vanilla

Vintage Story 1.22.7, Debug instrumentado, dos rutas Vanilla completas de 146,168 s y 145,811 s, sin muestras descartadas. Navegación: 60,01 y 60,02 FPS; p95 de 18,9 y 18,4 ms. La segunda salida dejó 4 437 272 B en el WAL de la partida de ensayo. Se comprobó la consolidación con SQLite en un duplicado y después en el ensayo: `quick_check` correcto, misma identidad y archivos de partida idénticos tras la recuperación. La consolidación automática queda fuera de las mediciones del cliente. Falta repetir las cuatro pasadas para validar reentrada y comparar con Atlas.

## 2026-12-22 · Preparación manual de la muestra

17:50, Vanilla Diagnostics 1.22.7 Debug: con visión de 320 bloques se completaron 45/45 paradas y se verificaron 4 421/4 421 coordenadas en 112 314 ms. Tras cerrar el cliente, lectura SQLite de `mappiece`: 5 273 coordenadas con datos, incluido un círculo completo de radio 1 200 bloques. El aviso de visión contenía un delimitador de marcado inválido, corregido en los cuatro idiomas. Pendiente comparar Vanilla y Atlas con copias de esta muestra y validar el regreso y la cancelación.

17:43, Vanilla Diagnostics 1.22.7 Debug: el servidor aprobó 160 bloques de visión. El recorrido requiere 320 y se detuvo antes de iniciar las mediciones. El comando ahora muestra ambas distancias cuando falla esa comprobación. Pendiente medir el recorrido con la distancia requerida.

17:35, Vanilla Diagnostics 1.22.7 Debug: la primera solicitud de descubrimiento se detuvo en 118 columnas, 38 818 ms y 0 coordenadas verificadas. `map open=True` impedía comprobar la carga. Se eliminó esa condición y se añadió un recorrido opcional de 45 paradas en espectador. Prueba de geometría: 4 421 coordenadas distintas, como máximo 8 chunks desde cada parada. Pendiente validar en juego los tiempos, cobertura guardada, cancelación y regreso. Las mediciones de preparación se excluyen de la comparación con Atlas.

Vintage Story 1.22.7, .NET 10, Debug instrumentado. Sesión manual Vanilla Diagnostics del 22/12 a las 17:02: `/diagterrain start` con radio 10, 717 registros `mapchunk` en total, entre ellos un círculo completo de 317 columnas. Crecimiento de la partida durante la sesión: 11 112 448 B. Mapa del cliente a 160 bloques: 0 piezas. Navegación a 60,03 FPS, p95 19,9 ms. Sin comparación Atlas en esa sesión.

Prueba manual de las 17:21, misma versión y perfil: 1 961/1 961 columnas en 152 solicitudes, 47 037 ms (41,69 columnas/s, incluye terreno previo). Tras la salida: 2 935 registros `mapchunk` y 1 275 piezas con datos en `mappiece` en total. No se puede atribuir toda la exploración al comando. Sesión completa sin pérdidas, navegación a 59,93 FPS, p95 20,2 ms. No se midió Atlas.

Nueva preparación Debug: radio 1 200 bloques, 4 421 columnas, 311 lotes. `/diagterrain discover` espera la confirmación de cada grupo de más de 100 coordenadas antes de continuar. Pruebas de geometría, límites, agrupación y callbacks duplicados superadas. Pendiente medir en juego la transferencia fuera de la distancia de visión, la cobertura tras reentrada, RAM y tiempos con ambos perfiles sobre copias del mismo estado inicial.

## 2026-12-22 · Ensayo automático de mapa y reentrada

Primera entrada Vanilla Basic `map-v2` a 160 bloques: 59,94 FPS en reposo, 59,99 FPS en mapa, mediana 16,7 ms en ambos. Base de 12 288 B sin coordenadas. En `ChunkMapLayer` 1.22.7 el lote requiere más de 100 posiciones y `diskSaveAccum` solo se reinicia. Se establece un mínimo de 320 bloques en ambas copias del benchmark. Pendiente repetir las cuatro entradas a esa distancia; la muestra a 160 no sirve de referencia para esa comparación.

Los dos clientes parten de la misma configuración gráfica y sesión temporal de Vanilla SP. Se comprobó la preparación y retirada de la configuración local sin iniciar el juego. Pendiente confirmar la autenticación y medir la ruta real con la misma compilación Debug.

Vintage Story 1.22.7, .NET 10, Atlas `0.1.0-dev.0` Debug instrumentado. `node scripts/sp.mjs benchmark` ejecuta `map-v2` dos veces por perfil. Compara las entradas iniciales, registra el crecimiento sin compactar y verifica las coordenadas persistidas por perfil tras reentrar. Las pruebas locales con SQLite cubren posiciones de 54 bits y pérdida de coordenadas con recuentos iguales. El cierre de ventana se probó con un cliente simulado. Pendiente medir FPS, tiempos, RAM y cobertura en el juego con muestras pequeña y extensa. Esta comprobación no valida los píxeles ni sustituye la prueba de compactación.

## 2026-12-22 · Sesiones, activación de Atlas e inventario SP

Vintage Story 1.22.7, .NET 10, Atlas `0.1.0-dev.0` Debug. Compilación instrumentada para los ensayos. Una ejecución local de `OptionalLocalSnapshotRoundTrip` en Debug sobre una copia del mapa cerrado de Vanilla SP (`5435B31DFCE4`). Importación LZ4 de 201 chunks, 205 824 píxeles verificados en sus coordenadas, solo terreno importado. `VACUUM`, páginas de 4096 B en ambas copias.

| Base | Bytes compactados | B/chunk de base | B/chunk binarios |
| --- | ---: | ---: | ---: |
| Vanilla | 2 482 176 | 12 349,13 | 11 264,00 |
| Atlas LZ4 | 942 080 | 4 686,97 | 3 486,42 |

Inventario inicial sin compactar (partida y mapa vanilla): Vanilla SP 20 869 120 y 2 482 176 B; Mods SP 20 815 872 y 1 671 168 B. Sin bases Atlas en esos perfiles. Son estados independientes. La referencia histórica de 4849 chunks figura en «Referencia vanilla del mundo nuevo»; no se volvió a medir. Pendientes crecimiento tras la ruta y mediciones en pantalla en ambos tamaños, incluida la reentrada. Sin ventana, zoom ni tiempos de GPU en esta prueba de almacenamiento.

## 2026-12-22 · Datos de desarrollo fuera del repositorio

Vintage Story 1.22.7, perfiles de Debug en `%LOCALAPPDATA%\VintageStoryMods`. Se verificaron las tres partidas por hash y los diez perfiles SP por identidad. Sin cambios de formato. Pendientes tiempos y B/chunk en partida.

## 2026-12-22 · Preparación inicial desde F5

Cliente 1.22.7, perfiles SP de Debug. Solo cambia la preparación de destinos vacíos. Sin cambios en Atlas; tiempos en partida y B/chunk pendientes.

## 2026-12-22 · Depuración exclusiva en VS Code

Datos locales trasladados a `.vscode/.runtime/`. Cliente 1.22.7 comprobado con `--version`. Sin cambios en el render ni en el almacenamiento de Atlas. Pendientes F5 y mediciones en partida, incluidos los B/chunk comparables.

## 2026-12-22 · Integración de Seraph Diagnostics

Vintage Story 1.22.7, .NET 10, Debug con `SeraphInstrumentation=true`. Perfil previsto: SeraphAtlas Diagnostics, ruta `map-v1`. Se añadieron sondas de captura, lectura, preparación, subida, escritura y estado de las colas. Sin cambios de formato. Cero repeticiones en partida; ventana y zoom sin medir. Pendientes tiempos, RAM, crecimiento por partida y B/chunk en copias compactadas pequeñas y muy exploradas con coordenadas, píxeles, capas y páginas idénticos. No hay evidencia para concluir una mejora o regresión.

Añadir una entrada por tarea sin sobrescribir las anteriores. Si la sesión disponible es anterior al cambio, citarla como referencia y dejar la validación pendiente. Para cambios exclusivamente documentales, indicar «sin cambio de ejecución».

## 2026-12-22 · Perfiles Creative y Vanilla

Vintage Story 1.22.7, .NET 10, Debug. Atlas y All Mods conservan Creative; QoL y Traders usan la nueva partida Vanilla. Se verificaron las rutas e identidades de los diez perfiles. La semilla coincide, pero la cobertura es distinta. Para medir tiempos, RAM y B/chunk siguen siendo necesarias copias del mismo estado inicial. Cero repeticiones en juego; ventana y zoom pendientes. El cambio de permisos de color se limita al servidor MP local.

## Cómo comparar

- Identificar fecha, tarea, compilación, versión del juego, perfil, escenario, zoom, tamaño de ventana y número de repeticiones. Usar copias con la misma cobertura explorada y la misma ruta de prueba. Seguir el [protocolo de validación](validation.md).
- **Rendimiento:** registrar en ms la primera apertura, reapertura hasta completar la vista, tiempo por fotograma al navegar y guardado incremental. Comparar mediana y p95 cuando haya suficientes muestras. Registrar RAM del proceso, memoria administrada, páginas y colas. Separar los tiempos de las pruebas automáticas de los tiempos en juego.
- **Almacenamiento:** la unidad principal es **B/chunk = bytes de la base compactada / número de chunks cartográficos únicos**. Un chunk corresponde a 32 × 32 píxeles en X/Z. Exigir idénticas coordenadas, píxeles y capas, y el mismo tamaño de página. Informar también de los bytes de datos binarios por chunk. Registrar aparte el inventario del perfil y su crecimiento al repetir la ruta. Excluir del comparativo los respaldos, el original conservado y los archivos de control.
- **Resultado:** indicar por objetivo si mejora, empeora o falta evidencia. Se busca reducir espacio y tiempos frente a vanilla, reabrir sin volver a muestrear terreno vigente y navegar sin perder cobertura. Registrar la siguiente comprobación.

## 2026-12-21 · Referencia anterior al ajuste del zoom

Vintage Story 1.22.7, Debug SP aislado, mapa migrado. Una entrada al mundo a las 16:38:31. Fuente: `atlas-sp/Logs/client-main.log`, muestras cada 30 s. Zoom y tamaño de ventana sin registrar en el log.

| Hora | RAM del proceso (MiB) | Administrada (MiB) | Páginas | Capturas en cola | Imágenes listas |
|---|---:|---:|---:|---:|---:|
| 16:38:31 | 4787 | 2866 | 0 | 0 | 0 |
| 16:39:01 | 5399 | 2655 | 36 | 0 | 1 |
| 16:39:31 | 5399 | 2902 | 36 | 0 | 0 |

La RAM corresponde al juego completo. Las dos últimas muestras coinciden en 5399 MiB; un minuto de observación no permite evaluar el crecimiento a largo plazo.

| Archivo al cierre | Bytes |
|---|---:|
| Mapa vanilla conservado | 8 597 504 |
| Base Atlas | 12 787 712 |
| Respaldo único | 2 710 242 |
| Consentimiento y verificación | 128 |
| Total añadido por Atlas | 15 498 082 |
| Total con el original | 24 095 586 |

**Inventario únicamente.** La última escritura de vanilla fue a las 16:32:40 y la de Atlas a las 16:39:46. Se retira la comparación de tamaños totales porque la exploración y las capas podían diferir.

## 2026-12-21 · Carga de chunks y zoom mínimo

Debug, paquete de las 16:44:31 (32 539 bytes). Prueba automática de una vista de 1200 × 800 a zoom 0,25 con bordes fraccionarios: 15 251 chunks visibles, todos cubiertos por la planificación de lecturas, dentro del límite de 128 páginas. Las 36 pruebas de Atlas pasaron.

**Pendiente en juego:** repetir la vista cercana, alejar al mínimo y reabrir. Verificar huecos, latencia, RAM y tamaño de la base antes y después. La sesión anterior no mide esta compilación.

## 2026-12-21 · Registro por tarea

Cambio documental, sin cambio de ejecución. Se conserva la referencia anterior. Sin nueva sesión ni escrituras en los mapas. La próxima comparación requiere una sesión con el ajuste del zoom.

## 2026-12-21 · Comparación normalizada de terreno importado

Vintage Story 1.22.7, Debug SP aislado. Una copia cerrada de vanilla (SHA-256 abreviado `54020AEEDF28`) y una importación nueva de Atlas. La prueba verificó los 697 chunks, sus coordenadas y los 713 728 píxeles. Sin depósitos ni exploración posterior. Ambas copias temporales se compactaron con `VACUUM`, diario DELETE y páginas de 4096 B.

| Medida | Vanilla | Atlas |
|---|---:|---:|
| Chunks cartográficos | 697 | 697 |
| Base compactada (B) | 8 589 312 | 3 223 552 |
| **Base completa (B/chunk)** | **12 323,26** | **4 624,90** |
| Datos binarios (B/chunk) | 11 264,00 | 4 129,00 |

**Resultado:** Atlas reduce el espacio por chunk un 62,47 % en esta muestra, calculado con los bytes sin redondear. La base completa incluye índices, claves y estructura de las tablas. Los datos binarios suman `mappiece.data` en vanilla y `chunks.payload` más `chunks.digest` en Atlas. Medir aparte los chunks observados con depósitos. Sin cambios en el render ni mediciones nuevas de latencia o RAM.

Para repetir con el juego cerrado, indicar la ruta de la misma base vanilla en `ATLAS_TEST_SNAPSHOT` y ejecutar `dotnet test tests/SeraphAtlas.Tests --no-restore --filter OptionalLocalSnapshotRoundTrip --logger "console;verbosity=detailed"`. Sin esa variable se usa una muestra sintética de un chunk, excluida del historial comparativo.

## 2026-12-21 · Recuperación y lectura de terreno por secciones

**Antes del cambio.** SP aislado, Vintage Story 1.22.7, 16:54:57–16:58:57. A las 16:57:27 había 223 imágenes listas, 7 páginas y 6258 MiB de RAM del proceso. Máximos muestreados: 6302 MiB del proceso y 4424 MiB administrados. El log no identifica el zoom de cada muestra. Sin avisos de registros dañados.

Inspección de solo lectura del archivo de las 16:59:00: 2302 registros (2240 observados y 62 importados), sin errores de `quick_check`, firmas incorrectas, registros vacíos ni imágenes totalmente transparentes. Hay 48 posiciones sin registro con cuatro vecinos cardinales guardados. La geometría por sí sola no demuestra exploración. El archivo sin compactar ocupa 8697,33 B/chunk con capas mixtas; excluirlo de la comparación con vanilla.

**Prueba de lectura en Debug.** Misma copia de 697 chunks importados, 18 secciones de 8 × 8. Tras un calentamiento por método, 21 repeticiones alternando el orden. Se midió la lectura y validación de todos los chunks en Atlas, antes de compactar. El método individual recibe las direcciones ya conocidas. Se excluyen el muestreo del mundo, las colas y la GPU.

| Método | Mediana | p95 |
|---|---:|---:|
| Consulta por chunk | 80,77 ms | 95,74 ms |
| Consulta por sección | 17,30 ms | 22,42 ms |

Lectura agrupada 4,67 veces más rápida en la mediana. Almacenamiento normalizado sin cambios: Atlas 4624,90 B/chunk; vanilla 12 323,26 B/chunk. La prueba sintética detectó un registro vacío y otro con firma inválida, y verificó su sustitución sin alterar al vecino sano.

**Pendiente en juego:** repetir los dos niveles de zoom, volver a una zona con huecos y revisar `Scan`, `Loaded gap candidates`, `repaired records` y `Cached view ready` en `client-main.log`. Este último mide desde el cambio de páginas hasta completar la vista guardada; no incluye la espera de terreno ausente. Comparar RAM y latencia al reabrir. El escaneo avanza por lotes de 32 al entrar y la lectura comprueba cada registro solicitado. La recuperación espera a que el cliente disponga de la superficie; nunca rellena con colores de los vecinos.

### 2026-12-21 · Debug SP · Captura parcial por columna

**Sesión anterior al cambio (17:21–17:24).** El escaneo inicial validó 2302 registros sin daños. Al cierre, la base mixta contenía 3303 chunks (28 852 224 B; 8735,16 B/chunk), con 70 huecos aislados entre cuatro vecinos. Esta cuenta excluye grupos como la T bajo el jugador (cuatro posiciones sin fila). Los 3503 candidatos registrados incluyen repeticiones. Últimas vistas a zoom 0,25: 750, 704 y 672 ms; a zoom 2: 32 ms. Última muestra del proceso completo: RSS 6348 MiB, memoria administrada 4301 MiB, 24 páginas.

**Debug con captura parcial, prueba local sobre copia.** En los mismos 697 chunks importados sin depósitos, vanilla ocupa 12 323,26 B/chunk y Atlas 4624,90 B/chunk (−62,47 %). Mediana/p95 de lectura individual: 67,66/77,46 ms; agrupada: 16,10/17,29 ms. Estas lecturas miden la caché. En pruebas sintéticas se conservaron 1023 de 1024 píxeles y se completó el faltante en otra captura, preservando depósitos.

**Pendiente en juego:** volver a X 473, Z −371, comprobar la T al cargar la zona y tras reabrir, repetir al 300 % y medir tiempos, memoria y huecos sobre el mismo recorrido. `Partial captures` cuenta intentos parciales; `missing height maps` cuenta intentos sin alturas y `skipped columns` separa columnas sin cargar, con aire o con ID inválido. Los contadores son acumulativos.

### 2026-12-21 · Debug SP · Umbral del 90 % y cinco intentos

Pruebas con reloj simulado: intentos a los 0, 3, 9, 21 y 45 s como mínimo; sin sexto intento tras agotar la secuencia. La prueba del umbral acepta 922 píxeles, rechaza 921 y comprueba el relleno oscuro temporal en las tres escalas. El color de relleno no ocupa espacio adicional en disco.

Sobre copia de 697 chunks importados idénticos: vanilla 12 323,26 B/chunk, Atlas 4624,90 B/chunk (−62,47 %). Lectura individual mediana/p95: 73,34/77,37 ms; agrupada: 16,37/17,94 ms. Pendiente medir en juego el coste de las recapturas, RAM, latencia y huecos restantes al cabo de un minuto en la misma zona.

### Validación en juego del zoom y los huecos

2026-12-21, Debug SP con umbral del 90 % y cinco intentos, 17:34–17:43. El jugador confirma la carga correcta. Atlas verificó migración y respaldo y revisó 3311 registros al inicio sin encontrar daños ni vacíos. Las cuatro posiciones de la T están guardadas. Los huecos aislados entre cuatro vecinos pasaron de 70 a 12 en dos inventarios de extensión diferente. Esto no mide una tasa de reparación.

| Zoom | Vistas en caché | Mediana registrada | Máximo |
|---|---:|---:|---:|
| 25 % | 24 | 594 ms | 1281 ms |
| 100 % | 23 | 63 ms | 234 ms |
| 200 % | 82 | 0 ms | 171 ms |
| 300 % | 5 | 0 ms | 47 ms |

Los ceros indican que el reloj no avanzó entre las dos mediciones. Se mide la preparación de páginas guardadas, no la apertura completa. A las 17:43:12: RSS del proceso 6709 MiB, 20 páginas, colas de capturas y resultados vacías, 1184 reintentos, 145 secuencias agotadas y ninguna captura parcial rechazada por el umbral.

Inventario mixto: 45 834 240 B / 5220 chunks = 8780,51 B/chunk (51 importados y 5169 observados). De los observados, 214 conservan 1325 píxeles pendientes en total, máximo 76 por chunk. Sin comparación con vanilla por distinta cobertura y depósitos. Pendiente medir reapertura sin remuestreo, memoria atribuible a Atlas y tiempos al 25 % frente a vanilla con el mismo recorrido.

### 2026-12-21 · Debug SP · Reutilización de páginas entre escalas

Prueba local `OptionalLocalSnapshotRoundTrip` sobre copia de 697 chunks importados. Vista de 1200 × 800, centro fijo, alternancia 200 % → 25 %. La primera vista al 25 % requirió 280 consultas de sección. Las 21 vueltas al 25 % requirieron cero consultas cada una, con 18 páginas retenidas. Mediana/p95 del recorrido de la caché en CPU: 0,072/0,088 ms. La prueba excluye los eventos del juego, la cola de reparaciones y el dibujo en GPU. No comparar estos tiempos directamente con los 594 ms medidos en el juego.

Lectura agrupada del conjunto completo: 17,64/21,95 ms (mediana/p95). Almacenamiento normalizado: vanilla 12 323,26 B/chunk y Atlas 4624,90 B/chunk. Las máscaras de cobertura y ausencia solo viven en memoria. Las escalas comparten el límite de 128 páginas; conservar las anteriores puede aumentar la memoria residente frente a descartarlas en cada cambio.

**Pendiente en juego:** comparar primera apertura y vueltas al 25 % con el mismo centro tras pasar por 200 % y 300 %. Revisar `Cached view ready`, `requested sections`, páginas y RSS. Validar que al explorar y reparar huecos se actualizan las vistas retenidas.

### 2026-12-21 · Debug SP · Zoom en juego tras reutilizar páginas

Sesión 17:56–18:02. El jugador percibió mayor fluidez. De 503 vistas completadas, 447 (88,9 %) solicitaron cero secciones. Sin avisos ni errores de Atlas. El escaneo inicial verificó 5220 registros sin daños.

| Zoom | Vistas sin solicitudes / total | Mediana anterior → actual | P95 actual | Máximo actual |
|---|---:|---:|---:|---:|
| 25 % | 129 / 148 | 594 → 0 ms | 94 ms | 1813 ms |
| 100 % | 39 / 46 | 63 → 0 ms | 125 ms | 203 ms |
| 200 % | 144 / 156 | 0 → 0 ms | 31 ms | 172 ms |
| 300 % | 6 / 6 | 0 → 0 ms | 0 ms | 0 ms |

Al 25 %, la primera vista pidió 304 secciones y tardó 1813 ms. Las 19 vistas con solicitudes tuvieron una mediana de 78 ms. Las 129 sin solicitudes tuvieron un P95 de 16 ms y un máximo de 47 ms. Los ceros quedan por debajo de la resolución del reloj. Se mide preparación de la vista guardada; las sesiones tienen distintos recorridos y cobertura.

Se alcanzó el límite de 128 páginas. RSS máximo muestreado del proceso: 8067 MiB; última muestra: 7797 MiB, colas de capturas y resultados vacías. 674 reintentos, 43 secuencias agotadas. Inventario mixto: 61 575 168 B / 6996 chunks = 8801,48 B/chunk (6945 observados, 51 importados). Dos huecos aislados; 333 chunks parciales con 2050 píxeles pendientes. Sin comparación con vanilla por composición distinta.

**Pendiente:** repetir la primera vista al 25 % con el mismo centro y cobertura, medir por separado memoria de Atlas y verificar visualmente que una reparación se refleja en todas las escalas retenidas.

### 2026-12-21 · Primera vista al 25 % y RAM de páginas

El escaneo inicial reutiliza los registros válidos alrededor del jugador para preparar páginas de 512 bloques. Se pausa mientras se carga una vista. Solo publica huecos al terminar, incluyendo las escrituras realizadas durante el recorrido. Comparte el límite de 128 páginas y deja la subida a GPU para cuando sean visibles.

Pruebas locales `HistoryTests.OptionalLocalFootprint` y `OptionalLocalSnapshotRoundTrip` con `ATLAS_TEST_FOOTPRINT` (ruta a la base de Atlas, solo coordenadas en lectura) y `ATLAS_TEST_SNAPSHOT` (mapa vanilla copiado). Una ejecución Debug, vista de 4800 × 3200 bloques, caché de páginas inicialmente vacía. Tiempos de CPU y lectura, sin esperas entre ticks, colas del cliente ni GPU.

| Datos | Apertura sin precarga | Escaneo con preparación | Apertura tras escaneo | Secciones consultadas al abrir | Búferes CPU |
|---|---:|---:|---:|---:|---:|
| 6996 posiciones reales, terreno sintético | 563,81 ms | 370,33 ms | 0,042 ms | 280 → 0 | 40 páginas, 10 497 280 B (10,01 MiB) |
| 697 chunks importados reales | 102,17 ms | 25,29 ms | 0,042 ms | 280 → 0 | 6 páginas, 1 574 592 B (1,50 MiB) |

Se cuentan píxeles, cobertura y máscaras. Quedan fuera objetos, colas, SQLite y VRAM. El proceso completo llegó a 8067 MiB de RSS muestreado en la sesión anterior. El juego estaba cerrado durante esta prueba. Pendiente medir RSS y memoria administrada al completar la primera vista de cada escala, contrastar con los búferes registrados cada 30 s y repetir al 25 % antes y después del escaneo. Los 1813 ms previos en juego incluyen trabajo que esta prueba omite.

Almacenamiento comparable sin depósitos: mismos 697 chunks, vanilla 12 323,26 B/chunk y Atlas 4624,90 B/chunk (−62,47 %). La precarga reside en memoria; no añade archivos persistentes.

### 2026-12-21 · 18:23–18:27 · Debug SP con precarga, Vintage Story 1.22.7

Dos entradas al mundo en un mismo proceso. En ambas, el escaneo acabó antes de abrir al 25 %. Datos de `client-main.log`:

| Entrada | Primera vista 200 % | Primera vista 25 % | Secciones solicitadas al 25 % | Chunks preparados / revisados | Búferes al 25 % | RSS del proceso al 25 % |
|---|---:|---:|---:|---:|---:|---:|
| 18:23 | 188 ms | 219 ms | 73 | 6851 / 6996 | 16,01 MiB | 4445 MiB |
| 18:27 | 46 ms | 187 ms | 0 | 6397 / 8665 | 16,76 MiB | 8044 MiB |

Referencia anterior al 25 %: 1813 ms y 304 secciones, con distinto recorrido y cobertura. De 247 vistas, 204 no solicitaron secciones; mediana 0 ms (resolución del reloj), P95 94 ms. Al 25 %: 49 de 63 sin solicitudes, P95 156 ms. Máximo de 516 ms a las 18:27:14 con 115 secciones. Pendiente separar tiempo de subida de texturas y espera de fotogramas, y abrir al 25 % antes de terminar el escaneo.

Máximo muestreado de búferes: 33 573 800 B (32,02 MiB, 128 páginas). Al reentrar, el proceso ya ocupaba 7761 MiB con cero páginas activas. Falta comparar el mismo recorrido sin Atlas para estimar el coste total del mod. Dos avisos de ticks del servidor de 501 ms al reentrar, sin errores de Atlas. Última muestra de la primera entrada: 1323 reintentos y 35 secuencias agotadas.

Ambos escaneos sin registros dañados ni vacíos. Base final en lectura: `quick_check` correcto y cero huecos con cuatro vecinos cardinales. Inventario mixto: 76 251 136 B / 8665 chunks = 8799,90 B/chunk. Sin comparación con vanilla por diferencias de cobertura y contenido.

### 2026-12-22 · ODD 3.3 · Referencia común de formatos

Debug SP, juego 1.22.7, sin cambio de ejecución. Copia local inicial `%LOCALAPPDATA%\VintageStoryMods\atlas-formats\2026-12-22\baseline.db` tomada con el juego cerrado. Conservarla intacta. Bitmap actual: 8665 chunks, 44 321 241 B de payload (5114,97 B/chunk), copia compactada de 75 227 136 B (8681,72 B/chunk), páginas SQLite de 4096 B, integridad correcta. La compactación se hizo sobre otra copia.

Orden: bitmap sin comprimir → PNG → LZ4. Para cada formato, verificar igualdad de coordenadas, cobertura, píxeles y depósitos tras decodificar. Medir almacenamiento sobre la misma referencia. En juego, mantener posición y ventana, esperar 10 s tras entrar, abrir al 25 %, pasar al 200 %, volver al 25 %, cerrar el mapa y salir al menú. Volver a entrar y repetir. Registrar por separado las dos aperturas, escaneo, secciones, RAM, colas y errores. Cronometrar escrituras con un lote idéntico aparte si el recorrido no modifica terreno. Pendientes las tres rondas y la comparación final.

### 2026-12-22 · ODD 3.3 · Ronda 1: Bitmap y preparación de PNG

Debug SP, Vintage Story 1.22.7. Registro local `bitmap.log` junto a la referencia. Dos entradas en el mismo proceso; resolución sin confirmar. La vista inicial al 200 % incluye la apertura automática. El escaneo terminó en unos 4–5 s en ambas entradas, con 8665 registros válidos en cada una.

| Entrada | Inicial 200 % | Primera al 25 % | Preparados | Vistas sin lecturas / total | Mediana / P95 de vistas | RSS / administrada al primer tramo de 512 bloques |
|---|---:|---:|---:|---:|---:|---:|
| 00:26:42 | 188 ms | 172 ms | 6418 | 18 / 25 | 0 / 172 ms | 5353 / 2727 MiB |
| 00:27:44 | 63 ms | 187 ms | 6410 | 34 / 41 | 0 / 78 ms | 7247 / 2844 MiB |

Ambas primeras vistas al 25 % solicitaron cero secciones. Búferes de páginas: 19,01 y 14,76 MiB en el primer tramo de 512 bloques; máximo muestreado 31,52 MiB. Última muestra: colas vacías, 130 reintentos y cero agotados. Sin errores de Atlas. La base activa conservó las 8665 posiciones y cambió 40 registros. Se usó la referencia inicial para medir ambos formatos.

**Prueba local independiente del juego.** `FormatTests.OptionalFormatTrial`, `ATLAS_FORMAT_DIR` apunta a la carpeta de `baseline.db`. Bases reconstruidas y compactadas, páginas de 4096 B. Verificación completa tras reapertura: coordenadas, cobertura, píxeles y depósitos idénticos. Lectura de 8665 registros en memoria de aplicación con validación y decodificación, mediana de cinco pasadas tras calentamiento. Escritura de 541 lotes completos de 16 inserciones con transacción; excluye el último lote parcial.

| Formato | Base B/chunk | Payload B/chunk | Lectura completa | Inserción de 16, mediana / P95 |
|---|---:|---:|---:|---:|
| Bitmap | 8681,72 | 5114,97 | 154,09 ms | 9,149 / 10,623 ms |
| PNG | 4403,26 | 2556,28 | 263,37 ms | 9,232 / 10,534 ms |

PNG: RGBA de 32 × 32, con ocho filas adicionales para materiales si existen, filtro 0 y compresión rápida. Base compactada de 38 154 240 B (−49,28 %). La copia de prueba `ModData/SeraphAtlas/test/png` recibe los cambios de la ronda sin mezclarlos con Bitmap. Confirmar `Storage trial: PNG` en las dos entradas. Pendientes PNG en juego, LZ4 y decisión final. Los tiempos de vista excluyen las vistas canceladas y no miden la duración de cada fotograma.

### 2026-12-22 · ODD 3.3 · Ronda 2: PNG y preparación de LZ4

Debug SP, Vintage Story 1.22.7. `png.log` archivado junto a la referencia, con `Storage trial: PNG` en ambas entradas del mismo proceso. Resolución sin confirmar. Escaneo de unos 5 s en ambas entradas, 8665 registros sin daños ni vacíos y cero secciones solicitadas en la primera vista al 25 %.

| Entrada | Inicial 200 % | Primera al 25 % | Preparados | Vistas sin lecturas / total | Mediana / P95 | RSS / administrada / páginas al 25 % (MiB) |
|---|---:|---:|---:|---:|---:|---:|
| 00:35:33 | 281 ms | 172 ms | 6434 | 29 / 40 | 0 / 125 ms | 5233 / 2396 / 14,26 |
| 00:36:19 | 79 ms | 188 ms | 6412 | 43 / 54 | 0 / 188 ms | 7056 / 2610 / 16,76 |

Última muestra: 128 páginas (32,02 MiB), colas vacías, 133 reintentos y cero agotados. Sin errores de Atlas. Inventario final PNG: 38 166 528 B / 8665 chunks = 4404,68 B/chunk, 62 registros modificados y `quick_check` correcto. Al 25 % los tiempos son similares a Bitmap; al 200 % fueron mayores en ambas entradas. Dos entradas y diferentes recorridos no permiten atribuir la diferencia al formato.

**Nueva ejecución local conjunta** de `OptionalFormatTrial` con la referencia inicial y el protocolo de la ronda 1. Los tres formatos conservaron coordenadas, cobertura, píxeles y depósitos de los 8665 chunks tras reabrir.

| Formato | Base B/chunk | Payload B/chunk | Lectura completa | Inserción de 16, mediana / P95 |
|---|---:|---:|---:|---:|
| Bitmap | 8681,72 | 5114,97 | 169,00 ms | 9,168 / 10,906 ms |
| PNG | 4403,26 | 2556,28 | 270,18 ms | 9,194 / 10,645 ms |
| LZ4 | 4447,22 | 2808,94 | 144,45 ms | 8,882 / 10,118 ms |

LZ4 por chunk, `K4os.Compression.LZ4` 1.3.10, `L00_FAST`. Base compactada: 38 535 168 B. En el perfil aislado `test/lz4` tiene prioridad sobre `test/png` para el mismo propietario. Se mantienen las tres bases separadas. Pendiente verificar `Storage trial: LZ4` en dos entradas, comparar los tiempos en juego y decidir el formato.

### 2026-12-22 · ODD 3.3 · Ronda 3: LZ4 y elección del prototipo

Debug SP, Vintage Story 1.22.7, sin cambio de ejecución tras la ronda. `lz4.log` archivado junto a la referencia. Dos entradas en el mismo proceso con `Storage trial: LZ4`. Escaneos de unos 5 s, 8665 registros válidos en cada entrada. Resolución sin confirmar.

| Entrada | Inicial 200 % | Primera al 25 % | Preparados | Vistas sin solicitudes / total | Mediana / P95 | RSS / administrada / páginas al 25 % (MiB) |
|---|---:|---:|---:|---:|---:|---:|
| 00:41:08 | 187 ms | 171 ms | 6420 | 35 / 46 | 0 / 171 ms | 4975 / 3143 / 17,01 |
| 00:42:11 | 32 ms | 172 ms | 6409 | 80 / 87 | 0 / 63 ms | 5656 / 3079 / 16,76 |

Última muestra: 92 páginas (23,02 MiB), colas vacías, 128 reintentos y cero agotados. Sin errores de Atlas. Inventario final: 38 551 552 B / 8665 chunks = 4449,11 B/chunk, 57 registros cambiados y `quick_check` correcto.

**Comparación de las tres rondas.** Almacenamiento y lectura de la ejecución conjunta sobre la misma base inicial compactada. Los pares de tiempos en juego corresponden a entrada y reentrada. P95 por rango más próximo sobre todas las vistas finalizadas de cada formato.

| Formato | B/chunk | Lectura local | 200 % (ms) | 25 % (ms) | P95 / máximo (ms) | Vistas sin solicitudes / total |
|---|---:|---:|---:|---:|---:|---:|
| Bitmap | 8681,72 | 169,00 ms | 188 / 63 | 172 / 187 | 172 / 219 | 52 / 66 |
| PNG | 4403,26 | 270,18 ms | 281 / 79 | 172 / 188 | 172 / 312 | 72 / 94 |
| LZ4 | 4447,22 | 144,45 ms | 187 / 32 | 171 / 172 | 125 / 469 | 115 / 133 |

**Elección: LZ4 para el prototipo.** Reduce la base un 48,77 % frente a Bitmap. Cuesta 43,96 B/chunk más que PNG (+1,00 %) y reduce un 46,54 % el tiempo de lectura completa frente a PNG. La mediana de inserción de 16 chunks fue 8,882 ms, con diferencias pequeñas entre formatos. Los tres conservaron todos los datos.

Las seis primeras vistas al 25 % llegaron después del escaneo y solicitaron cero secciones. Los recorridos y la proporción de vistas atendidas desde caché difieren. El máximo de LZ4 ocurrió a las 00:41:24 con 171 secciones solicitadas al 25 %. Los máximos de páginas en vistas terminadas fueron 126, 128 y 112 respectivamente. El RSS es del proceso completo. No se puede concluir que LZ4 ahorre RAM ni atribuir el pico al códec. Pendiente repetir ese desplazamiento con cobertura idéntica, medir fotogramas y guardado incremental en juego y contrastar con vanilla según ODD 1.3 antes de fijar el formato de producción.

## 2026-12-22 · LZ4 por defecto, Setting 1.2.2 y ModDebug

Debug `0.1.0-dev.0`, bibliotecas de Vintage Story 1.22.7. `OptionalLocalSnapshotRoundTrip` en una copia temporal de `atlas-sp`, sin ventana ni GPU. Importación nueva, 697 chunks con las mismas coordenadas y píxeles, sin depósitos. Bases compactadas:

| Formato | B/chunk de base | B/chunk de datos binarios |
| --- | ---: | ---: |
| Vanilla | 12.323,26 | 11.264,00 |
| Atlas LZ4 | 4.624,90 | 3.709,89 |

Reducción del 62,47 % en la base. Lectura agrupada de 18 páginas, 21 repeticiones: mediana 16,89 ms y p95 24,58 ms. Una vista inicial al 25 %: 105,95 ms en frío; escaneo y preparación 32,88 ms; tras el escaneo 0,069 ms sin lecturas adicionales. Seis páginas preparadas ocuparon 1.574.592 B de búferes. Queda medir en juego la RAM del proceso, reapertura, fotogramas y guardado incremental con el diálogo compartido y el diagnóstico activado y desactivado.

## 2026-12-22 · Referencia vanilla del mundo nuevo (1.3 parcial)

Sin cambio de ejecución. Vintage Story 1.22.7, Debug SP, perfil habitual, 01:07–01:15. En ambas entradas el cliente activó solo `game`, `creative` y `survival`. Último mapa actualizado a las 01:15:49 (`cc02deab…`, 59.682.816 B antes de compactar). El SHA-256 del original se mantuvo idéntico. Los contadores del guardado del servidor corresponden al mundo; para medir el mapa se contaron las filas del cliente.

`OptionalLocalSnapshotRoundTrip`, Atlas `0.1.0-dev.0` Debug sobre copia temporal, 4.849 chunks con coordenadas y píxeles verificados, sin depósitos. Bases compactadas:

| Formato | B/chunk de base | B/chunk de datos binarios |
| --- | ---: | ---: |
| Vanilla | 12.304,05 | 11.264,00 |
| Atlas LZ4 | 4.467,67 | 2.919,89 |

Atlas redujo el espacio un **63,69 %**. Prueba de CPU sin ventana ni GPU, 113 páginas, 21 repeticiones: lectura completa individual de Atlas 501,01/509,29 ms (mediana/p95), agrupada 126,44/131,16 ms. Vista al 25 % (4.800 × 3.200 bloques): una carga con caché de páginas vacía tardó 315,06 ms, 320 consultas. En otra pasada, escaneo y preparación 176,15 ms, 34 páginas y 8,51 MiB de búferes; después, vista en 0,051 ms sin consultas. En 21 retornos desde detalle, cero consultas adicionales y 0,038/0,045 ms de CPU.

`client-debug.log` registró cuatro avisos de `MeshRef` sin liberar a las 01:14:25, antes de cargar la base del mapa a las 01:14:30. Se desconoce su impacto y origen. Para cerrar 1.3 faltan mediciones en pantalla en ambos tamaños de mundo: apertura, reapertura, navegación, fotogramas, RAM y guardado incremental del mapa. Los registros vanilla no permiten establecer una ventaja de velocidad en juego.

## 2026-12-22 · Plan de diagnóstico compartido

Sin cambio de ejecución en Atlas `0.1.0-dev.0`. Tras la limpieza del entorno, las cifras anteriores quedan como histórico. El [ODD de diagnóstico](../../../odd/seraph-diagnostics.md) establece dos mundos persistentes y un origen común para las pruebas comparables. Pendiente medir el coste del observador, apertura, zoom, RAM, guardado y B/chunk con los nuevos datos. Sin partida ejecutada ni nuevas muestras en esta tarea documental.

## 2026-12-23 · Cliente compartido

Atlas `0.1.0-dev.0`, compilación local con perfil `vanilla-sp`. F5 reutiliza la misma partida de SP. El formato de almacenamiento se conserva. Pendientes B/chunk, tiempos y RAM en ensayos controlados con idéntica cobertura inicial. Sin mediciones en juego.

## 2026-12-23 · Selección y edición de marcadores (SA-017)

Atlas `0.1.0-dev.0` Debug, `OptionalLocalSnapshotRoundTrip`, copias temporales de la referencia histórica SP de 201 chunks, mismos píxeles, bases compactadas con páginas de 4 KiB. Vanilla: 2.482.176 B (12.349,13 B/chunk); Atlas LZ4: 942.080 B (4.686,97 B/chunk; −62,05 %). El editor usa los comandos del juego y mantiene los estilos en memoria.

Antes del editor, el registro SP `atlas-diag` de las 13:03 mostró 5.273 chunks comprobados, 0 dañados, 100 capturas con reintentos agotados y 9 cambios pendientes al terminar el lote de guardado de las 13:09:25–13:09:31. La sesión seguía abierta. Pendientes latencia, memoria y validación visual del editor en SP y MP.

## 2026-12-23 · Diálogos nativos de marcadores (SA-018)

Atlas `0.1.0-dev.0` Debug. Se retira el editor de SA-017. El jugador indica que los iconos vanilla ya responden sin el retraso previo. Atlas solo coloca las ventanas nativas. Pendiente validar visualmente su posición en SP y MP; sin medición nueva de latencia en juego.

`OptionalLocalSnapshotRoundTrip`, copias de los mismos 201 chunks SP, píxeles verificados y bases compactadas a 4 KiB: vanilla 12.349,13 B/chunk frente a Atlas LZ4 4.686,97 B/chunk (−62,05 %).

## 2026-12-23 · Marcado automático y tamaño de iconos (SA-019)

Atlas `0.1.0-dev.0` Debug. El marcado automático se evalúa al pulsar la acción configurada. Para un objetivo admitido se consulta la lista sincronizada y se retienen solicitudes durante 15 s, con un intervalo mínimo de 750 ms. Queda por medir en partida la respuesta con listas extensas y con los mods externos.

`OptionalLocalSnapshotRoundTrip`, mismas copias de 201 chunks SP, compactadas a 4 KiB y con píxeles verificados: vanilla 2.482.176 B (12.349,13 B/chunk), Atlas LZ4 942.080 B (4.686,97 B/chunk; −62,05 %). Esta prueba mide almacenamiento de terreno.
