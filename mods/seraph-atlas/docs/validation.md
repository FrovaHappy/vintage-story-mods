# Validación de Seraph Atlas

## 2026-12-21 · Prototipo de cliente, Vintage Story 1.22.7

Las pruebas de `SeraphAtlas.Tests` usan archivos temporales y las bibliotecas de la instalación local. No se han abierto partidas. El ZIP de diagnóstico contiene `modinfo.json` y `SeraphAtlas.dll` de Debug. Queda separado del empaquetado habitual.

| Etapa | Verificado automáticamente | Pendiente |
| --- | --- | --- |
| 1–2 | Coordenadas, identidad y combinaciones de condiciones de entrada. Compilación de la capa de cliente. | Orden efectivo de los eventos, cierre, permisos y escritor único en partida. |
| 3 | SQLite por identidad, transacciones, revisiones durante la sesión, detección de corrupción, rechazo de una base ajena y reintento tras aborto inducido por un trigger. Lectura de `mappiece` sintético con `MapPieceDB` y el serializador del juego. | Copias históricas reales con propiedad acreditada, disco lleno real, interrupción de proceso y comparación de formatos. El bitmap es provisional. |
| 4 | Sombreado, colas, cobertura y máscaras reversibles en páginas de 256, 512 y 1024. | Texturas en el cliente, tiempos, escalas reducidas, cambios de dimensión y carga sostenida. |
| 5 | Consentimiento por identidad, respaldo único con compresión opcional, restauración, rechazo de corrupción y cambio de origen, reanudación y publicación en temporal. Comparación de todos los píxeles en una copia local de 8,2 MiB. | Validar diálogo y activación en MP local. |
| 6 | Selección cuadrada, solapamiento, fijados, cambio de vista y cinco filas de recientes en memoria. Repintado parcial y completo equivalente en cuatro teselas sintéticas. | Integración de las ventanas, clic sobre iconos reales, persistencia del historial y confirmaciones del servidor. |

## Depuración

En VS Code, `VSMODS_DEV_MODE=1` activa `ModDebug` aunque la preferencia esté desmarcada. Con «All Mods», comprobar que `Ctrl+Alt+O` abre un solo diálogo con Atlas, Seraph QoL y Traders Overhaul. El render conserva su requisito de perfil de prueba. Con Atlas solo, comprobar que el ajuste «Cliente → Diagnóstico» sigue editable sin servidor tras 15 s. Guardar, volver a entrar y verificar que se conserva. Sin la variable de desarrollo, el cambio debe controlar el registro en vivo.

En SP el ajuste se guarda en `ModConfig/seraphatlas.json` sin modificar la partida. En MP se aísla por mundo en `ModConfig/seraphsettinglib-client.json`. Revisar `client-main.log` para activación, formato, RAM y vistas, y el registro de depuración para `[SeraphAtlas:Settings]`, `[SeraphAtlas:Capture]` y `[SeraphAtlas:Repair]`.

Ejecutar «SP: SeraphAtlas Diagnostics» en VS Code. El perfil de Atlas usa `--dataPath` y `SERAPH_ATLAS_SP` con `%LOCALAPPDATA%\VintageStoryMods\vanilla-sp`. El despliegue se retira al cerrar el cliente. Cambiar de mod conserva la partida, pero Atlas y vanilla no sincronizan la cobertura de sus mapas.

1. Usar un mundo de prueba con el mapa y los colores precisos (`colorAccurateWorldmap`) activados. El perfil Debug intenta activar Atlas automáticamente en los mundos de ese directorio sin base cartográfica vanilla. Si ya existe un mapa, seguir el flujo de importación siguiente.
2. En `%LOCALAPPDATA%\VintageStoryMods\vanilla-sp\Logs\client-main.log` comprobar la lista de mods (juego base, `seraphdiagnostics` y `seraphatlas`) y buscar `[SeraphAtlas] Terrain layer active.`. Si se rechaza la activación, revisar el motivo antes de medir.
3. Comparar los registros de memoria cada 30 segundos al abrir y cerrar el mapa. RSS y memoria administrada corresponden al proceso completo. Las páginas y colas corresponden a Atlas.

En multijugador el servidor local usa SeraphQoL y TradersOverhaul y concede `colorAccurateWorldmap` a todos los roles.

## Multijugador local · 23/12/2026

En VS Code ejecutar `MP: All Mods Diagnostics` con F5. El perfil Debug define `SERAPH_ATLAS_MP=127.0.0.1:42421`. Atlas comprueba el destino de la conexión, los permisos de mapa y la propiedad de la capa. Solo se instala en el cliente. El perfil usa `vanilla-sp` y separa los datos de Atlas en `ModData/SeraphAtlas/mp-test` por servidor, mundo y jugador.

Con un mapa vanilla existente, comprobar el diálogo y confirmar únicamente si el mapa pertenece al jugador. La primera sesión sigue en vanilla. Salir limpiamente y volver a conectar con el mismo perfil. Buscar `Verified migration and backup` y `Terrain layer active` en `Logs/client-main.log`. Abrir el mapa, comprobar el minimapa, los marcadores y las muestras. Si el servidor restringe el mapa o se usa otra dirección, debe mantenerse la capa vanilla. `.atlasreturn` sigue limitado a SP.

## Importación en SP aislado

Cancelar o cerrar el diálogo conserva vanilla y permite volver a decidir en la próxima entrada. Confirmar solo si el mapa pertenece al perfil actual: la tabla vanilla carece de identidad de jugador. Salir al menú y volver a entrar. Antes de crear la capa de terreno, Atlas respalda la base cerrada, restaura el respaldo en temporal, compara el contenido e importa las imágenes por lotes. La importación y las comprobaciones son síncronas y pueden prolongar la carga. La estimación de espacio es orientativa (seis veces el origen más 16 MiB).

Comprobar `Verified migration and backup` y `Terrain layer active` en el registro. En `ModData/SeraphAtlas/test/`, el directorio por identidad pasa de `.pending` a `.active` al completar la verificación. El respaldo permanece fijo y la base vanilla original se conserva. Si falla la importación, se conserva vanilla y se registra el problema. La exploración posterior de Atlas no pasa a vanilla.

### Retorno en SP aislado (procedimiento opcional)

1. Usar una copia desechable ya migrada en Debug `mods-sp`, fuera de una medición. Explorar una zona adicional y colocar un bloque identificable.
2. Escribir `.atlasreturn`, comprobar la fecha local del respaldo y cancelar. Volver a entrar y comprobar que Atlas conserva la zona nueva.
3. Repetir y confirmar. Salir al menú y volver a entrar. Comprobar el aviso, el cambio a `.returned`, la exploración anterior y el bloque colocado después de migrar. Revisitar la zona nueva y comprobar que vanilla la guarda tras reiniciar.
4. En caso de error al restaurar, comprobar `Return deferred` en `client-main.log`. La solicitud permanece pendiente para la próxima entrada si se puede reabrir Atlas. No modificar manualmente el mapa para forzar el retorno.

El retorno conserva el archivo de Atlas. Esta versión no permite volver a activar automáticamente esa copia archivada. Todavía falta comprobar el diálogo en pantalla y capturarlo.

## Sesión de diagnóstico pendiente

1. Usar un directorio de datos desechable y copias independientes de un mundo pequeño y otro muy explorado. Registrar usuario, versión, zoom, tamaño de ventana, posición inicial y contenidos de `Maps/`. No usar el directorio habitual. **La exploración de la prueba queda separada de vanilla.**
2. Obtener la referencia con vanilla. Tras una entrada en frío, abrir el mapa, moverlo un ancho hacia el este y volver, acercar dos niveles y deshacerlos, editar un marcador de prueba, cerrar y reabrir diez veces. Salir y repetir sin editar. Registrar las [medidas del plan](plan.md#5-cómo-comprobar-la-mejora).
3. En la copia de ensayo, cargar el ZIP Debug con la variable de proceso `SERAPH_ATLAS_TEST_KEY=identify`. Esta entrada mantiene vanilla y registra el identificador de prueba en el log local si se permite el mapa en color. Cerrar y tomar una referencia de `Maps/` después de esta entrada.
4. Solo con consentimiento para esa copia, iniciar otro proceso con `SERAPH_ATLAS_TEST_KEY` igual al identificador registrado. El prototipo solo intenta reemplazar `chunks` en local, si la capa sigue siendo la original. Usa `ModData/SeraphAtlas/test/`. Repetir el recorrido, comprobar orientación, superficies, turba y arcilla, bordes, sincronización y HUD. Vigilar aperturas de escritura, creación de archivos auxiliares y hashes en `Maps/` durante toda la sesión. Repetir con una base inicialmente ausente.
5. Quitar la variable, reiniciar y confirmar el regreso a vanilla. Probar también otro perfil, permisos restringidos y conflicto de registro. En servidor dedicado el prototipo debe quedarse en vanilla. La prueba del render remoto requiere una futura integración con identidad de servidor.

El prototipo sube hasta tres texturas de 256 × 256 por dibujo y guarda hasta 128 en memoria. Cada textura cubre 256, 512 o 1024 bloques por lado según la extensión visible. Desplazar el mapa solo solicita lecturas del almacén en grupos de 8 × 8 chunks, empezando por el centro. El muestreo inicial comprueba hasta ocho chunks de radio alrededor del jugador y después procesa avisos de cambios. Si se saturan las colas de captura pueden faltar actualizaciones.

Las escalas comparten 128 páginas en total. Cambiar el zoom conserva las páginas recientes y protege las visibles. Una máscara por sección evita releer posiciones ya dibujadas o conocidas como ausentes. Los guardados confirmados actualizan las escalas retenidas y retiran las ausencias correspondientes. Al alternar 25 % y 200 % sin mover el mapa ni modificar el terreno, verificar `requested sections 0` al volver a la vista mientras sus páginas sigan en memoria.

Una captura necesita 922 de 1024 columnas válidas. Con menos se conserva el mapa anterior. Si alcanza el umbral, se recuperan los píxeles observados anteriormente y se dibujan en gris oscuro los aún desconocidos. Una imagen importada se conserva hasta tener una captura completa. Un registro con firma inválida se descarta íntegro.

Cuando ya haya alturas, contar cinco intentos como máximo por secuencia: captura inicial y esperas mínimas de 3, 6, 12 y 24 segundos. Una captura completa termina la secuencia. Tras agotar el límite, abrir el mapa, cambiar el zoom o recibir avisos repetidos no reactiva ese chunk mientras permanezca cargado. Cada cinco segundos se liberan los agotados cuya descarga se haya detectado. Volver a entrar al mundo también reinicia el contador. Revisar `Retries`, `below 90%` y `exhausted` en el registro.

En copias SP y MP con diagnóstico, cruzar terreno nuevo con el minimapa y luego con M abierto. Medir en vídeo los huecos de 1–3 s. Antes del autoguardado, desplazar la vista fuera del área, cambiar el zoom y regresar: debe mantenerse el terreno nuevo. Contrastar `Saving game world....` de `client-chat.log` con `World save requested` y `World save processed` de Atlas. Comprobar al volver a entrar que se conservaron tanto los cambios del autoguardado como los posteriores guardados al salir.

**Regresión pendiente en juego:** con un área de mapa de 1200 × 800, comparar la misma zona explorada al acercar, alejar hasta 0,25 y volver a acercar. Repetir tras cerrar y abrir el mapa. Comprobar que las zonas conocidas conservan su cobertura al terminar la carga, que los huecos cercanos se completan al recibirse el terreno y que las zonas desconocidas quedan transparentes. Falta medir el coste y validar la primera vista. La activación de uso normal permanece bloqueada.
