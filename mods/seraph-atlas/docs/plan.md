# Registro de diseño de Seraph Atlas

El [ODD de implementación](../../../odd/seraph-atlas.md) recoge el alcance vigente. Al cambiarlo, actualizar las tareas afectadas y añadir aquí una entrada fechada con el cambio y su motivo.

## Perfiles de información

**25/12/2026.** El [ODD de perfiles, terreno y capas](../../../odd/seraph-atlas-profiles-and-layers.md) reúne las decisiones de implementación y los criterios de aceptación para avanzar por etapas sin duplicar el seguimiento en el ODD principal.

**25/12/2026.** Vanilla+ será el perfil inicial. Separar la captura de la visualización permite cambiar de perfil sin perder observaciones anteriores. Los perfiles con nombre dependen de la renovación de Settings. Las funciones de administración y colaboración quedan fuera de la primera versión.

### Ajuste en Settings

En **Ctrl+Alt+O → Seraph Atlas → Cliente → General → Perfil de información**, ofrecer un selector, una frase que explique el perfil y un resumen de las funciones que cambiarán al aplicarlo. Usar el alcance global o por mundo que admita Settings. Mostrar el perfil activo en Capas con un acceso al ajuste.

El perfil determina qué información y automatizaciones ofrece Atlas. **Capas** elige qué elementos disponibles se dibujan en ese momento. **Estilo del terreno** cambia la apariencia (natural, monocromático, sepia, oscuro, contraste). Por ejemplo, un jugador puede elegir Vanilla, aplicar monocromático y seguir viendo sus marcadores en color sin revelar yacimientos. Un filtro que distingue materiales o calcula pendientes requiere los mismos permisos que la capa correspondiente.

### Presets propuestos

Cada columna indica funciones disponibles, incluidas las previstas. «Sí» permite activarlas; no obliga a dibujarlas simultáneamente. Las filas relativas a datos del juego respetan siempre sus permisos y ajustes.

| Función | Vanilla | Vanilla+ | Explorador | Erudito |
| --- | :---: | :---: | :---: | :---: |
| Terreno conocido, jugador, marcadores manuales y puntos de prospección del juego | Sí | Sí | Sí | Sí |
| Filtros de color, tamaño y contraste de iconos, personalización de la flecha | Sí | Sí | Sí | Sí |
| Buscar marcadores propios, centrar, navegar a coordenadas permitidas y usar cuadrícula | — | Sí | Sí | Sí |
| Ocultar nieve y ajustar su opacidad | — | Sí | Sí | Sí |
| Translocadores descubiertos, recorridos, distancias y antigüedad de visitas | — | — | Sí | Sí |
| Altitud, curvas de nivel, pendiente y relieve calculado | — | — | Sí | Sí |
| Temperatura y viento locales observados | — | — | Sí | Sí |
| Resúmenes de prospección propia por chunk y filtros de muestras propias | — | — | Sí | Sí |
| Arcilla, turba, yacimientos superficiales, fertilidad, suelos y especies vegetales | — | — | — | Sí |
| Roca subyacente, fronteras geológicas y profundidad de roca | — | — | — | Sí |
| Clima regional, precipitación, densidad forestal y aptitud agrícola | — | — | — | Sí |
| ProspectTogether autorizado, comparación de muestras y estimaciones diferenciadas | — | — | — | Sí |
| Marcado automático de recursos y búsqueda de zonas favorables | — | — | — | Sí |

**Personalizado** permite partir de una copia de cualquier preset y cambiar cada permiso por grupo o función. Ejemplo: Explorador con geología, sin fertilidad ni marcas automáticas. Conservar esa copia al alternar entre presets. Ofrecer «Restablecer desde…» con confirmación. Las acciones que crean marcadores o comparten datos requieren activación expresa incluso en Erudito.

### Comportamiento y compatibilidad

- Usar Vanilla+ en instalaciones nuevas. Al migrar una configuración existente, conservar sus preferencias en Personalizado y mantener desactivadas las nuevas ayudas hasta que el jugador las elija. Informar de las nuevas funciones que se incorporen a los presets.
- Recordar visibilidad, selección y opacidad por perfil. Al cambiar, retirar de ambas vistas las capas no permitidas, sus leyendas, estadísticas bajo el cursor, resultados de búsqueda, atajos y automatizaciones. Conservar los ajustes inactivos para recuperarlos al regresar. El mapa base, los marcadores ya creados y las muestras del juego siguen perteneciendo al mismo mundo y jugador.
- Respetar primero permisos del servidor, después disponibilidad real de datos y finalmente preferencias del jugador. Erudito ofrece todo lo autorizado y observado. Las zonas desconocidas permanecen sin datos. Distinguir datos observados, compartidos y estimaciones. Atlas solo controla su integración con otros mods.
- Capturar y guardar los datos cartográficos autorizados de las zonas exploradas aunque la capa esté oculta o el perfil la excluya. Priorizar la superficie y procesar la geología con trabajo acotado. Al cambiar de perfil, mostrar lo ya registrado sin revisitar el terreno. Solo los datos ausentes requieren nuevas observaciones. La captura local no activa automatizaciones ni envíos.
- Mantener separados los perfiles de información, la identidad de almacenamiento y los `Profiles` actuales de `AtlasClientConfig`, que definen estilos de marcadores. Diagnóstico, migración, copias y restauración quedan fuera de los presets.

### Orden de trabajo

1. Definir una lista común de funciones con identificador estable, categoría, descripción, presets, fuente de datos y dependencias. Clasificar primero las funciones existentes. Cada nueva capa declarará estos datos antes de incorporarse a Settings y Capas.
2. Incorporar el selector, Personalizado y la migración. Aplicar la selección a las dos vistas, consultas y automatizaciones. Verificar la continuidad de la captura al cambiar de perfil.
3. Añadir estilos de color y separación de nieve. Conservar altura y clasificación superficial donde haga falta, con medición de almacenamiento y rendimiento.
4. Incorporar topografía, geología y mejoras de prospección. Después evaluar fertilidad, vegetación, clima regional y análisis combinados según los datos disponibles.
5. Añadir combinaciones visuales guardadas como «Minería», «Agricultura» y «Construcción». Solo podrán activar capas permitidas por el perfil de información vigente.

### Roadmap posterior a la primera versión

| Hito | Alcance | Dependencia |
| --- | --- | --- |
| Perfiles personalizados con nombre | Crear, duplicar, renombrar, seleccionar y eliminar varios perfiles. Conservar la copia Personalizado existente. | Renovación de la UI/UX de Settings. |
| Administración multijugador | Permitir al administrador restringir funciones de Atlas, incluida la captura y consulta de geología y yacimientos. Las restricciones prevalecen sobre cualquier preset. | Política de servidor y compatibilidad con clientes y servidores sin esta extensión. |
| Colaboración | Compartir marcadores y lecturas de prospección de forma voluntaria, con destinatarios y permisos explícitos. | Administración multijugador y control de acceso. |
| Sincronización de dos perfiles | Vincular dos perfiles con consentimiento, delimitar los datos sincronizados y permitir desvincularlos. | Identidad estable, permisos y resolución de conflictos. |

## Alcance de implementación propuesto

Las prioridades son reducir el tamaño del mapa en disco, acelerar su guardado y evitar pausas al entrar al mundo o abrir el mapa. La primera entrega debe permitir medir estas mejoras en un mundo ya explorado.

### Guardado persistente y reapertura del mundo

Atlas sustituirá el guardado de la cartografía explorada. El objetivo es mantener una sola copia activa del mapa por mundo y perfil, reutilizable entre sesiones. El guardado de la partida y sus chunks seguirá a cargo del juego.

| Momento | Comportamiento previsto |
| --- | --- |
| Primera entrada | Mostrar la advertencia antes de activar Atlas. Si existe cartografía vanilla, migrarla y verificar su única copia de retorno. Si el mundo empieza con Atlas, registrar que no había mapa previo. |
| Durante la partida | Agrupar cambios y guardar solo las regiones modificadas. Confirmar juntos los datos y su entrada en el índice. Evitar que el sistema original siga escribiendo una segunda copia del terreno tras activar Atlas. |
| Salida del mundo | Completar las escrituras pendientes y cerrar el índice. Si no hubo cambios, no volver a comprimir ni reescribir regiones. |
| Siguiente entrada | Abrir el índice del mundo y perfil correspondientes. Leer de la caché persistente solo las teselas necesarias alrededor de la posición actual del jugador. Con la caché vigente, mostrar el minimapa sin muestrear chunks ni regenerar imágenes. |
| Primera apertura del mapa | Reutilizar esas teselas en memoria y pedir al disco únicamente las que falten para la vista. No repetir la migración ni reconstruir el índice en cada sesión. |

La carga de un chunk conocido no implica que haya cambiado. Comprobar su vigencia sin volver a dibujarlo por defecto. Si faltan datos, hay daños o se detectan cambios, recuperar solo la región afectada desde una copia válida o al cargar sus chunks. Tras un cierre inesperado, conservar la última versión confirmada y revisar las escrituras interrumpidas.

La cartografía persistente conserva la exploración entre sesiones. El límite de memoria solo expulsa bitmaps de RAM; nunca elimina del disco la única copia de una zona explorada.

### Advertencia y consentimiento

Mostrar antes de activar Atlas en cada mundo, tanto nuevo como existente, y repetir la consecuencia antes de volver a vanilla:

> **Volver al mapa original implica perder la exploración posterior a la activación de Atlas.**
>
> Atlas desactivará el guardado del terreno en el mapa original. Si vuelves a vanilla, solo verás las zonas que ya figuraban en el mapa al migrar. Si empezaste el mundo con Atlas, volverás a un mapa sin exploración previa. Tendrás que recorrer de nuevo las zonas que falten para que aparezcan.
>
> El terreno generado, tus construcciones y el progreso de la partida se conservan. La copia solo protege el mapa anterior. Para recuperarlo, usa «Volver al mapa original» antes de desinstalar Atlas.

Ofrecer **Activar Atlas** y **Seguir con vanilla**. Sin aceptación explícita, conservar el guardado vanilla sin cambios. Si no se puede desactivar su escritura de forma segura, cancelar la activación.

### 1. Preparar el mapa durante la partida

1. Cuando se cargue un chunk sin cartografía vigente o cambie su superficie, copiar solo los datos necesarios para dibujarla. Agrupar cambios repetidos de la misma zona y limitar el trabajo por fotograma.
2. Dividir el mapa en imágenes cuadradas (teselas) compartidas por el mapa y el minimapa. Actualizar solo las partes afectadas. Mantener sin explorar las áreas sin datos, incluso dentro de una tesela parcial.
3. Dibujar sobre bitmaps en memoria y usar LZ4 sin pérdida por chunk en el prototipo. Hacer el dibujo sobre copias de datos, la compresión y la escritura en segundo plano, con una cola limitada. Descartar resultados anteriores a la última actualización de la zona.
4. Guardar por mundo y perfil un índice de coordenadas, escala y versión. [Componer mundo, depósitos y marcadores por capas](layers.md) en ambas vistas, sin guardar una imagen por combinación ni recomprimir el terreno al mover un marcador.
5. Al descargar un chunk, conservar su mapa guardado y liberar los bitmaps menos recientes según el límite de memoria. Una zona pendiente de guardar solo se descarta tras confirmar la escritura.

### 2. Abrir sin recorrer el mundo

- Mostrar la interfaz y reutilizar de inmediato el terreno disponible en el minimapa. Solicitar primero el centro visible, después los bordes. Mantener el control del zoom y el desplazamiento durante la carga.
- Leer y descomprimir únicamente las teselas necesarias para la vista y su escala. Al alejar el zoom, usar vistas reducidas preparadas de forma incremental. Contabilizar su espacio adicional.
- Cancelar solicitudes que pierdan prioridad al cerrar o mover el mapa. Limitar las actualizaciones gráficas por fotograma. La apertura nunca espera a que terminen una migración, una copia o la compresión del mapa completo.

### 3. Migrar mundos existentes

La migración será una acción explícita y reanudable. Es la única ruta prevista para importar zonas históricas sin volver a visitarlas.

1. **Inspección de solo lectura.** Identificar el mapa explorado disponible y comprobar qué datos se pueden recuperar de los chunks guardados. Un chunk generado por el servidor no acredita que el jugador lo haya explorado. Respetar la visibilidad de cada jugador y los permisos del servidor.
2. **Vista previa.** Informar de la cobertura recuperable, datos ausentes, formato de origen y espacio temporal estimado, incluida la copia. Si no hay una fuente compatible, conservar el original y completar el mapa al volver a recorrer el mundo.
3. **Respaldo previo.** Crear un único respaldo del mapa vanilla por mundo y perfil en el momento de migrar. Preferir compresión sin pérdida si reduce el tamaño; si no aporta ahorro, conservar la copia sin comprimir. Probar la restauración en una ubicación temporal y comparar el contenido con el origen. Si falla, detener la migración. No modificar los archivos del mundo.
4. **Conversión por lotes.** Escribir en un destino provisional y registrar el avance por región. Permitir pausa, cancelación y reanudación sin duplicados. No generar chunks ni sobrescribir datos más recientes de la partida. Si solo se recupera la imagen, marcar los filtros sin datos como desconocidos hasta la próxima visita.
5. **Validación y activación.** Comparar cobertura y posiciones de referencia, verificar los archivos y comunicar las zonas omitidas. Ante corrupción, interrupción o falta de espacio, mantener activo el mapa anterior. Confirmar que el origen sigue coincidiendo con el respaldo. Tras validar y confirmar la conversión, desactivar la escritura vanilla y retirar los datos de terreno originales redundantes solo si pueden separarse sin afectar a otras capas. Mantener únicamente el respaldo verificado como punto de retorno.

### 4. Volver al mapa original

El respaldo vanilla queda fijo en la fecha de migración. No actualizarlo al explorar, cerrar la partida o reiniciar el juego. No crear copias periódicas ni exportar la exploración nueva a vanilla.

1. Mostrar la fecha del respaldo o indicar que el mundo empezó sin mapa vanilla. Repetir la advertencia y pedir confirmación. Cancelar mantiene Atlas activo.
2. Validar mundo, perfil, integridad y espacio disponible. Restaurar la copia en una ubicación temporal. Si el mundo empezó con Atlas, preparar el inicio de un mapa vanilla vacío. Distinguir este caso de un respaldo perdido o dañado: ante un fallo, mantener Atlas activo y avisar al jugador.
3. Reactivar el guardado vanilla únicamente tras completar el cambio. Verificar que el mapa original abre y vuelve a registrar la exploración. No borrar automáticamente la cartografía de Atlas ni sobrescribir un mapa vanilla modificado externamente.

El alcance se limita a la migración desde vanilla y su respaldo de retorno. Se excluye el intercambio manual de archivos de Atlas.

### 5. Cómo comprobar la mejora

Comparar el mapa original y Atlas en el mismo equipo, mundo, zona, zoom y recorrido. Repetir en un mundo pequeño y otro muy explorado, tanto al iniciar la partida como al reabrir el mapa.

| Objetivo | Medida y criterio de aceptación |
| --- | --- |
| Menor pausa | Medir desde la pulsación hasta que se puede interactuar, hasta ver el centro y hasta completar la vista. Reducir el tiempo hasta la interacción y el peor fotograma de apertura sin retrasar la primera vista útil. |
| Menor peso | Comparar bytes totales del mapa activo y por área explorada equivalente, incluyendo índices, filtros y escalas reducidas. Exigir menos espacio con la misma cobertura y detalle. |
| Guardado incremental | Comparar tiempo y bytes escritos al recorrer la misma ruta y salir del mundo. Repetir sin cambios: cero teselas reescritas y ninguna escritura paralela del mapa de terreno original. |
| Reentrada al mundo | Cerrar el juego y volver a entrar con la caché vigente. Medir hasta el primer minimapa útil y comprobar que se lee solo la zona visible, con cero muestreos y cero teselas regeneradas para mostrarla. Repetir con una tesela dañada y comprobar que la recuperación queda localizada. |
| Fluidez | Registrar memoria máxima, fotogramas más lentos y longitud de la cola al explorar, mover el mapa y cambiar el zoom. Comprobar que la memoria se estabiliza y que el trabajo de apertura depende de la vista visible. |
| Recuperación | Interrumpir una migración y reanudarla. Restaurar una copia en limpio y comparar cobertura, marcadores y capas. Rechazar copias truncadas o de otro mundo sin alterar el mapa activo. |
| Retorno a vanilla | Migrar con una zona A explorada, explorar B en Atlas y reiniciar. Verificar que sigue habiendo un solo respaldo inalterado. Al volver a vanilla debe aparecer A, pero B solo tras revisitarla. Comprobar que las construcciones en B siguen intactas. Repetir desde un mundo nuevo sin mapa previo. |

## Decisiones pendientes

| Tema | Qué falta concretar |
| --- | --- |
| Render | Validar LZ4 frente a vanilla en mundos de distinto tamaño, medir escalas y tamaño de tesela y evaluar por separado el formato de respaldo. |
| Migración | Verificar en partidas reales qué formatos, versiones y datos de exploración son accesibles en local y multijugador. |
| Sustitución del guardado | Identificar cómo desactivar exclusivamente la escritura original del terreno cartográfico sin afectar a marcadores, otras capas ni datos del mundo. Verificar cómo detectar cambios entre sesiones, incluidos los realizados por otros jugadores. |
| Rendimiento | Fijar presupuestos de tiempo por fotograma, memoria y disco a partir de las mediciones del mapa original. |
| Terreno | Validar la fidelidad del relieve y la detección de depósitos con los datos de superficie que recibe el cliente. |
| Multijugador | Comprobar en servidor dedicado los permisos de mapa, los datos disponibles en cliente y la sincronización de las capas vanilla. |

## Historial

### 2026-12-22 · Formato de terreno del prototipo

Elegimos LZ4 por chunk para el prototipo tras [comparar Bitmap, PNG y LZ4](performance.md) con 8665 chunks idénticos y dos entradas por formato. PNG ocupa un 1 % menos, pero LZ4 redujo el tiempo de lectura completa de 270,18 a 144,45 ms. El perfil de diagnóstico conserva las copias por separado. La decisión de producción queda condicionada a la referencia vanilla de ODD 1.3.

### 2026-12-21 · Etapas de implementación

El [ODD](../../../odd/seraph-atlas.md) ordena la primera entrega en siete etapas. La persistencia, el render y las pruebas de dominio pueden avanzar mientras se valida el aislamiento de `chunks`. La activación requiere superar las comprobaciones de aislamiento, recuperación y reapertura. La prospección y las integraciones quedan para después de la primera entrega.

### 2026-12-21 · Render propio y muestreo inicial

Seraph Atlas desarrollará su propio render para el mapa y el minimapa. FastMap se utilizó exclusivamente como referencia de análisis. La primera etapa usará los datos de chunks cargados que recibe el cliente mediante la API de Vintage Story, sin integrar FastMap ni Terrain Sampler. Las [capas ambientales futuras](layers.md#capas-ambientales-futuras) quedan fuera del alcance inicial. Se aplaza cualquier decisión sobre integrar o bifurcar Terrain Sampler.

### 2026-12-21 · Viabilidad técnica

El [análisis de la API, FastMap y Terrain Sampler](feasibility.md) propone probar la sustitución temprana de `chunks` en cliente, manteniendo la sincronización vanilla de marcadores y prospección. La activación queda condicionada a verificar el consentimiento, el aislamiento del guardado y la recuperación. Medir por separado el tamaño de escritura por chunk y el tamaño de página de dibujo.

### 2026-12-21 · Interfaz de estilo vanilla

La [galería de interfaz](ui/README.md) reúne seis maquetas de estilo vanilla y ocho referencias originales. El [mapa](ui/atlas-1-vanilla.png) combina relieve de atlas físico, iconos con borde negro y buscador centrado. En [Capas](ui/atlas-2-vanilla.png), arcilla y turba se pueden activar por separado y comparten el control de opacidad de «Depósitos» (40 % en la maqueta).

Vanilla controla los [marcadores superpuestos](ui/atlas-5-vanilla.png), sus iconos, selección y operaciones. Atlas solo ajusta la presentación de los diálogos originales. Validar en ventanas pequeñas que se conserve el encuadre.

### 2026-12-21 · Alta rápida y escala de prospección

En el [editor](ui/atlas-6-vanilla.png), «Recordar en Recientes» permite guardar una combinación de nombre, icono y color independientemente de «Fijado». [Nuevo marcador](ui/atlas-7-vanilla.png) muestra una lista desplazable ordenada por último uso confirmado. Guardar conserva el filtro y el encuadre.

La vista de [prospección](ui/atlas-3-vanilla.png) reúne el selector de mineral y las muestras. En «Todo», el color de cada punto indica la concentración media y los chunks analizados usan un tono neutro al 30 % de opacidad. Las estadísticas en ‰ se consultan al pasar el cursor, sin seleccionar ni resaltar el chunk. Falta validar en el juego los umbrales de la escala fija de rojo oscuro a verde.

### 2026-12-21 · Composición por capas

Se incorpora el boceto de mundo, depósitos e iconos con áreas invisibles de selección. Se comparará el repintado completo de marcadores visibles con el repintado local para resolver solapamientos. Quedan previstas las capas de roca subyacente y conexiones de translocadores. El filtrado de nieve acumulada y ruido visual queda sujeto a mediciones.

### 2026-12-21 · Retorno a vanilla limitado al momento de migración

Se exige consentimiento antes de anular el guardado cartográfico vanilla. Se conserva una única copia del mapa anterior, comprimida cuando ahorre espacio. Volver a vanilla recupera exclusivamente la exploración previa a Atlas. Los mundos iniciados con Atlas carecen de cartografía anterior.

### 2026-12-21 · Guardado incremental entre sesiones

El almacén de Atlas pasa a ser el guardado principal previsto para el terreno del mapa. Se añade como criterio de aceptación que, al volver a entrar al mundo sin cambios, el minimapa se abra desde disco sin recalcular el terreno.

### 2026-12-21 · Apertura, almacenamiento y migración

Se priorizan la pausa de apertura y el tamaño en disco. Se propone una caché compartida por zonas, migración voluntaria de cartografía existente y respaldo comprimido verificable para conservar la exploración previa.

### 2026-12-21 · Propuesta inicial

Se limita el prerender a zonas que se cargan en partida para evitar trabajo fuera de la exploración. Se propone pintar los iconos sobre el mapa para evitar desfases al moverse. La primera revisión de la interfaz incluye filtros de arcilla y turba; las integraciones externas y la prospección quedan para fases posteriores.
