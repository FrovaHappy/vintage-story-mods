# Task: Seraph Diagnostics — arranque directo y medición de rendimiento

- **Origen:** Debug compartido de Seraph Atlas, Seraph QoL y Traders Overhaul.
- **Estado:** `completed` · 2026-12-22 · alcance aceptado para benchmarks de Seraph Atlas
- **Archivos clave:** [VS Code](../.vscode/launch.json), [tareas VS Code](../.vscode/tasks.json), [generador](../scripts/sp-vscode.mjs), [despliegue SP](../scripts/sp.mjs), [ModDebug](../modules/utils/src/Debug/ModDebug.cs), [AtlasSystem](../mods/seraph-atlas/src/AtlasSystem.cs). Nuevos: `modules/diagnostics/`, `mods/seraph-diagnostics/`, `tests/Diagnostics.Tests/`.

## Cierre

Se acepta la herramienta actual para comparar Vanilla y Atlas en copias desechables. El benchmark `map-v2` completó cuatro pasadas con 5.273 coordenadas conservadas tras la reentrada. Los [resultados](../mods/seraph-atlas/docs/performance.md) corresponden a la ejecución con VSync.

Las casillas abiertas conservan el alcance original como referencia. La medición externa, los hitos del mapa sin señal fiable y la automatización adicional de almacenamiento y otros mods quedan fuera de esta entrega. La ejecución de `stress-v1`, la repetición sin VSync y las validaciones pendientes se dejan para la etapa de pruebas de Atlas.

## Objetivo y alcance

Desde una instalación limpia, configurar una sola vez **dos mundos persistentes de SP**. Al iniciar Debug desde VS Code, entrar directamente al mundo asignado sin pasar por el selector. Cambiar la combinación de mods conserva la partida. Medir vanilla y los mods con un protocolo común y conservar los informes fuera de las partidas. La primera entrega debe funcionar sin tener instalada la telemetría.

| Perfil de Debug | Mundo | Componentes adicionales a los oficiales |
| --- | --- | --- |
| Vanilla Clean | Vanilla | Ninguno |
| Vanilla Diagnostics | Vanilla | Solo Seraph Diagnostics, observación pasiva |
| SeraphQoL Only, TradersOverhaul Only | Vanilla | Solo el mod elegido y sus dependencias necesarias |
| SeraphAtlas Only | Creative | Solo Atlas |
| All Mods | Creative | Todos los mods de juego del repositorio |
| Atlas, QoL, Traders o All Mods con diagnóstico | El mismo que sin diagnóstico | Misma selección más Seraph Diagnostics |

Vanilla Clean es el control para medir el coste del observador. Los perfiles MP conservan sus partidas y su flujo de conexión independientes.

## Checklist

**2026-12-22 · Sesiones y ensayos.** Dos informes reales `vanilla-diag` Basic de reposo completos, sin pérdidas. Exclusión de sesiones probada con 15 arranques concurrentes. El panel separa dibujo y regeneración; pendiente medirlo en pantalla. Se verificaron 201 chunks en la [muestra pequeña](../mods/seraph-atlas/docs/performance.md). El lanzador registra crecimiento por perfil, separa la entrada de consentimiento y exige activación de Atlas para comparar. Pendiente ejecutar la ruta en ambos tamaños y verificar la reentrada.

Implementación: [preparación, recuperación y ensayos](../mods/seraph-diagnostics/README.md). `scripts/sp.mjs` fija `Saves/Seraph Reference.vcdbs` en cada raíz y comprueba `SaveGame.SavegameIdentifier` antes de desplegar. La captura se compila por fuente y se activa únicamente en perfiles instrumentados.

**2026-12-22 · Verificación parcial.** 1.1 y 1.5: comprobados argumentos en 1.22.7 y correspondencia estática de los diez perfiles; faltan F5 y persistencia real en VS Code. 4.1: detección por fotograma de apertura, cierre, zoom y arrastre; hitos sin señal fiable declarados en el informe. 6: panel, traducciones, atajo y duración de dibujo implementados; coste pendiente. 7: ruta y límites probados con reloj simulado; faltan reentrada, cobertura y escenarios de estrés. 8: sondas para Setting, seis renderizadores de QoL y directorio de comerciantes; faltan escenarios en partida. Excepción TDD: integración visual, HUD y control del mapa se verifican por compilación y requieren prueba manual.

### 1 · Configuración inicial y arranque directo

- [ ] 1.1 Verificar en el cliente instalado el mecanismo de apertura directa de una partida concreta, incluida la depuración con rutas con espacios. Validar primero Vanilla Clean sin inyectar código ni instalar mods. Documentar la versión y el comando probado.
- [x] 1.2 Ofrecer una tarea de preparación desde cero. Crear dos directorios de datos locales fuera del repositorio bajo `%LOCALAPPDATA%\VintageStoryMods`, `vanilla-sp` y `mods-sp`. Completar autenticación y configuración inicial cuando el juego lo requiera. No copiar credenciales, importar perfiles antiguos ni depender de la carpeta de datos habitual.
- [x] 1.3 Crear una partida de referencia limpia y, con el juego cerrado, inicializar la segunda a partir de una copia independiente con el mismo terreno, exploración y ajustes. Registrar localmente para cada destino la raíz, ruta relativa de la partida e identidad esperada. Distinguir copias por raíz y ruta incluso si conservan el mismo identificador interno. Repetir la preparación conserva los avances de ambas.
- [x] 1.4 Centralizar resolución de perfiles y despliegue en los scripts compartidos. Probar antes de integrar: raíz equivocada, destinos coincidentes, partida ausente, identidad distinta, sesión en uso, mods inesperados y despliegue interrumpido. Ante fallo, detener el lanzamiento con una indicación de reparación; nunca elegir la partida más reciente, crear otra o abrir el perfil personal.
- [ ] 1.5 Integrar las tareas de VS Code. F5 valida el destino, prepara exclusivamente la selección indicada y adjunta el depurador al cliente que abre esa partida. Al salir retirar solo el despliegue gestionado. Conservar mapas, ajustes y partidas. Rechazar una segunda instancia sobre el mismo destino.
- [x] 1.6 Adaptar el aislamiento de `SERAPH_ATLAS_SP` al mundo Mods y retirar la dependencia del perfil exclusivo `atlas-sp`. Respetar permisos, consentimiento, respaldo y escritor único de Atlas. Al alternar perfiles sin Atlas, distinguir la persistencia del mundo de la cobertura del mapa. No migrar ni sincronizar cartografía automáticamente.
- [ ] 1.7 Validar en VS Code: crear un cambio reconocible con Atlas, reiniciar con All Mods, comprobar que persiste y que Vanilla permanece intacto. Repetir en sentido inverso con Vanilla, QoL y Traders. Verificar entrada directa sin clics tras la preparación, módulos cargados y ausencia de cambios en el perfil personal.

**Cierre de la primera entrega:** todos los perfiles sin telemetría arrancan en el destino correcto desde una instalación limpia. La configuración inicial y la recuperación explícita son las únicas operaciones que requieren seleccionar o crear partidas.

### 2 · Sesiones y métricas compartidas

- [x] 2.1 Mantener `ModDebug` para mensajes y crear contratos de sesión, contador, intervalo y distribución. Una sesión por proceso con fuentes por mod y lado; probar reloj, concurrencia, cancelación, reinicio y cierre sin duplicados.
- [x] 2.2 Implementar Seraph Diagnostics como mod exclusivo de desarrollo, sin contenido persistente en el mundo. Integrar los perfiles instrumentados de la tabla. Excluirlo del despliegue normal y de los paquetes públicos.
- [x] 2.3 Definir Off, Basic, Detailed y Trace temporal. Usar búferes acotados, escritura por lotes fuera del render y contador de muestras descartadas. Probar disco lleno, cierre incompleto y desactivación.

### 3 · Rendimiento general

- [x] 3.1 Medir tiempos de fotograma, mediana, p95, p99, FPS, mínimos del 1 % y recuentos sobre 16,67/33,33/50/100 ms. Separar carga, reposo, navegación y salida.
- [x] 3.2 Muestrear CPU, RAM residente y pico, memoria administrada, asignaciones, recolecciones y E/S disponibles. Identificar alcance y unidades; no forzar recolecciones ni atribuir al mod toda la memoria del proceso.
- [ ] 3.3 Alternar Vanilla Clean y Vanilla Diagnostics sobre estados equivalentes. Usar medición externa común para comparar ambos. Objetivo Basic: menos de 1 % de incremento en la mediana del tiempo por fotograma y menos de 16 MiB adicionales de RAM. Registrar dispersión y repetir si el ruido impide concluir.

### 4 · Mapa vanilla y Atlas

- [ ] 4.1 Instrumentar en modo observación la apertura, primera imagen, vista completa, reapertura, cambios de zoom, desplazamiento y guardado del mapa. Validar los hitos por versión y declarar como no disponibles las métricas sin señal fiable. Separar el guardado del mundo.
- [x] 4.2 Incorporar en Atlas tiempos de lectura, captura, preparación y subida de texturas, páginas, colas, huecos, reintentos y reparaciones. Distinguir vista fría, precargada y reutilizada.
- [ ] 4.3 Cubrir [Atlas 1.3](seraph-atlas.md) con muestras pequeña y muy explorada. Comparar B/chunk en copias compactadas con coordenadas, píxeles, capas y tamaño de página idénticos según el [protocolo](../mods/seraph-atlas/docs/performance.md). Informar por separado del crecimiento de cada partida.
  - [x] Preparar `benchmark-small` desde la referencia independiente de 201 chunks. Comprobar la cobertura desde la primera entrada y aislar la lectura inicial de las copias de juego.
  - [x] Completar cuatro pasadas pequeñas en el cliente y verificar las 301 coordenadas finales en ambos perfiles.

### 5 · Informes y comparación

- [x] 5.1 Generar en `%LOCALAPPDATA%\VintageStoryMods\diagnostics\<sesión>\` un resumen Markdown, metadatos JSON, series CSV y operaciones JSONL. Registrar versiones del juego, mods y módulos, configuración gráfica, escenario, repeticiones, estado inicial, nivel de diagnóstico y pérdidas de muestras. Omitir credenciales e identificadores personales.
- [x] 5.2 Comparar únicamente sesiones compatibles. Si los mundos han evolucionado por separado, preparar copias de ensayo desechables desde una misma instantánea cerrada. No sustituir los dos mundos persistentes. Conservar referencias y marcar diferencias de configuración, sesiones incompletas y métricas ausentes.

### 6 · Panel y Setting

- [ ] Integrar nivel, categorías y atajo configurable con Setting. Panel ocultable sin detener la captura. Localizar en `en`, `es-es`, `es-419` y `ru`. Medir el coste del panel por separado.

### 7 · Escenarios repetibles

**Preparación manual.** `/diagterrain start` prepara el terreno, `/diagterrain discover` solicita la cobertura sin desplazamiento y `/diagterrain tour` recorre 45 paradas en modo espectador. Se excluyen de los ensayos automáticos. En Vanilla Diagnostics se completó el recorrido de 1.200 bloques y se verificaron las 4.421 columnas tras cerrar el juego. Pendiente validar el regreso, la cancelación y la reentrada en juego.

**Sesión local de ensayos.** Por solicitud del usuario, `trial` y `benchmark` reutilizan la sesión y los gráficos de Vanilla SP mediante copias temporales de `clientsettings.json` dentro de `VintageStoryMods/trials`. Se retiran al finalizar. La preparación inicial de perfiles de 1.2 sigue sin importar credenciales.

**2026-12-22 · Automatización.** [SP: Benchmark Vanilla vs Atlas](../mods/seraph-diagnostics/README.md) completó cuatro rutas `map-v2` por muestra en el cliente 1.22.7, primero Atlas y después Vanilla. Cero muestras perdidas, Atlas activo en ambas entradas y 5.273 y 301 coordenadas conservadas por mapa tras reentrar. [Resultados y límites](../mods/seraph-atlas/docs/performance.md).

- [x] Automatizar una ruta con 30 s en reposo, primera apertura, barrido de zoom y desplazamiento en cuatro direcciones, diez reaperturas, cincuenta cambios de zoom y 60 s de reposo final. Verificar cobertura y tiempos tras salir y volver a entrar. Definir límites de espera y excluir ejecuciones interrumpidas.
- [x] Añadir escenarios de presión de memoria, crecimiento, reparación y reentrada exclusivamente en copias desechables. Comparar con referencias versionadas y reportar regresiones reproducibles.

`SP: Atlas Stress` completó cuatro rutas `stress-v1` sin VSync el 22/12/2026. Las dos copias conservaron las 5.273 coordenadas, recuperaron el registro alterado y alcanzaron 127 páginas muestreadas. [Referencia inicial de tiempos y RAM](../mods/seraph-atlas/docs/performance.md). Pendiente repetir para definir umbrales de regresión.

### 8 · Integración y cierre

Los informes Detailed y Trace agrupan los costes de Setting, QoL y directorio por tamaño, y los recuentos de proveedores y duplicados al abrir Setting. Pendiente validación en juego con y sin instrumentación.

- [ ] Extender los escenarios a apertura y cierre de Setting, coste por función de QoL y densidad de comerciantes. Validar convivencia de proveedores, ausencia de duplicados y funcionamiento sin Diagnostics.
- [ ] En cada entrega aplicar TDD a la lógica, verificar en juego los hitos visuales, revisar código muerto, documentar preparación y resultados, ejecutar las pruebas de la solución y `scripts/package-mods.ps1 -BuildOnly`. Verificar que los paquetes públicos quedan libres de instrumentación exclusiva de desarrollo.
