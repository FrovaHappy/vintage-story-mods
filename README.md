# Vintage Story Mods — Monorepo

Monorepo de desarrollo de mods para **Vintage Story** en C# (`.NET 10.0`, `Nullable` habilitado). Toda la guía de ingeniería, flujo **ODD**, reglas **SOLID / TDD / Zero Dead Code** y convenciones se administran desde [`AGENT.md`](AGENT.md).

---

## 📁 Estructura del Repositorio

```text
vintage-story-mods/
├── AGENT.md                        # Flujo ODD y reglas obligatorias de ingeniería
├── README.md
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
│   └── utils/
│       ├── Utils.props
│       ├── Utils.csproj
│       └── src/Debug/ModDebug.cs
├── scripts/
│   ├── bump-mods.mjs               # Bump SemVer, tags y changelogs congelados
│   ├── publish-moddb.mjs           # Publicación de releases y descripción a ModDB
│   ├── update-publish-options.mjs  # Refresca el desplegable de tags de Publish to ModDB
│   └── package-mods.ps1            # Compilación, empaquetado (.zip) y despliegue aislado
├── mods/
│   ├── comerciantes/               # Traders Overhaul (tradersoverhaul)
│   │   ├── Comerciantes.csproj
│   │   ├── modinfo.json
│   │   ├── balance.md              # Referencia numérica de economía y saturación
│   │   ├── assets/tradersoverhaul/ # Config, ConfigLib e i18n (en, es-es, es-419, ru)
│   │   ├── publisher/              # description.html, metadata.md, moddb.json, images/, screenshots/
│   │   └── src/
│   └── seraph-qol/                 # Seraph QoL (seraphqol)
│       ├── SeraphQoL.csproj
│       ├── modinfo.json
│       ├── assets/seraphqol/       # ConfigLib, shaders, iconos SVG e i18n (en, es-es, es-419, ru)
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

- **`modules/ui`** — Sistema de componentes de interfaz (`SystemUITheme`, `UiDialogBase`, `UiComposerExtensions`, etc.). Se compila por componente dentro de cada mod: ningún mod enlaza DLL ni dependencia de runtime.
- **`modules/utils`** — Utilidades compartidas (`ModDebug` en esta etapa). Expansión futura: parsing de config, i18n, matchers de patrones y helpers de UI.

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
5. **Depuración en juego de SeraphQoL**:
   - En VS Code, ejecutar `Vintage Story - SeraphQoL Dev` desde `Run and Debug`. Compila en `Debug`, despliega el mod como carpeta con símbolos y habilita diagnósticos sin eco al chat.
   - Al terminar la sesión de depuración, `postDebugTask` restaura el ZIP de SeraphQoL que estaba instalado. Si el juego sigue abierto, cerrarlo y ejecutar la tarea `Dev: restore SeraphQoL`.
   - Los tiempos y bytes asignados en búsqueda, construcción de candidatos, planificación y render de objetos del suelo se registran en `%APPDATA%\VintagestoryData\Logs\client-main.log` bajo `GroundItem/Perf`.
   - Para reproducir los microtirones, anotar el frametime y comparar el mismo combate/loot con `EnableGroundItemHighlight` activado y desactivado.
