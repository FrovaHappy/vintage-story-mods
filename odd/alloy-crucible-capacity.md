# Task: Comprobación de capacidad del crisol

- **Origen:** SeraphQoL
- **Estado:** `completed`
- **Archivos clave:** `mods/seraph-qol/src/Alloy/`, `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.Alloy.cs`, `mods/seraph-qol/src/Network/SeraphQoLPackets.cs`, `tests/SeraphQoL.Tests/Alloy/`

## Objetivo y alcance

Comprobar si el lote cabe en el crisol antes de depositar. Usar los límites actuales de los objetos y las ranuras, las pilas compatibles y los espacios que liberará la devolución de sobrantes.

## Checklist

- [x] 1. Probar el lote de 1700 unidades con límites de 64, 128, 256 y 512, la ocupación previa y el rechazo sin cambios. Compartir la planificación entre vista previa y servidor.
- [x] 2. Mostrar el estado de capacidad en la calculadora, bloquear el depósito de metales y el combinado si no cabe, y notificar el rechazo del servidor en los cuatro idiomas.
- [x] 3. Actualizar publicación y changelog. Verificar código sin uso, pruebas de la solución y empaquetado.

## Decisiones

- Simular la distribución antes de extraer o añadir objetos. El servidor comprueba sus propios inventarios al recibir la solicitud. El combustible por separado sigue disponible.
- Probar la planificación y las transferencias con ranuras locales. Validar los controles vanilla por compilación y reservar la comprobación visual para el juego.
