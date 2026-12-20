# Incidencias para revisión

Registrar aquí las anomalías ajenas a la tarea en curso. Incluir sesión, evidencia, impacto y siguiente comprobación. Al abrir un ODD, enlazarlo aquí.

## Abiertas

### BR-001 · Item Activity omite una recogida al reducir la mochila

- **20/12/2026, SP, 16:32:00–01.** Al pasar de 28 a 22 ranuras, `client-chat.log` informó de dos pilas soltadas. `client-debug.log` registró entradas en la barra rápida: cabra montés alpina (5) y valla de ébano (6). Solo la valla produjo `Pickup` (entidad 3642).
- **Impacto:** posible omisión en el historial. No hay indicios de pérdida de objetos. La traza no confirma una entidad de mundo para la cabra.
- **Revisión:** repetir con dos excedentes y comparar entidades del servidor, cambios de ranuras y reinicialización del inventario antes de atribuir la recogida.

### BR-002 · Acceso al cadáver después de AutoLoot

- **Pendiente, investigación aparte.** [ODD y evidencia](odd/tasks/autoloot-inaccessible-corpse.md).

### BR-003 · Evitar recalcular el apilado del cliente cuando cambia otro módulo

- **Optimización · 20/12/2026, MP dedicado.** `client-main.log` registra cinco aplicaciones de la política de apilado con cero objetos modificados: 17:47:46, 17:47:48 y 17:47:52 (mochilas), 17:48:39 y 17:48:43 (fauna). El servidor confirmó únicamente esos grupos en las revisiones 5–9.
- **Impacto:** el cliente recorre los objetos aunque la política de apilado no cambie. No se midió el coste aislado ni se observaron errores de sincronización.
- **Revisión:** comprobar `SeraphQoLModSystem.OnClientPolicyChanged` y `PolicyApplyPipeline`. Omitir la aplicación de apilado si su política efectiva coincide con la última aplicada correctamente. Conservar la aplicación inicial, la reconexión, los reintentos tras fallo y el retorno a vanilla.
- **Validación:** repetir la secuencia con apilado activo. Confirmar cero recorridos de apilado al cambiar solo mochilas o fauna y una aplicación por cada cambio real de apilado.

## Resueltas

- **Apilado en MP · 20/12/2026.** Seis rechazos `capacity` a las 16:47–16:49. La sesión final confirmó activación, vuelta a vanilla, reactivación y restablecimiento conjunto. [Cierre de Settings Sync](odd/tasks/archive/settings-live-sync.md).
