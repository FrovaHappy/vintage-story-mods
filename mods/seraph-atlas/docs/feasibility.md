# Seraph Atlas · Viabilidad técnica

Análisis estático del 21 de diciembre de 2026. **Decisión: render propio de cliente, compartido por mapa y minimapa.** FastMap sirve exclusivamente como referencia de análisis. Terrain Sampler queda aplazado para posibles [capas ambientales](layers.md#capas-ambientales-futuras). Conservar el gestor vanilla facilita seguir recibiendo marcadores y prospección. El primer experimento debe demostrar que Atlas puede ser el único escritor del terreno cartográfico. Hasta entonces, mantener la migración deshabilitada.

## Qué se comprobó

Se revisaron los manifiestos y ensamblados de los dos ZIP indicados, el README incluido en FastMap, la API local y las clases de Vintage Story 1.22.7 (versión de producto de la API: 1.22.0). Ambos mods declaran `game` 1.22.0. Los nombres internos corresponden a esta instalación. Faltan pruebas en partida, en servidor dedicado y mediciones de rendimiento.

| Fuente | Comportamiento observado | Consecuencia |
| --- | --- | --- |
| `VSEssentials.dll`: `WorldMapManager`, `GuiDialogWorldMap`, `MapLayer` | El gestor registra `chunks`, `players`, `entities` y `waypoints`. Crea las capas al finalizar la carga, les comunica cambios de vista y ejecuta trabajo periódico en segundo plano. | Reutilizar el ciclo del mapa y del HUD. La disposición exacta de los paneles de las [maquetas](ui/README.md) exige evaluar el diálogo y la gestión del ratón por separado. |
| `ChunkMapLayer`, `MapDB`, `MapPieceDB` | El constructor de cliente abre con escritura `Maps/<SavegameIdentifier>.db` y se suscribe a `ChunkDirty`. `SetMapPieces` guarda lotes en SQLite. `mappiece` contiene posición y datos serializados con `Pixels` de tipo `int[]`. Existe también `blockidmapping`. | Ocultar la capa llega tarde. Se puede investigar la importación de píxeles por chunk. La imagen histórica por sí sola no acredita alturas, materiales ni depósitos. |
| `fastmap_122.5.2.zip` · cliente | FastMap sustituye instancias en `MapLayers`. `FastPageMapLayer` sigue llamando a `MapDB.SetMapPieces`. Mantiene páginas de 1024 píxeles de lado y una caché `ModData/FastMap/<world-id>/pages-v2` con bloques descubiertos comprimidos con LZ4. | Referencia para agrupar dibujo y lecturas. Su caché se puede reconstruir desde vanilla; perder el único almacén de Atlas sí implicaría perder exploración. Evitar dos sustituciones simultáneas. |
| `algernonsterrainsampler_1.3.0.zip` · universal | El manifiesto exige ambos lados, pero `TerrainSamplerMod.ShouldLoad` solo acepta servidor. Inicializa la instancia en `StartServerSide` y prepara el muestreo en `WorldReady`. `GetBlockColumnHeight` y `SampleColumn` calculan terreno de generación y variables ambientales. | Un cliente remoto no puede contar con esa instancia. Tampoco describe construcciones posteriores ni identifica por sí solo arcilla o turba observadas. |

FastMap ofrece además terreno sintético opcional mediante un adaptador de Terrain Sampler. Excluir esa vía de Atlas: desplazar la cámara nunca debe descubrir terreno. Para el primer alcance prescindir de ambos mods como dependencias. El [repositorio del muestreador](https://github.com/Algernon733/AlgernonsTerrainSampler) es público; no se confirmó una licencia de redistribución en la raíz. Aplazar cualquier fork. Si se justifica una capa ambiental futura, evaluar una integración opcional en servidor limitada a datos autorizados y cotejarla con la [descripción del autor](https://mods.vintagestory.at/algernonsterrainsampler).

## Alcance por función

| Función | Viabilidad y límite |
| --- | --- |
| Relieve y superficie | Alta para chunks recibidos. Usar `IMapChunk.RainHeightMap` como altura de exposición a lluvia y comprobar el bloque correspondiente. Copas, techos y agua pueden ocultar el suelo. `WorldGenTerrainHeightMap` describe la generación. Respetar `allowMap`, privilegios y `colorAccurateWorldmap` antes de capturar o mostrar datos. |
| Arcilla y turba | Viables como máscaras independientes de materiales observados. Validar con muestras de superficie qué variantes se reconocen y qué queda oculto. Una zona sin observación seguirá desconocida. Compartir opacidad en la interfaz. |
| Geología y translocadores | `TopRockIdMap` es candidato para roca superior de generación si llega al cliente; comprobar disponibilidad y permisos. No describe la estratigrafía completa. Registrar translocadores descubiertos; dejar sin destino los enlaces sin confirmar. |
| Marcadores | `WaypointMapLayer` conserva el dibujo, la selección y la sincronización. El servidor guarda `playerMapMarkers_v2`. Limitar Atlas a la interfaz de los diálogos originales. |
| Prospección | `VSSurvivalMod.dll`: `OreMapLayer.ownPropickReadings` recibe las lecturas del servidor, guardadas bajo `oreMapMarkers-<UID>`. `PropickReading` ofrece posición, identificador y minerales. Conservar cada muestra; el sombreado de su chunk es una referencia visual, sin extrapolar a toda la celda. |
| Búsqueda y paneles | Coordenadas, nombres de marcadores conocidos y listas desplazables son abordables en cliente. Definir fuentes para otros topónimos. Probar `ComposeDialogExtras`, entrada y foco antes de decidir cuánto sustituir del diálogo. Evitar duplicar iconos o procesar dos veces un clic. |

**Color de prospección.** Vanilla distingue `OreReading.TotalFactor` de `PartsPerThousand`. `PropickReading.HighestReading` toma el máximo del factor. La media de «Todo» es una decisión propia de Atlas. Ensayar la media de factores de minerales informados por muestra, con leyenda «Intensidad media» si se adopta. Para un mineral, usar su factor y mostrar su valor real en ‰ en el tooltip. Diferenciar ausencia, cero y trazas. Validar la escala fija con datos reales antes de fijar intervalos: una muestra rica en un mineral puede quedar diluida al incluir muchas trazas.

## Cómo aislar el guardado

1. **Probar el registro temprano en cliente.** `WorldMapManager.Start` registra las capas predeterminadas. `RegisterMapLayer<T>` asigna el tipo por código en `MapLayerRegistry`. `OnLvlFinalize` recorre ese registro y construye las instancias. Evaluar registrar el sustituto bajo `chunks` después del registro inicial y antes de `LevelFinalize`. Es comportamiento de `VSEssentials`, sujeto a cambios. Conservar el registro del servidor, los demás códigos y la sincronización de la vista.
2. **Resolver el consentimiento antes de construir la capa.** Si la identidad o decisión llega tarde, seguir con vanilla durante esa sesión y programar la activación para una nueva entrada con el mapa cerrado. Verificar el orden en local y multijugador. Si otro mod controla `chunks` o puede volver a insertar su capa, bloquear la activación y avisar. Probar FastMap por separado.
3. **Migrar con el origen cerrado y estable.** Validar la identidad: la ruta observada usa el identificador de partida, sin sufijo explícito de perfil. Si dos perfiles comparten origen, bloquear la retirada hasta resolver la propiedad. Verificar la única copia de retorno con una restauración temporal. Leer una copia coherente, incluyendo transacciones pendientes si las hubiera. Validar claves `ToChunkIndex()`, orientación, longitud y cobertura con puntos conocidos. Ante datos ajenos o formato dudoso, conservar el origen.
4. **Confirmar por etapas.** Importar por lotes en destino provisional con marca de procedencia «solo imagen». Verificar cobertura y que el origen sigue intacto antes de cambiar el estado activo. Registrar cada fase para reanudar tras un fallo. Aplicar el [procedimiento de retorno](plan.md#4-volver-al-mapa-original). Restaurar el mapa histórico deja vigentes los marcadores y muestras actuales del servidor.
5. **Criterio de aceptación.** En una copia de prueba, recorrer, redibujar, cerrar y reiniciar. Verificar que la base vanilla no se abre para escritura ni se recrea, que los marcadores se editan y que llegan nuevas muestras. Probar también rechazo, mapa deshabilitado y retorno. Si el registro temprano falla, detener la sustitución y revisar la integración antes de tocar datos reales.

## Arquitectura propuesta

| Componente | Responsabilidad |
| --- | --- |
| Integración de cliente | Resolver mundo, servidor, perfil y permisos. Recibir visibilidad y cambios sin mantener referencias a chunks descargados. Adaptar las capas vanilla sin cambiar su protocolo. |
| Captura | Tratar `ChunkDirty` y `BlockChanged` como señales. Agrupar por columna de chunk, copiar altura, color permitido y máscaras necesarias en un momento seguro. Comprobar eventos de carga y descarga en partida. Invalidar los bordes vecinos usados por el sombreado. |
| Procesamiento | Colas acotadas por bytes y prioridad: centro visible, bordes, resto cargado. Dibujar y comprimir copias inmutables fuera del hilo de render. Descartar resultados de otra sesión o revisión. Al saturarse, fusionar cambios y conservar el trabajo pendiente de guardar. |
| Almacén | Probar una base local por mundo y perfil, con registros comprimidos por chunk, cobertura, revisión, versión de formato y suma de comprobación. Confirmar datos e índice en una transacción. Separar información irreemplazable de miniaturas regenerables. |
| Presentación | Un solo conjunto de texturas para ambas vistas. Agrupar chunks en páginas, subir solo rectángulos modificados con presupuesto por fotograma. Dibujar capas e iconos encima. Expulsar por uso reciente únicamente recursos recuperables. |

**Reapertura.** Leer primero el índice y la escala visible. Mostrar la última versión confirmada con cero muestreos en la ruta de apertura. Después, comprobar cambios de los chunks recibidos. No se ha verificado una revisión persistente de superficie que detecte todas las modificaciones remotas entre sesiones. Sin ella, comparar en segundo plano una huella de los datos relevantes y redibujar solo diferencias. Una región lejana puede seguir mostrando la última observación hasta revisitarla.

## Optimizaciones que conviene medir

- **Separar escritura y dibujo.** A un píxel por bloque y cuatro bytes por píxel, un chunk de 32 × 32 ocupa 4 KiB. Una página de 1024 × 1024 ocupa 4 MiB; 16 páginas, 64 MiB por copia sin contar escalas ni recursos auxiliares. Actualizar un chunk recomprimiendo la página entera procesaría hasta 1024 veces más píxeles. Comparar páginas de 256, 512 y 1024 manteniendo escrituras pequeñas.
- **Comparar formatos con la misma ruta.** Medir bitmap sin compresión, PNG y bloques LZ4 sobre terreno uniforme, bosques, ciudades y páginas parcialmente exploradas. Registrar bytes leídos y escritos, tiempo de CPU, latencia de lectura aleatoria y espacio de índices. FastMap documenta que su formato experimental reordenado puede comprimir peor. Elegir con mediciones.
- **Alejar el zoom.** Generar escalas reducidas solo para ramas modificadas. Una pirámide completa que divide ambos ejes por dos añade aproximadamente un tercio de píxeles antes de comprimir. Mantener la cobertura separada para que el filtrado no revele huecos.
- **Evitar trabajo innecesario.** Cambiar opacidad, mineral o marcador debe producir cero escrituras de terreno. Cancelar lecturas de vistas abandonadas, conservar las escrituras pendientes y limitar la cola de subida a GPU. Medir también la pausa al salir.

### Orden de validación

1. Comparar vanilla y FastMap por separado sobre copias equivalentes, con terreno sintético desactivado. Registrar apertura fría, reapertura, primer centro útil, p95/p99 de tiempo por fotograma, RAM, memoria gráfica y disco total, incluida la base vanilla.
2. Validar la sustitución de `chunks` y la importación en una copia desechable antes de desarrollar la interfaz completa. Ensayar dos perfiles, dos mundos, servidor dedicado y permisos restringidos.
3. Medir Atlas con la misma ruta y zoom. Separar mapa activo, respaldo y espacio temporal. Exigir los [criterios del plan](plan.md#5-cómo-comprobar-la-mejora), incluida recuperación tras interrupción. El ahorro de disco y la mejora en tiempo siguen pendientes de demostración.

Referencias de API: [IMapChunk](https://apidocs.vintagestory.at/api/Vintagestory.API.Common.IMapChunk.html), [IEventAPI](https://apidocs.vintagestory.at/api/Vintagestory.API.Common.IEventAPI.html) e [IClientEventAPI](https://apidocs.vintagestory.at/api/Vintagestory.API.Client.IClientEventAPI.html). Para reproducir el análisis de integración, contrastar los tipos indicados con los ensamblados de la versión instalada.
