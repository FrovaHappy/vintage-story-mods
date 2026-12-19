# Task: Progresión de metales y precios de referencia

- **Origen:** `mods/comerciantes`
- **Estado:** `completed`
- **Archivos clave:** `src/Config/ComerciantesConfig.cs`, `src/Economy/{ItemValuationRegistry,MarketSession,PriceCalculator}.cs`, `assets/tradersoverhaul/config/item_values.json`, `tests/Comerciantes.Tests`.

## Objetivo y alcance

Conservar cinco dificultades y Custom. Establecer la recompra base en la mitad de la oferta del mismo producto por unidad antes de ajustes dinámicos. Valorar pepitas, lingotes y herramientas según su progresión. Mantener las reglas de administrador e integraciones.

## Checklist

- [x] 1. Probar y retirar perfiles antiguos, conservar ajustes explícitos y limpiar traducciones.
- [x] 2. Probar progresión, lotes y precios de referencia físicos, remotos y de reventa.
- [x] 3. Documentar, simular y verificar solución y paquetes.
- [x] 4. Cubrir minerales, rocas y combustibles vanilla, las 17 pepitas, las menas normales y cristalizadas por rendimiento, gemas, triturados y polvos. Calibrar precios por rareza, profundidad, nivel de extracción y utilidad industrial.
- [x] 5. Cubrir aleaciones, hierro meteórico, piezas, herramientas, armas y armaduras por material. Incorporar metal consumido, combustible, trabajo y desgaste al precio base. Mantener la referencia de venta 2:1, las exclusiones y la prioridad de ajustes e integraciones.
- [x] 6. Auditar automáticamente el catálogo de recursos del servidor al cargar el mundo. Avisar de variantes vanilla desconocidas sin asignarles un precio genérico. Probar con variantes futuras y otros dominios.
- [x] 7. Actualizar balance y publicación; verificar solución, paquetes y referencias.

## Criterios

El alcance incluye los recursos extraíbles y sus transformaciones, componentes y equipo transportable. Usar identificadores de los assets instalados y las unidades de metal de cada mena. Las dificultades de extracción se reflejan en los precios de referencia, independientemente de dónde se encontró cada pila. Mantener los objetos administrativos, las monedas y los objetos sin evidencia fuera de la valoración automática. No cambiar el protocolo ni el guardado.
