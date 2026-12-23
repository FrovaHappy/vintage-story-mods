# Incidencias para revisión

Registrar aquí las anomalías ajenas a la tarea en curso. Incluir sesión, evidencia, impacto y siguiente comprobación. Al abrir un ODD, enlazarlo aquí.

## Abiertas

### BR-001 · Item Activity omite una recogida al reducir la mochila

- **20/12/2026, SP, 16:32:00–01.** Al pasar de 28 a 22 ranuras, `client-chat.log` informó de dos pilas soltadas. `client-debug.log` registró entradas en la barra rápida: cabra montés alpina (5) y valla de ébano (6). Solo la valla produjo `Pickup` (entidad 3642).
- **Impacto:** posible omisión en el historial. No hay indicios de pérdida de objetos. La traza no confirma una entidad de mundo para la cabra.
- **Revisión:** repetir con dos excedentes y comparar entidades del servidor, cambios de ranuras y reinicialización del inventario antes de atribuir la recogida.

### BR-003 · Evitar recalcular el apilado del cliente cuando cambia otro módulo

- **Optimización · 20/12/2026, MP dedicado.** `client-main.log` registra cinco aplicaciones de la política de apilado con cero objetos modificados: 17:47:46, 17:47:48 y 17:47:52 (mochilas), 17:48:39 y 17:48:43 (fauna). El servidor confirmó únicamente esos grupos en las revisiones 5–9.
- **Impacto:** el cliente recorre los objetos aunque la política de apilado no cambie. No se midió el coste aislado ni se observaron errores de sincronización.
- **Revisión:** comprobar `SeraphQoLModSystem.OnClientPolicyChanged` y `PolicyApplyPipeline`. Omitir la aplicación de apilado si su política efectiva coincide con la última aplicada correctamente. Conservar la aplicación inicial, la reconexión, los reintentos tras fallo y el retorno a vanilla.
- **Validación:** repetir la secuencia con apilado activo. Confirmar cero recorridos de apilado al cambiar solo mochilas o fauna y una aplicación por cada cambio real de apilado.

### BR-004 · Mostrar la versión de Setting y el mod que aporta el menú

- **Mejora · 22/12/2026.** Al abrir el menú con `Ctrl+Alt+O`, mostrar una nota con la versión de la implementación activa de Setting y el nombre del mod desde el que se cargó. Ejemplo: «Setting 1.2.2 · Cargado desde Seraph Atlas».
- **Impacto:** cuando varios mods incluyen Setting, la nota permite identificar qué copia gestiona el diálogo.
- **Validación:** abrir el menú con uno y con varios mods. Comprobar que los datos coinciden con el anfitrión elegido por `SettingModuleHub` en el cliente y se mantienen al cambiar de mod dentro del menú.

## Resueltas

### BR-002 · Acceso al cadáver después de AutoLoot

- **Cerrada el 20/12/2026.** [AutoLoot V2](odd/tasks/archive/autoloot-inaccessible-corpse.md) conserva el acceso manual. El [indicador de interacción](odd/tasks/archive/interaction-indicator.md) avisa de la prioridad del engranaje temporal en la mano secundaria. Retirarlo permite cosechar.
- **20/12/2026, SP, 19:23:46–19:26:15.** Cuatro finales sobre la cabra 3649 con `temporal=True`, `left=game:gear-temporal` y `original=True`. Al retirar el engranaje, la misma cabra produjo botín y AutoLoot transfirió 19 objetos. Se completaron otros tres cortes, uno con AutoLoot apagado. La sesión confirma la causa de la animación repetida; el intento del 19/12 carece de traza de mano secundaria.
- **20/12/2026.** MP 18:21–18:26: nueve cortes y doce respuestas. SP 18:42–18:44 sin XSkills ni XLib: cinco cadáveres, veinte finales sobre entidad (ocho con cancelación), todos `harvested=False` en ambos lados. El cambio de AutoLoot de apagado a encendido se confirmó en la revisión 8. Sin traza `cut` ni solicitud. No se ha aislado la causa.
- **19/12/2026, SP.** El jugador no recibió el botín ni pudo acceder al cuerpo. `server-audit.log` registró extracciones manuales de fibras en `harvestableContents-3288` y `3289` a las 20:21:26 y 20:21:45, sin evidencia que identifique el intento fallido.
- **20/12/2026, SP, 19:51–19:54.** Once transferencias manuales en tres inventarios de cadáveres. Se retiraron las trazas temporales `knife` y `cut`.

### Apilado en MP

- **Apilado en MP · 20/12/2026.** Seis rechazos `capacity` a las 16:47–16:49. La sesión final confirmó activación, vuelta a vanilla, reactivación y restablecimiento conjunto. [Cierre de Settings Sync](odd/tasks/archive/settings-live-sync.md).
