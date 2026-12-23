# Reglas de marcadores

Pulsa **B** mirando un objetivo para marcarlo y editarlo. Sin coincidencia se
abre el formulario de un lugar personalizado en la posición donde pulsaste B.
Cancelar ese formulario descarta el lugar. Las acciones automáticas como
agacharse omiten los objetivos desconocidos.

En Ajustes, deja el nombre vacío para usar la familia. «Según variedad» indica
que depende del recurso, por ejemplo arcilla roja o azul. Un nombre escrito a
mano sustituye el de todas las variedades del perfil. La muestra de color
incluye el efecto del color de grupo. Borra el color común para volver a los
individuales. Estos cambios se aplican a marcadores nuevos.

## Bloques y entidades de otros mods

1. Copia [el ejemplo](seraphatlas-markers.example.json) como
   `ModConfig/seraphatlas-markers.json` en el perfil del **cliente**.
2. Sustituye los códigos ficticios por los del mod y ajusta los nombres.
3. Entra de nuevo al mundo. En Ajustes puedes desactivar las reglas JSON.

El archivo contiene una lista. Gana la primera regla válida que coincida,
antes que los perfiles integrados. Coloca primero los casos específicos.

| Campo | Uso |
| --- | --- |
| `Code` | Obligatorio. `dominio:código` exacto o prefijo con un solo `*` al final. Distingue mayúsculas. |
| `Kind` | `block` por defecto o `entity`. |
| `Name` | Obligatorio. Nombre común, de 1 a 128 caracteres sin saltos de línea. |
| `Icon` | ID registrado en el cliente, por defecto `star1`. Las reglas con iconos ausentes se omiten. |
| `Color` | `#RRGGBB`, por defecto `#FFDF68`. |
| `Radius` | De 1 a 128 bloques; 0 o ausente usa el radio general. |
| `Pin` | `true` o `false` (predeterminado). La opción general de fijar todos tiene prioridad. |

Las reglas personalizadas tienen estilo propio. Se aplican al objetivo de B
y a las acciones de agacharse e interactuar habilitadas. Comparten la
detección de duplicados y las restricciones del mapa. Si el archivo no se
puede leer, Atlas conserva los perfiles integrados. Revisa `client-main.log`.
