# Task: Optimización de memoria y rendimiento de Traders Overhaul

- **Origen:** `mods/comerciantes` (`tradersoverhaul`)
- **Estado:** `in-progress` · planificación
- **Archivos clave:** `mods/comerciantes/src/{Economy,Directory,Inventory,Client}/`, `mods/comerciantes/src/ComerciantesModSystem.cs`, `tests/Comerciantes.Tests/{Pricing,Saturation,Trading}/`, `mods/comerciantes/balance.md`.

## Objetivo y alcance

Reducir las asignaciones temporales de cotización y confirmación, controlar la memoria retenida al finalizar sesiones y limitar el crecimiento del guardado por datos redundantes. Distinguir los tres costes y medirlos por separado en servidor y cliente. Mantener precios, cantidades, créditos, plazos, progreso, permisos, stock, protocolo 2 y recuperación ante fallos.

Referencias: [reglas económicas](traders-dynamic-economy.md) y [calibración](../mods/comerciantes/balance.md). El trabajo se hará en bloques independientes con prueba de regresión antes de modificar cada ruta y medición posterior bajo la misma carga.

## Checklist

### 1. Establecer una referencia reproducible

- [ ] 1.1 Mantener `EconomySimulation.LocalBenchmark` como control: Release, 1.000 comerciantes, 2.000 iteraciones de calentamiento y 10.000 cotizaciones de 64 unidades de carbón. Ejecutar cinco veces sin otros procesos de prueba en paralelo, comparar medianas y registrar entorno, revisión y dispersión.
- [ ] 1.2 Medir por separado abrir un mercado, editar una venta, revisar un carrito mixto, confirmar, revertir una entrega, abrir el directorio y guardar/cargar. Incluir preparación de ofertas y pedidos, inventario y copias de recuperación. Registrar bytes asignados por operación, mediana y percentil 95 de duración, pausas de recolección y pico de memoria al guardar.
- [ ] 1.3 Registrar memoria administrada retenida tras estabilización, memoria del proceso y recuentos por colección. Separar tamaño serializado de `World`, `Caps`, `Directory`, registro completo y respaldo inicial. No extrapolar RAM a partir de bytes de JSON.
- [ ] 1.4 Congelar escenarios de equivalencia antes de optimizar. Comparar resultado visible, estado económico y siguiente cotización tras recargar a partir de los mismos datos y reloj.

### 2. Comprobar retención en sesiones y mundos

- [ ] 2.1 Repetir diez bloques de 1.000 aperturas, revisiones, cancelaciones, desconexiones y reaperturas. Tras calentar, reutilizar los mismos jugadores, mercados y productos sin avanzar el reloj ni confirmar ventas. Comparar los recuentos al final de cada bloque.
- [ ] 2.2 Auditar `TradeReviewBook`, inventarios, sesiones, revisiones de mercado, zonas vacías, eventos, diálogos y recursos gráficos. Distinguir descarga temporal de eliminación definitiva. Verificar liberación al cerrar y al cambiar de mundo, incluyendo desconexión durante una revisión.
- [ ] 2.3 Si la memoria retenida crece de forma sostenida con igual estado lógico, localizar referencias responsables, reproducirlas en una prueba mínima y corregirlas antes de optimizar tiempos. Reservar cualquier recolección forzada para el banco de pruebas.

### 3. Reducir el coste de las operaciones frecuentes

- [ ] 3.1 Medir `MarketSession.Describe`, `Quote`, `PriceCalculator.Plan` y `Availability.Estimate` con uno y cinco espacios, artículos idénticos y distintos, ofertas físicas, escaparate y pedidos. Priorizar por bytes totales y frecuencia real.
- [ ] 3.2 Evitar reconstruir ofertas y pedidos ajenos al resultado de una consulta de venta. Conservar todas las anclas, condiciones y límites que intervienen en el cálculo. Agrupar cantidades y reutilizar datos inmutables solo dentro de la misma revisión.
- [ ] 3.3 Medir copias de pilas, serialización de atributos, claves de crédito y colecciones intermedias. Eliminar conversiones repetidas conservando la identidad exacta, el orden determinista y el aislamiento entre jugadores. Evitar cachés sin límite.
- [ ] 3.4 Medir `WorldSaturationRegistry.Checkpoint` y `SaturationCapLedger.Checkpoint` con 0, 100 y 10.001 movimientos vigentes. Sustituir las copias completas por copias explícitas del estado modificable cuando el perfil lo justifique. Incluir cambios indirectos de recuperación, poda, pedidos, eventos, tasas y reloj global.
- [ ] 3.5 Inyectar fallos después de cada fase de liquidación. Exigir restauración de inventarios, dinero, reservas, escaparate, créditos y cupos, sin duplicación al reintentar. Probar compras simultáneas de la última unidad.

### 4. Controlar crecimiento y persistencia

- [ ] 4.1 Simular 1, 5 y 10 años con semilla 24601, 1 y 20 jugadores, 9 oficios, comercio local y remoto. Comparar una población fija con otra que incorpora jugadores y variantes. Registrar entidades, familias, créditos, movimientos, visitas y bytes por sección cada año, antes y después de podar y recargar.
- [ ] 4.2 Repetir con 1.000 comerciantes y dos distribuciones: aislados y concentrados. Medir el coste del índice regional, del historial personal y del mercado compartido. Incluir una pausa superior a la ventana de cupos y al ciclo de reventa.
- [ ] 4.3 Eliminar únicamente datos vencidos o demostrablemente redundantes. Conservar créditos no nulos, compensaciones pendientes, contadores de reventa, estados de mods ausentes, descubrimientos y plazos exactos. No imponer un máximo de movimientos que invalide cupos.
- [ ] 4.4 Si predominan las identidades repetidas, evaluar una tabla de identidades exactas por comerciante con referencias compactas. Si predominan las copias de guardado, reducir representaciones intermedias en `EconomySave.Encode`. Medir cada alternativa por separado antes de adoptarla.
- [ ] 4.5 Priorizar la lectura y escritura compatibles con esquema 3. Si se requiere otro formato, añadir lector del esquema anterior, copia de seguridad, conversión idempotente y pruebas de interrupción, corrupción, restauración y equivalencia. Mantener intacto el respaldo original.

### 5. Verificación y entrega

- [ ] 5.1 Repetir las mediciones y publicar tablas antes/después en `mods/comerciantes/balance.md`, con comandos, entorno y cargas. Separar resultados del dominio y mediciones en el juego.
- [ ] 5.2 Repetir la matriz económica y el simulador anual por perfil. Exigir igualdad de importes, reservas, aceptación, motivos, créditos y saldos con los mismos datos. Verificar Zero Dead Code y actualizar el changelog para mejoras observables.
- [ ] 5.3 Ejecutar `dotnet test VintageStoryMods.sln --no-restore -m:1` y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` tras la última edición.
- [ ] 5.4 Validar manualmente en SP y servidor dedicado con dos clientes durante al menos una hora: abrir y cerrar diálogos, teletransportarse entre regiones, reconectar, guardar, recargar y cambiar de mundo. Comparar memoria y pausas con una sesión equivalente sin comerciar.

## Criterios de aceptación propuestos

| Medida | Objetivo |
|---|---|
| Cotización de control | Reducir al menos 40% los bytes asignados frente a la referencia repetida de la fase 1. Con 6.008 B de partida equivale a unos 3.605 B por operación. |
| Confirmación con historial extenso | Reducir al menos 50% las asignaciones frente al mismo escenario inicial, sin degradar la reversión. |
| Memoria retenida a carga fija | Cero sesiones, revisiones e inventarios temporales abandonados. Sin tendencia sostenida al alza tras calentamiento. Investigar aumentos superiores al 5% entre las medianas de los tres primeros y últimos bloques estabilizados. |
| Guardado | Objetivo de reducción del 25% en el registro completo de la carga multijugador repetitiva, condicionado a equivalencia exacta. Explicar el crecimiento por estado legítimo en el escenario con usuarios nuevos. |
| Latencia | Evitar regresiones reproducibles de más del 10% en el percentil 95 de cada ruta; repetir las mediciones cuando la dispersión impida concluir. |
| Integridad | Cero diferencias económicas o pérdida de datos. Descartar cualquier optimización que incumpla este requisito. |

Los porcentajes son metas de planificación, no resultados medidos. Las pruebas funcionales serán deterministas; las comparaciones de rendimiento se ejecutarán por separado para evitar fallos dependientes de la máquina.
