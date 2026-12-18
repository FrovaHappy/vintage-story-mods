# Task: Depósito del crisol y pruebas por funcionalidad

- **Origen:** SeraphQoL y suites de pruebas del monorepo
- **Estado:** `completed`
- **Archivos clave:** `mods/seraph-qol/src/Alloy/AlloyInteractionGuard.cs`, `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.Alloy.cs`, `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs`, `tests/SeraphQoL.Tests/`, `tests/Comerciantes.Tests/`, `tests/Setting.Tests/`

## Objetivo y alcance

Depositar lotes de varias pilas usando los cuatro espacios del crisol. Conservar los materiales que ya están en él y devolver los sobrantes al jugador o al suelo. Separar las suites que mezclan funcionalidades y probar comportamientos observables en vez de detalles de implementación.

## Checklist

- [x] 1. Reproducir el lote de 1700 unidades y corregir el límite por metal, manteniendo la validación del servidor.
- [x] 2. Probar las transferencias con slots, incluyendo depósitos parciales, cuatro espacios, materiales previos y falta de espacio. Devolver sobrantes al inventario y soltar solo el resto.
- [x] 3. Organizar pruebas de aleaciones, configuración, paquetes y demás suites mixtas de SeraphQoL por funcionalidad.
- [x] 4. Separar las pruebas de precios y revisar las demás suites; verificar que se conserve la cobertura.
- [x] 5. Actualizar documentación y changelog. Verificar código sin uso, solución completa y paquetes.

## Decisiones

- Mantener el contrato de red. El tope de la solicitud corresponde al lote; cada transferencia respeta los límites del objeto y del espacio.
- Los cofres cercanos solo aportan materiales. La devolución usa espacios permitidos del jugador y aprovecha los liberados por el depósito.
- Ejecutar las pruebas con objetos y slots locales, sin iniciar el juego. La aparición de la entidad junto a la fogata y la sincronización visual se comprueban en el juego.
