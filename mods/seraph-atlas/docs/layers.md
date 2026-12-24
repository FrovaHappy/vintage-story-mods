# Capas del mapa y del minimapa

Ambas vistas parten de las mismas coordenadas del mundo. Cada una aplica su posición y zoom al componer las capas. Las transparencias dejan ver lo que hay debajo. Separar las capas permite editar un icono o cambiar un filtro sin recalcular el terreno.

## Orden de dibujo propuesto

| De fondo a frente | Contenido | Qué lo actualiza |
| --- | --- | --- |
| Mundo | Superficie, agua y relieve. Es la base persistente del mapa. | Exploración o cambios de superficie. |
| Roca subyacente | Tipo de roca bajo la superficie, donde se conozca. | Datos geológicos disponibles y visibilidad de la capa. |
| Depósitos | Arcilla y turba con colores intensos y filtros independientes. | Nuevas observaciones o cambios de filtro. |
| Translocadores | Líneas entre extremos conocidos, por debajo de los iconos de entrada y salida. | Descubrimiento o corrección de una conexión. |
| Marcadores | Iconos pintados sobre una superficie transparente, incluidos los extremos de los translocadores cuando se incorpore esa integración. | Alta, edición, movimiento, eliminación o cambio de escala visible. |

**Capas → Translocadores** muestra los translocadores estáticos de la dimensión principal que miras o pisas. Ámbar indica destino sin confirmar. Una línea turquesa une dos extremos descubiertos cuando el juego comunica un destino absoluto conocido. Pasa el cursor por encima para ver altura y destino. El interruptor solo controla el dibujo durante la sesión. Los descubrimientos se guardan en `<identidad>.translocators`, fuera del respaldo de terreno vanilla. No se importan viajes anteriores ni se generan chunks para completar huecos.

Las capas son separaciones de contenido. No hace falta guardar una imagen completa de cada capa ni de cada combinación de filtros. Guardar las posiciones y propiedades editables de los marcadores permite reconstruir su dibujo sin modificar los píxeles del mundo.

## Grilla local en el mapa completo

En «Capas», seleccionar un icono para activarlo y repetir para apagarlo. Sepia conserva el relieve y se puede combinar con una capa de datos y con los depósitos. El borde dorado marca la selección. El valor bajo el buscador corresponde al cursor; «—» indica que no hay lectura. El mapa completo recibe una superposición temporal de 16 × 16 chunks alrededor del jugador, limitada al terreno conocido y cargado. Al mover el mapa puede tardar un barrido en actualizarse.

| Icono | Lectura y color |
| --- | --- |
| Temperatura | °C actuales en el centro de cada chunk a la altura de superficie. Azul a −10, amarillo a 10, rojo a 35. |
| Viento | Magnitud horizontal en unidades del juego en ese mismo punto. De verde oscuro a cian claro entre 0 y 1. |

En 1.22.7 `ClientMapChunk` devuelve `null` para `SnowAccum` y `TopRockIdMap`. No se infiere roca bajo tierra ni acumulación histórica. Los tonos nuevos de hojas, turba y terra preta aparecen al volver a observar los bloques. El filtro de turba sigue usando su máscara independiente.

## Capas ambientales futuras

El render propio de Atlas podrá superponer datos ambientales sobre el terreno explorado. Estas posibilidades se identificaron al [analizar Terrain Sampler 1.3.0](feasibility.md). La primera etapa usará únicamente los datos que recibe el cliente del juego.

| Dato de generación | Representación posible | Límite |
| --- | --- | --- |
| Altitud (`Height`) | Tintas por altura y curvas de nivel. | Distinguir el relieve generado de la superficie modificada por el jugador. |
| Temperatura (`Temperature`) | Gradiente de zonas frías a cálidas. | Validar unidades y escala antes de rotular la leyenda. |
| Precipitaciones (`Rainfall`) | Gradiente de zonas secas a húmedas. | Representa condiciones climáticas de generación, no la lluvia actual. |
| Densidad forestal (`ForestDensity`) | Intensidad de cobertura forestal potencial. | La tala y la replantación pueden cambiar la vegetación observada. |
| Densidad de arbustos (`ShrubDensity`) | Cobertura potencial de matorral, independiente del bosque. | No permite localizar arbustos individuales. |
| Actividad geológica | Mapa de intensidad si se confirma la interpretación de `ClimateColor`. | Validar la codificación y el rango. No inferir minerales ni concentraciones de prospección. |

Cada capa tendrá su propia leyenda, visibilidad y opacidad. Conservar los valores por separado para cambiar la paleta sin repintar el terreno. Recortar la visualización a la cobertura explorada y dejar transparentes las zonas sin datos.

Antes de incorporar una capa, comprobar qué ofrece la API vanilla. Si hace falta Terrain Sampler, evaluar entonces una integración opcional de servidor que respete los permisos del jugador. El mapa base debe funcionar aunque falte esa fuente.

## Marcadores: dibujo y selección

Cada marcador conserva su identidad, posición en el mundo y propiedades. Al pintarlo se calcula un **cuadrado invisible de selección** alrededor del icono, usando la misma posición, anclaje, zoom y escala de interfaz que el dibujo. El cuadrado se usa para detectar el clic; no se pinta en la imagen. Al desplazar el mapa, dibujo y selección deben moverse juntos.

- Si el clic alcanza un solo marcador, abrir sus acciones de edición y eliminación.
- Si alcanza varios, mostrar una lista con icono, nombre y coordenadas. Resaltar el candidato elegido antes de actuar, incluso si queda detrás de otro. No mover las coordenadas para separar iconos.
- Ignorar marcadores ocultos. Al ocultar una capa, retirar también sus áreas de selección.

## Repintado al editar

Ejemplo: A tapa parte de B. Al borrar A, borrar solo sus píxeles dejaría un hueco en B. La propuesta es **repintar todos los marcadores que intersecten el área afectada**, incluidos los que tengan el centro fuera de ella.

1. Conservar el rectángulo que ocupaba el dibujo anterior y calcular el nuevo. Incluir bordes y sombras. Al mover el icono, considerar ambas zonas por separado.
2. Limpiar esas zonas únicamente en la capa de marcadores. Redibujar los iconos que las tocan, en un orden estable y recortando el dibujo a las zonas limpiadas para no acumular transparencia.
3. Actualizar las áreas de selección en ambas vistas. Si el icono cruza un límite de tesela, comprobar ambos lados.
4. Comparar el resultado y el tiempo con repintar todos los marcadores visibles. Usar el repintado completo de la capa visible como referencia de corrección y valorar si basta para la primera versión.

**Prueba de aceptación:** superponer tres marcadores, editar el del medio, mover el superior y borrar el inferior. Repetir con zoom distinto y en un borde de tesela. El dibujo debe coincidir con un repintado completo, sin rastros ni zonas de clic antiguas y sin escrituras de terreno.

## Experimento pendiente: nieve y ruido visual

Evaluar si conviene mostrar la superficie bajo la nieve acumulada para reducir el ruido visual y las actualizaciones estacionales. Antes de adoptarlo, comprobar si se puede distinguir la acumulación temporal de la nieve permanente y el hielo sin ocultar cambios reales del terreno.

Comparar el mismo recorrido antes y después de una nevada y del deshielo, con y sin el filtro. Registrar legibilidad, coste de muestreo, teselas regeneradas y bytes escritos. Definir por separado qué otros detalles se consideran ruido antes de filtrarlos. No aplicar esta simplificación al mapa persistente hasta evaluar su impacto.
