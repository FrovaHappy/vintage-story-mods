# Task: Seraph Atlas — perfiles, terreno y capas de información

- **Origen:** `mods/seraph-atlas` · `seraphatlas` · [ODD principal](seraph-atlas.md)
- **Estado:** `in-progress` · planificación; implementación pendiente
- **Archivos clave:** [código de Atlas](../mods/seraph-atlas/src/), [pruebas](../tests/SeraphAtlas.Tests/), [traducciones](../mods/seraph-atlas/assets/seraphatlas/lang/), [diseño](../mods/seraph-atlas/docs/plan.md#perfiles-de-información), [capas](../mods/seraph-atlas/docs/layers.md), [rendimiento](../mods/seraph-atlas/docs/performance.md)

## Objetivo y alcance

Permitir que cada jugador elija cuánta información ofrece Atlas, desde la exploración vanilla hasta el análisis del territorio. Compartir una única cartografía entre mapa y minimapa, perfiles y estilos. Conservar los mapas existentes y completar los datos nuevos al explorar. Trabajar en el cliente con terreno conocido, datos recibidos y permisos vigentes.

Este ODD dirige la ampliación de las capas. El ODD principal conserva la integración del mapa, migración de la cartografía vanilla, compatibilidad y publicación. Las etapas 1–8 forman el primer recorrido funcional. Las ampliaciones de la etapa 9 se entregan por separado.

## Decisiones de diseño

### Perfil, estilo y visibilidad

1. **Perfil de información:** habilita funciones. Se selecciona en **Ctrl+Alt+O → Seraph Atlas → Cliente → General**.
2. **Estilo del terreno:** modifica el aspecto de la base. Monocromático conserva el color de los marcadores, las muestras y las capas temáticas.
3. **Capas:** controla la visibilidad, el filtro y la opacidad de las funciones habilitadas. Un perfil con acceso a todas las capas puede mostrar únicamente una.

Cada preset incluye las capacidades del anterior. La [matriz detallada](../mods/seraph-atlas/docs/plan.md#presets-propuestos) define la asignación por función.

| Perfil | Capacidades que incorpora | Ejemplo de aceptación |
| --- | --- | --- |
| Vanilla | Terreno, jugador, puntos de prospección originales, marcadores manuales y ajustes puramente visuales. | Monocromático conserva los puntos del juego sin revelar fertilidad ni destacar yacimientos. |
| Vanilla+ | Búsqueda de marcadores, navegación a coordenadas permitidas, cuadrícula y control de nieve. | Ocultar nieve conserva el relieve y los colores naturales sin etiquetas de recursos. |
| Explorador | Translocadores descubiertos, recorridos, distancias, topografía, meteorología local y resúmenes de prospección propia. | Consultar pendientes y muestras propias sin mostrar la roca subyacente. |
| Erudito | Geología, recursos, fertilidad, vegetación, clima regional, datos compartidos autorizados y análisis avanzados. | Combinar geología y prospección sin activar automáticamente la creación de marcadores. |
| Personalizado | Copia editable e independiente de cualquier preset. | Partir de Explorador, añadir geología y mantener desactivados fertilidad y marcado automático. |

Usar Vanilla+ en instalaciones nuevas. Migrar ajustes existentes a Personalizado conservando las ayudas que ya utilizaba el jugador. Dejar las nuevas ayudas opcionales desactivadas en esa copia. Conservar el alcance global y por mundo de Settings. Requerir confirmación al reemplazar Personalizado y consentimiento expreso para acciones que crean marcadores o comparten información.

### Datos y permisos

- Definir por función un identificador estable, grupo, texto localizado, perfiles, fuente, dependencias y coste de captura. Separar estos identificadores de `AtlasClientConfig.Profiles`, que configura estilos de marcadores, y de `AtlasIdentity`, que identifica la cartografía.
- Aplicar permisos del servidor, disponibilidad de la fuente y perfil antes de consultar o presentar información. Aplicar después los controles de visibilidad. Respetar las restricciones de coordenadas y mapa. Atlas controla únicamente sus propias vistas e integraciones.
- Diferenciar observación propia, dato compartido, estimación y ausencia de información. Un valor desconocido nunca equivale a cero. No solicitar ni generar chunks al mover el mapa.
- Capturar y persistir los datos cartográficos autorizados, incluida la geología, con cualquier perfil y aunque la capa esté oculta. Priorizar superficie y acotar el trabajo secundario. Al cambiar de perfil, conservar los resultados de captura válidos y descartar los dibujos obsoletos. No duplicar ni reescribir la cartografía por el cambio.
- La captura depende de los permisos vigentes y de los datos recibidos para terreno explorado. Solo la presentación, las consultas del jugador y las automatizaciones dependen además del perfil. La captura no autoriza envíos, creación de marcadores ni seguimiento voluntario de recorridos.
- Mantener separados los datos persistentes y las imágenes derivadas. Orden de dibujo: superficie y relieve → nieve → filtro visual → geografía, geología y ambiente → recursos → prospección → translocadores → marcadores y jugador → interfaz.

## Checklist

### 1. Catálogo y reglas de acceso

`AtlasSettings.cs`, `AtlasSystem.cs`, `AtlasLayout.cs`, `AtlasMarkers.cs`, `AtlasTerrainLayer.cs`.

- [ ] Inventariar las funciones actuales y asignar cada una a la matriz, incluidos atajos, información al cursor, marcadores automáticos y consultas a integraciones.
- [ ] Escribir primero pruebas de dominio para la matriz completa, dependencias, permisos revocados, fuentes ausentes y funciones desconocidas. Una clave sin clasificar no concede acceso.
- [ ] Resolver en el dominio por separado la autorización de captura y la de presentación. Probar que ocultar una capa o cambiar de preset mantiene la captura autorizada y que revocar permisos impide incorporar resultados pendientes afectados.
- [ ] Comprobar que un filtro que resalta recursos exige el permiso del recurso aunque se presente como estilo visual.

### 2. Settings y cambio de perfil · requiere 1

`AtlasSettings.cs`, `AtlasSystem.cs`, `MapControls.cs`, `MapNavigation.cs`, `MapSurvey.cs`.

- [ ] Añadir el selector, descripción, resumen de cambios, acceso desde Capas, copia editable y restauración con confirmación. Mantener separados los ajustes de diagnóstico y migración.
- [ ] Probar instalación nueva, migración repetida sin pérdida, herencia global, dos mundos SP y reconexión MP. Preservar los estilos de iconos y la visibilidad y opacidad de prospección existentes.
- [ ] Recordar por perfil visibilidad y opacidad. Mantener temporal la selección de mineral. Cerrar paneles incompatibles y retirar leyendas, consultas y zonas interactivas al cambiar.
- [ ] Verificar Erudito → Vanilla → Erudito con mapa abierto y tras reiniciar. Recuperar los ajustes previos sin duplicar mapas, crear marcadores ni perder muestras. Repetir con minimapa y cambios de permisos.
- [ ] Explorar una zona en Vanilla+ con las capas avanzadas ocultas, salir de la zona, reiniciar y elegir Erudito. Consultar geología, fertilidad y depósitos ya registrados sin recargar sus chunks. Mantener desconocidas las columnas nunca observadas.

### 3. Estilos visuales · requiere 2

`MapStyle.cs`, `Surface.cs`, `AtlasPage.cs`, `MapGrid.cs`, `TerrainTextures.cs`.

- [ ] Sustituir el interruptor aislado de sepia por un selector de estilo independiente de la capa ambiental. Incluir natural, monocromático, sepia, desaturado, oscuro y alto contraste.
- [ ] Añadir intensidad, brillo, contraste y saturación con vista previa y restablecimiento. Conservar transparencia, píxeles desconocidos y colores de capas e iconos.
- [ ] Comparar composición de páginas visibles en CPU y transformación de color en GPU. Medir latencia al ajustar controles, subidas de textura y memoria antes de elegir la ruta de dibujo.
- [ ] Probar sobre terreno observado e importado: natural → filtro → natural recupera exactamente los píxeles iniciales, sin lecturas de bloques ni escrituras de terreno.

### 4. Superficie limpia y nieve · requiere 3

`ClientSurface.cs`, `Surface.cs`, `AtlasModel.cs`, `AtlasStore.cs`, `AtlasPage.cs`.

- [ ] Definir registros opcionales versionados y cobertura válida por columna. Leer mapas anteriores sin conversión destructiva. Mantener la imagen histórica cuando falte información para separar la nieve.
- [ ] Resolver variantes nevadas mediante `notSnowCovered` y atravesar capas superficiales de nieve con descenso acotado en bloques cargados. Conservar inicialmente nieve compacta, hielo y glaciares. Preservar la observación previa si falta la columna inferior.
- [ ] Calcular relieve con alturas limpias, incluidos bordes norte y oeste y vecinos afectados. Guardar cobertura en cuatro niveles, omitir máscaras vacías y actualizar solo la nieve cuando la base siga intacta.
- [ ] Incorporar visibilidad y opacidad. Probar una nevada y un deshielo sobre suelo, caminos, cultivos, techos, hielo y límites de chunk. Verificar que una modificación real bajo nieve actualiza la base al observarla.

### 5. Altura, materiales y topografía · requiere 4

- [ ] Persistir altura observada y clasificación superficial con cobertura independiente. Comparar alturas relativas y absolutas, con representación sin pérdida para desniveles grandes. Separar altura observada de altura de generación.
- [ ] Derivar altitud, curvas de nivel, pendiente, orientación de laderas y sombreado. Usar vecinos válidos y recalcular bordes al completar huecos. Distinguir relieve del suelo de vegetación o construcciones cuando la fuente lo permita.
- [ ] Añadir monocromático selectivo, estilo topográfico y cartográfico según los datos y permisos disponibles. Mantener el filtro básico sobre zonas históricas sin clasificación.
- [ ] Probar llanura, escalón, valle, costa y borde entre páginas a varios niveles de zoom. Verificar continuidad y ausencia de lecturas inventadas.

### 6. Geología · requiere 4; comparte alturas con 5

- [ ] Buscar la primera roca natural válida por columna desde la superficie observada. Usar la altura de generación como referencia solo cuando se conserve el resultado de la búsqueda. Acotar el trabajo por ciclo, con prioridad inferior a la captura de superficie.
- [ ] Procesar únicamente bloques disponibles. Si falta un tramo necesario, dejar la columna sin confirmar y reintentar durante futuras observaciones. No interpretar la primera roca encontrada como una columna estratigráfica completa.
- [ ] Guardar códigos estables de roca en una paleta local, índices, cobertura y profundidad observada. Separar colores configurables y lista de exclusiones. Probar rocas de mods, códigos ausentes y paletas de distinto tamaño.
- [ ] Añadir opacidad, selección múltiple, leyenda interactiva, fronteras y detalle al cursor. Recolorear sin volver a sondear el terreno.
- [ ] Comparar con columnas conocidas bajo tierra, vegetación, océano, cueva y construcciones. Medir lecturas por columna, tiempo por chunk, cola pendiente y bytes por chunk.

### 7. Prospección · requiere 2; combinación geológica tras 6

`Survey.cs`, `MapSurvey.cs`, `tests/SeraphAtlas.Tests/ProspectingTests.cs`.

- [ ] Validar los puntos nativos, búsqueda, desplazamiento, selección de mineral, trazas, lecturas en ‰ y persistencia de opacidad y visibilidad. Contrastar el gradiente con el factor relativo del juego en cada umbral.
- [ ] Conservar todas las muestras propias. Mantener «Última» como resumen predeterminado y añadir máximo, mínimo, promedio por mineral y solo puntos. Mostrar método y número de muestras. Probar eliminación y sustitución de lecturas.
- [ ] Diferenciar sin analizar, analizado sin el mineral seleccionado, trazas y lectura positiva. Añadir leyenda, filtros de concentración y procedencia, selección múltiple y búsqueda de muestras destacadas.
- [ ] Actualizar las lecturas autorizadas de ProspectTogether con el panel abierto. Respetar entradas ocultas, prioridad local y ausencia de posición exacta. Evitar duplicar su capa y distinguir los tonos aproximados.
- [ ] Probar geología y prospección simultáneas sobre fondo monocromático. Al pasar a Vanilla conservar únicamente los puntos originales y sus interacciones.

### 8. Validación del primer recorrido · requiere 1–7

- [ ] Recorrer cada preset en SP y MP con mapa nuevo e importado. Probar permisos restringidos, cambio de mundo, reconexión, escala de interfaz alta, zoom, minimapa y pérdida de una fuente opcional.
- [ ] Comparar en copias equivalentes apertura fría y repetida, desplazamiento, uso de memoria, carga gráfica, escrituras durante nieve y almacenamiento con capas activas e inactivas. Registrar por separado base, capas opcionales y total en B/chunk.
- [ ] Comparar el mismo recorrido en Vanilla+ y Erudito. Verificar cobertura registrada equivalente con permisos idénticos y medir el coste de la captura en segundo plano con las capas ocultas.
- [ ] Confirmar que desactivar ayudas elimina su información de pantalla, búsquedas y acciones sin destruir datos. Verificar que las funciones propias de otros mods siguen bajo su control.

### 9. Ampliaciones independientes

- [ ] **Recursos y agricultura:** fertilidad, tipos de suelo, cobertura arbórea, especies, frutales, cultivos, juncos, resina e indicios superficiales observados. Separar recursos observados de estimaciones de prospección.
- [ ] **Agua y ambiente:** profundidad conocida, costas, hielo, temperatura y viento locales, clima regional, precipitación, bosque y matorral. Validar fuente, unidades, vigencia y cobertura antes de habilitar cada lectura.
- [ ] **Navegación:** historial de recorridos voluntario, antigüedad de visitas, distancias, superficies, rutas, caminos y referencias al hogar. Distinguir una visita de una actualización en segundo plano.
- [ ] **Análisis de Erudito:** comparar áreas y mostrar cobertura válida, distribuciones de roca y fertilidad, aptitud agrícola y terreno apto para construir. Publicar criterios y excluir celdas desconocidas del cálculo.
- [ ] **Estimaciones de prospección:** ofrecer interpolación opcional identificada, con distancia máxima y mínimo de muestras. Mantener transparentes las regiones sin respaldo suficiente.
- [ ] **Presentación:** pergamino, tinta, cianotipo, paletas accesibles y estilos guardados de minería, agricultura, construcción y navegación. Aplicar solo las capas que permita el perfil vigente.

## Roadmap posterior a la primera versión

Estas tareas quedan fuera del cierre inicial. Véanse las [dependencias del roadmap](../mods/seraph-atlas/docs/plan.md#roadmap-posterior-a-la-primera-versión).

- [ ] Tras la renovación de la UI/UX de Settings, permitir varios perfiles personalizados con nombre. Migrar la copia editable inicial conservando ajustes y alcance por mundo.
- [ ] Añadir restricciones administrables por servidor para captura, consulta y acciones. Aplicarlas al conectarse y al cambiar permisos, incluso con Erudito o Personalizado y datos locales anteriores.
- [ ] Incorporar intercambio voluntario de marcadores y prospección. Validar remitente, destinatarios y permisos. Conservar procedencia y evitar duplicados; probar revocación y reconexión.
- [ ] Incorporar sincronización entre dos perfiles. Definir el alcance de los datos al vincularlos, resolver ediciones simultáneas y permitir desvinculación sin mezclar cartografías de identidades distintas.

## Cierre de cada etapa

- [ ] Trabajar por bloques verificables, con pruebas de dominio previas y comprobación funcional del dibujo y los controles. Marcar cada tarea al satisfacer sus criterios y mantener abiertas las comprobaciones en juego pendientes.
- [ ] Para funciones visibles, actualizar `en`, `es-es`, `es-419`, `ru`, documentación, changelog en inglés y materiales de `publisher/`. Registrar versión, escenario, B/chunk y mediciones pendientes en `mods/seraph-atlas/docs/performance.md`.
- [ ] Revisar código sin uso y ejecutar las [verificaciones del ODD principal](seraph-atlas.md#verificación-por-etapa). Comprobar Atlas directamente mientras esté fuera del empaquetado.
