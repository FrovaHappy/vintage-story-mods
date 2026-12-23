# Seraph Diagnostics · desarrollo local en Windows

Probado por compilación con Vintage Story 1.22.7, .NET 10, PowerShell 7 y Node 25.2.1 (`node:sqlite`). Instala el juego en su ubicación predeterminada o define `VINTAGE_STORY`. Abre la raíz del repositorio. Los perfiles, ensayos e informes quedan en `%LOCALAPPDATA%\VintageStoryMods`, fuera del repositorio. Las copias de trabajo del mismo usuario de Windows comparten ese directorio. Los perfiles contienen datos de sesión: comparte únicamente los informes necesarios de `diagnostics`.

## Preparar una vez

1. Pulsa F5 con **SP: Vanilla Diagnostics**. Todos los lanzamientos usan `%LOCALAPPDATA%\VintageStoryMods\vanilla-sp`. Si se abre la preparación, inicia sesión, crea un mundo llamado `vanilla` con colores precisos, entra, guarda y cierra el juego. También puedes ejecutar **SP: Prepare world**.
2. Elige Vanilla (solo Diagnostics), Atlas, QoL, Traders o All Mods. Los cinco perfiles SP usan `Saves/vanilla.vcdbs` directamente. F5 conserva el progreso sin clonar la partida ni consultar `worlds.json`. Atlas requiere [permisos y consentimiento](../seraph-atlas/docs/validation.md).
3. **MP: All Mods Diagnostics** usa la misma cuenta y configuración y conecta al servidor local, que guarda su propia partida. Diagnostics mide el cliente. Cierra el juego para cambiar de selección; el lanzador retira los mods desplegados al terminar.

## Probar cambios sin cerrar el cliente

- **C#**: en la configuración de usuario de VS Code con [C# Dev Kit](https://code.visualstudio.com/docs/csharp/debugging#_hot-reload), activa `csharp.experimental.debug.hotReload`. Inicia con F5 y prueba un cambio dentro de un método con `Ctrl+Shift+Enter` o al guardar con `csharp.debug.hotReloadOnSave`. Comprueba en la salida de Hot Reload que se aplicó. Depende del depurador y de los símbolos del ensamblado cargado. El servidor dedicado se ejecuta aparte.
- **Recursos**: el lanzador copia el resultado de compilación. Actualiza el archivo en `vanilla-sp/Mods/<modid>-dev/assets/` además del original y usa `.reload lang`, `.reload textures`, `.reload shapes` o `.reload shaders` según corresponda. La copia desplegada se elimina al salir.
- **Mundo**: [Vintage Story](https://wiki.vintagestory.at/Modding:Modding_Efficiently) documenta `Ctrl+F1` para recargar el mundo. Si Hot Reload rechaza el cambio o necesitas sustituir DLL o cambiar la selección, cierra el cliente y vuelve a pulsar F5.

Se comprobó el análisis de argumentos con `dotnet "$env:LOCALAPPDATA/VintageStoryMods/game/Vintagestory.dll" "--dataPath=$env:LOCALAPPDATA\VintageStoryMods\test with spaces" "--openWorld=Seraph Reference" --version` (1.22.7). Esto no inicia una partida. El cliente añade `.vcdbs` y puede crear un mundo si falta el archivo. Si falla la preparación previa, cancela la depuración. Nunca elijas continuar tras un error.

## Recuperación

Tras una interrupción, cierra el juego y detén la compilación y el depurador. Ejecuta **SP: Recover deployment** (`node scripts/sp.mjs recover`). Solo retira carpetas cuyo marcador coincide con el bloqueo. Para empezar de cero, aparta la partida `vanilla.vcdbs` junto con sus diarios con el juego cerrado y crea otra con el mismo nombre. Los ensayos comparativos que se ejecutan expresamente sí crean copias temporales.

## Preparar terreno manualmente (opcional)

Abre **SP: Vanilla Diagnostics** con F5. Sitúate en el centro de la zona de prueba, en la dimensión principal y sin otros jugadores. Usa el chat:

- `/diagterrain` muestra ayuda o el progreso actual.
- `/diagterrain start` prepara solo el terreno. El círculo de 1.200 bloques incluye 4.421 columnas cuyos centros están dentro del radio desde el centro del chunk inicial. Se cargan las existentes y se generan las que falten en 311 lotes de hasta 16 columnas.
- `/diagterrain discover` prepara el mismo terreno y solicita a Vanilla que lo dibuje sin mover al jugador. El minimapa puede permanecer abierto.
- `/diagterrain tour` recorre la zona por teletransporte. Anota tu modo de juego, desmonta, ajusta la visión a 320 bloques o más y usa `/gm spectator`. Quédate en ese modo durante las 45 paradas. Al completar o cancelar, espera el mensaje de regreso antes de restaurar el modo anterior. Si se interrumpe la sesión, usa `/diagterrain return` en modo espectador en la dimensión principal para recuperar la posición guardada.
- `/diagterrain cancel` detiene nuevas solicitudes. La petición en curso puede terminar y los cambios realizados permanecen en la partida.

`discover` y `tour` funcionan sin ejecutar `start` primero. Verifican en modo de solo lectura que cada coordenada tenga datos en `mappiece`. Admiten exploración previa y no validan el color de cada píxel. Ambos modifican la partida. El límite de espera es de 30 s por grupo o 60 s por traslado y por verificación en `tour`. Repite desde el mismo lugar para aprovechar lo guardado. Consulta `Terrain:`, `Tour:` y `Map verified:` en `vanilla-sp/Logs/server-main.log` y `Map group` en `client-main.log` si hay fallos. Requiere `controlserver` y solo se registra en el servidor integrado del perfil manual, fuera de los ensayos. Sal normalmente para guardar antes de clonar la partida.

## Comparar Vanilla y Atlas desde VS Code

Al salir cada cliente de ensayo, el lanzador pide a SQLite que consolide los WAL pendientes de la copia y comprueba su integridad antes de medir tamaños. Si hay un bloqueo, un diario de reversión pendiente o un fallo de verificación, el ensayo se detiene. Conserva los archivos y repite la prueba con el juego cerrado. Los perfiles persistentes mantienen la comprobación estricta de diarios.

1. Cierra el juego. En `Tasks: Run Task` selecciona **SP: Benchmark Vanilla vs Atlas** (`node scripts/sp.mjs benchmark`). Se crean dos copias de la partida Vanilla cerrada, independientes de los perfiles F5.
2. Ambos clientes reutilizan temporalmente la sesión y los gráficos de Vanilla SP. Si la sesión caducó, renuévala en Vanilla SP antes de repetir la prueba. Si aparece el diálogo de Atlas, revisa el consentimiento y sal por completo. Rechazar cancela el ensayo. El lanzador restaura la copia de medición después de este paso.
3. Deja el juego en primer plano sin tocar los controles. Se ejecutan primero las dos entradas de Atlas y después las dos de Vanilla, unos diez minutos en total más cargas. Cada ruta incluye 30 s de reposo, zoom, cuatro desplazamientos, diez reaperturas, cincuenta cambios de zoom y 60 s finales. El lanzador solicita el cierre normal al terminar. Si el cliente no responde o tarda más de ocho minutos en completar la ruta, consulta la terminal y ciérralo normalmente.
4. Consulta `trials/<ensayo>/comparison.md` y `comparison.json` dentro del directorio local. Solo las primeras entradas comparten el estado inicial. Las reentradas incluyen tiempos y comprueban que persisten todas las coordenadas de la primera salida. Las rutas interrumpidas, la pérdida de coordenadas y las sesiones incompatibles impiden publicar la comparación. Los directorios de ensayo pueden contener credenciales: conserva solo los informes si vas a eliminar las copias con el juego cerrado.

Para la muestra pequeña usa **SP: Benchmark Vanilla vs Atlas (Small)** (`node scripts/sp.mjs benchmark-small`). Requiere `vanilla-sp/Saves/Seraph Reference.vcdbs` con identidad distinta de `vanilla.vcdbs` y mapa explorado. El informe incluye la cantidad inicial de chunks.

El benchmark aplica un mínimo de 320 bloques de visión en ambas copias para favorecer el guardado por lotes de Vanilla. Antes de iniciar el cliente se leen las coordenadas en una copia auxiliar para evitar dejar diarios en el origen de la migración. Se exige conservarlas desde la primera salida. Si la base de mapa inicial del ensayo normal sigue vacía, conserva tiempos y RAM e indica `coverageVerified: false`. Los perfiles F5 y el comando `trial` mantienen la distancia original.

## Estrés y recuperación de Atlas

`SP: Atlas Stress` (`node scripts/sp.mjs stress`) prepara dos copias de la misma partida Vanilla explorada. Cada copia requiere su propio consentimiento de Atlas. Tras aceptar y cerrar ambos clientes, se ejecutan cuatro rutas automáticas. `stress-v1` añade dos barridos de 9 × 9 posiciones a distinto zoom, separados 256 bloques, sin mover al jugador. La presión procede de cargar y reemplazar texturas.

Entre entradas, con el cliente cerrado, se invalida la suma de comprobación de un registro íntegro cerca del jugador en cada base Atlas desechable. Al volver se verifica la integridad del mismo registro y la conservación de coordenadas. El refresco inicial también puede recuperarlo. `trials/<ensayo>/stress.md` y `stress.json` distinguen fallos aislados y repetidos, páginas muestreadas, RAM del proceso y crecimiento por componente. El límite de 128 páginas se comprueba sobre muestras de un segundo. RAM y latencia se informan sin umbral hasta disponer de una referencia medida.

## Medir

En Detailed o Trace con funciones activas, `summary.md` y `metadata.json` agrupan llamadas, media, máximo y tiempo total de seis funciones de QoL, apertura y cierre de Setting y actualizaciones del directorio por número de comerciantes conocidos (0, 1–10, 11–50, 51+). Al abrir Setting se cuentan proveedores distintos y registros duplicados. Una operación ausente no tiene medición.

- Los perfiles **Diagnostics** añaden el observador. Basic registra fotogramas y recursos; Detailed incluye operaciones de los mods; Trace aumenta la frecuencia durante 60 s y vuelve a Detailed. Off detiene las muestras. `Shift+F3` alterna el panel por defecto. En Setting puedes elegir `Shift+F8`, `Shift+F9` o `Shift+F10`; cambiar la tecla requiere volver a entrar.
- Al salir, consulta `diagnostics/<sesión>/{summary.md,metadata.json,series.csv,operations.jsonl}`. La navegación corresponde al mapa abierto. Carga y salida solo cubren fotogramas observados por el renderizador. La CPU, las asignaciones y las recolecciones son acumuladas del proceso. La RAM máxima es el mayor valor muestreado.
- `panelCost` separa el tiempo medio del dibujo y la regeneración de la textura en milisegundos. Son tiempos del hilo del cliente; no miden la GPU. Sin muestras, la media queda en `null`. El panel calcula los FPS desde su apertura y tarda un segundo en aparecer.
- Tras cerrar el cliente, `growth/` registra por perfil los bytes antes, después y la diferencia de la partida, el mapa vanilla, las bases de Atlas, sus respaldos y otros archivos de Atlas. El total cubre esos conceptos. Las bases se cuentan sin compactar; el crecimiento no equivale a B/chunk. Con diarios pendientes, el inventario se interrumpe.
- `node scripts/sp.mjs trial vanilla-diag atlas-diag` usa la misma preparación que el benchmark. En cada entrada de medición espera el mensaje final y cierra normalmente. Cada par es una repetición independiente. El comparador exige la señal de activación de la capa Atlas.
- `trial` y `benchmark` copian `clientsettings.json` desde Vanilla SP y ajustan la ruta de mods de cada copia. Al terminar o gestionar un error eliminan los archivos temporales sin escribir en el original. Tras un cierre forzado del lanzador pueden quedar archivos de sesión en `trials/`. No compartas esa carpeta.
- `node scripts/sp.mjs compare <idReferencia> <idCandidato>` muestra diferencias candidato menos referencia. Usa los nombres de las carpetas de informe. Se rechazan sesiones persistentes, incompletas, con pérdidas, con panel visible o sin escenario e instantánea comunes.
- Al modificar el catálogo regenera las tareas desde la raíz con `node scripts/sp-vscode.mjs`. Comprueba los perfiles con `node --test scripts/sp.test.mjs`.
