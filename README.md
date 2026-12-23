# Vintage Story Mods — Monorepo

Monorepo de desarrollo de mods para **Vintage Story** en C# (`.NET 10.0`, `Nullable` habilitado). Toda la guía de ingeniería, flujo **ODD**, reglas **SOLID / TDD / Zero Dead Code** y convenciones se administran desde [`AGENT.md`](AGENT.md).

---

## 📁 Estructura del Repositorio

```text
vintage-story-mods/
├── AGENT.md                        # Flujo ODD y reglas obligatorias de ingeniería
├── README.md
├── roadmap.md                      # Ideas futuras: prioridades, siguiente paso y buzón sin ODD
├── VintageStoryMods.sln
├── docs/
│   └── mod-publisher-guide.md      # Buenas prácticas de publicación y datos por mod
├── odd/
│   └── tasks/                      # Seguimiento persistente de tareas sustanciales
├── modules/
│   ├── ui/                          # Sistema UI compartido (compile-time, sin DLL)
│   │   ├── UI.props                 # Incluye componentes concretos por mod
│   │   ├── UI.csproj
│   │   └── src/
│   │       ├── Theme/SystemUITheme.cs
│   │       └── Components/...
│   ├── setting/                    # Módulo compartido de settings por fuente (Setting.props + hub de versión dominante)
│   │   ├── Setting.props
│   │   └── src/
│   └── utils/
│       ├── Utils.props
│       ├── Utils.csproj
│       └── src/Debug/ModDebug.cs
├── scripts/
│   ├── bump-mods.mjs               # Bump SemVer, tags y changelogs congelados
│   ├── publish-moddb.mjs           # Publicación de releases y descripción a ModDB
│   ├── update-publish-options.mjs  # Refresca el desplegable de tags de Publish to ModDB
│   ├── package-mods.ps1            # Compilación, empaquetado (.zip) y despliegue aislado
│   ├── mod-dev.ps1                 # Despliegue Debug del cliente (carpetas *-dev) y restauración
│   ├── start-local-test-server.ps1 # Servidor dedicado local aislado para pruebas MP
│   └── start-multiplayer-dev.ps1   # Despliegue manual MP en el cliente habitual
├── mods/
│   ├── comerciantes/               # Traders Overhaul (tradersoverhaul)
│   │   ├── Comerciantes.csproj
│   │   ├── modinfo.json
│   │   ├── balance.md              # Referencia numérica de economía y saturación
│   │   ├── assets/tradersoverhaul/ # JSON, texturas e i18n (en, es-es, es-419, ru)
│   │   ├── publisher/              # description.html, metadata.md, moddb.json, images/, screenshots/
│   │   └── src/
│   └── seraph-qol/                 # Seraph QoL (seraphqol)
│       ├── SeraphQoL.csproj
│       ├── modinfo.json
│       ├── assets/seraphqol/       # JSON, shaders, iconos SVG e i18n (en, es-es, es-419, ru)
│       ├── publisher/              # description.html, metadata.md, moddb.json, images/, screenshots/
│       └── src/
└── tests/
    ├── SystemUI.Tests/
    ├── Comerciantes.Tests/
    └── SeraphQoL.Tests/
```

---

## 🧩 Mods en este Monorepo

| Mod | `modid` | Lado | Publicación | Descripción |
| :--- | :--- | :--- | :--- | :--- |
| **Traders Overhaul** | `tradersoverhaul` | `Universal` | [`publisher/`](mods/comerciantes/publisher/metadata.md) / [`balance.md`](mods/comerciantes/balance.md) | Rediseño integral de la economía de comerciantes, afinidades, demanda diaria, saturación y directorio global. |
| **Seraph QoL** | `seraphqol` | `Universal` | [`publisher/`](mods/seraph-qol/publisher/metadata.md) | Suite modular de UX/QoL (inventario, calculadora de aleaciones, menús radiales, indicadores de slots/fauna, refill, rastreo y rebalanceo de fauna). |

### Módulos compartidos

- **`modules/setting`** — Módulo de settings integrado por fuente en ambos mods: motor de settings, proveedores, persistencia JSON/SaveGame, sincronización MP, permisos y diálogo propio (`Ctrl+Alt+O`) construido sobre `SystemUI` con estilo vanilla. Un hub en runtime coordina las copias cargadas y la versión de implementación más reciente (desempate por versión de mod) actúa como host único. Sin dependencias externas ni mod-librería separada.
- **`modules/ui`** — `SystemUI` reúne componentes vanilla de Vintage Story y su tema (`SystemUITheme`): colores, tipografías y métricas compartidas. Cada mod compila los componentes que usa. No requiere ImGui ni un mod de interfaz. Si aún está activo `seraphui`, cada mod avisa en el log para que lo retires manualmente.
- **`modules/utils`** — Utilidades compartidas (`ModDebug` por mod y lado, parsers de valores, i18n, resolución de ítems y compatibilidad legacy).

---

## 🛠️ Verificación y Entorno de Desarrollo

1. **.NET SDK**: `.NET 10.0 SDK` (`TargetFramework: net10.0`).
2. **Variables de Entorno**:
   - `VINTAGE_STORY`: ruta de instalación del juego (por defecto `%appdata%\Vintagestory`).
   - `VINTAGE_STORY_DATA`: ruta de datos del juego (por defecto `%appdata%\VintagestoryData`).
3. **Comandos estándar**:
   ```pwsh
   dotnet test VintageStoryMods.sln --no-restore -m:1
   pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly
   npm ci
   npm test
   ```
   La publicación a ModDB se hace con el workflow manual **Publish to ModDB** (o localmente con `scripts/publish-moddb.mjs`). El tag se elige desde un desplegable que se refresca automáticamente al empujar un tag (`Refresh ModDB publish options`). Requiere el secret `VSMODDB_COOKIE`; ver [`docs/mod-publisher-guide.md`](docs/mod-publisher-guide.md#4-publicación-automática-a-moddb-github-actions).
4. **Herramientas de Inspección recomendadas**:
   - [ILSpy](https://github.com/icsharpcode/ILSpy) o [JetBrains dotPeek](https://www.jetbrains.com/decompiler/) para analizar `VintagestoryAPI.dll`, `VintagestoryLib.dll` y `VSEssentials.dll`.
5. **Depuración en juego (VS Code, `Run and Debug`)**: los perfiles con mods compilan en `Debug` y activan `VSMODS_DEV_MODE=1` para el proceso del juego. Para depurar un servidor dedicado, define la variable al arrancar ese proceso o usa los ajustes de servidor. Seraph QoL también admite `SERAPHQOL_DEV_MODE=1`.
   - Sin variables de entorno, usa `Ctrl+Alt+O`. Seraph QoL separa `EnableDebugLogging` (cliente) de `EnableServerDebugLogging` (servidor). Traders Overhaul usa `EnableDebugLogging` en sus ajustes de servidor. Los diagnósticos se envían al log de depuración de cada lado con el prefijo `[mod:categoría]`, sin mensajes en el chat.
   - F5 reutiliza la sesión de `%LOCALAPPDATA%\VintageStoryMods\vanilla-sp`, compila la selección con Diagnostics y retira los mods al cerrar el cliente. [Preparación, recarga en caliente y recuperación](mods/seraph-diagnostics/README.md).
   - **SP**: Vanilla, SeraphAtlas, SeraphQoL, TradersOverhaul y All Mods abren directamente `Saves/vanilla.vcdbs`. Cambiar de perfil conserva todos los cambios de la partida.
   - **`MP: All Mods Diagnostics`** arranca el servidor dedicado local y conecta el mismo cliente a `127.0.0.1:42421`. El servidor guarda su propio mundo y sigue activo al salir. Para actualizar sus mods, ciérralo con Ctrl+C antes de volver a lanzar.
   - Servidor suelto (sin VS Code): `pwsh -File scripts/start-local-test-server.ps1 -Build -Visible -Wait` (acepta `-Mods seraphqol|tradersoverhaul`, `-Port`, `-Fresh`, `-Foreground` y `-Stop`). El servidor local habilita el mapa en color para todos los roles.
   - Para ver los tiempos y bytes asignados en búsqueda, construcción de candidatos, planificación y render de objetos del suelo, busca `[SeraphQoL:GroundItem/Perf]` en los logs de depuración del cliente.
   - Para reproducir los microtirones, anotar el frametime y comparar el mismo combate/loot con `EnableGroundItemHighlight` activado y desactivado.
