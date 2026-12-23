# AGENT.md — Guía de Ingeniería para Agentes

Flujo y reglas obligatorias para mods en este monorepo (`VintageStoryMods.sln`).

## 1. Contexto

- **Stack**: C# `.NET 10.0` (`Nullable` on) sobre la API de Vintage Story (`VintagestoryAPI`, `VSEssentials`, `VSSurvivalMod`, `0Harmony`, `protobuf-net`, `Newtonsoft.Json`, `cairo-sharp`).
- **Código en inglés**: identificadores, claves JSON/config y changelogs, siempre.
- **Mods** (i18n: `en`, `es-es`, `es-419`, `ru`; módulo compartido de settings integrado por fuente):
  - `mods/comerciantes` (`tradersoverhaul`): economía, sync cliente/servidor, parches Harmony.
  - `mods/seraph-qol` (`seraphqol`): suite de calidad de vida.
- **modules/setting**: módulo de settings compartido por fuente (`Setting.props`, motor de settings, persistencia SP/MP, red/permisos, diálogo propio y textos genéricos). Cada mod lo compila dentro de su ensamblado y un hub en runtime elige como host único la copia con la versión de implementación más reciente (desempate por versión de mod); no existe mod-librería ni dependencia externa (`GuiDialogSettings` sobre `SystemUI`, estilo vanilla VS).
- **`modules/`** (`ui`, `utils`, `setting`): código compartido, incluido por fuente con `<Compile Include>` + `<Link>`; nunca `ProjectReference` ni DLL ni dependencia de mod.
- **`seraphui` legado**: si sigue instalado, cada mod emite un warning de consola indicando que ya no es requerido y debe eliminarse. No borrar nada automáticamente.
- **Tests (xUnit)**: `tests/{SystemUI,Utils,Setting,Comerciantes,SeraphQoL}.Tests`.
- **Config**: archivos `.json` en `ModConfig/` (`<modid>.json` cliente / `<modid>-server.json` servidor) y capas de mundo en `SaveGame.StoreData` mediante `modules/setting`. Sin comandos de chat ni overrides `/worldconfig`. Toda opción vive en su clase `*Config`, expuesta con `SettingDescriptor` dentro de un `ISettingsProvider`; el diálogo se abre con `Ctrl+Alt+O`.
- **Publicación**: `mods/<mod>/publisher/` (`description.html`, `metadata.md`, `images/`, `screenshots/`, `moddb.json` con `gameVersions`) según [`docs/mod-publisher-guide.md`](docs/mod-publisher-guide.md). El `.csproj` enlaza `publisher\images\modicon.png` como `<Link>modicon.png</Link>` y `modinfo.json` declara `"iconPath": "modicon.png"`. La subida a ModDB se automatiza con `scripts/publish-moddb.mjs` y el workflow manual `Publish to ModDB` (requiere el secret `VSMODDB_COOKIE`). El desplegable de tags se mantiene con `scripts/update-publish-options.mjs` y el workflow `Refresh ModDB publish options`.
- **Verificación**:
  - `dotnet test VintageStoryMods.sln --no-restore -m:1`
  - `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`
  - Seraph Atlas: al cerrar cada tarea, incluso puntual, añadir una entrada al [registro de rendimiento y almacenamiento](mods/seraph-atlas/docs/performance.md). Comparar almacenamiento en B/chunk con datos y condiciones idénticos según ese protocolo. Identificar la compilación probada y dejar explícitas las mediciones pendientes.

- **Acción de depuración recomendada**: al terminar cada cambio, indicar en la respuesta qué acción concreta conviene para probarlo y por qué. Elegir la menos disruptiva que permita observar el cambio según la [guía de recarga](mods/seraph-diagnostics/README.md#probar-cambios-sin-cerrar-el-cliente):
  - Solo documentación o pruebas sin cambios en ejecución: **ninguna recarga**.
  - Cambios compatibles dentro de métodos C# en una sesión F5: **Hot Reload** (`Ctrl+Shift+Enter`). Comprobar que se aplicó en la salida del depurador e indicar si hay que repetir una acción o reabrir una ventana para ejecutar el código modificado.
  - Recursos: actualizar también la copia desplegada e indicar el comando `.reload` específico. Si hace falta reinicializar el mundo en SP tras aplicar el cambio, indicar `Ctrl+F1`.
  - Si Hot Reload rechaza el cambio, hay que sustituir DLL, cambiar de perfil o repetir el arranque: cerrar el cliente y volver a iniciar con **F5**. En MP, distinguir cliente y servidor dedicado; indicar por separado si el servidor requiere reinicio.

## 2. ODD — Organic Driven Development

El proceso escala con el tamaño de la tarea:

- **Inline** (correcciones puntuales, renombres, cambios locales): ejecución directa, sin artefactos.
- **Tracked** (features end-to-end, refactors multi-módulo, cambios transversales de red/config, multi-sesión): crear `odd/{feature-slug}.md` **antes de la primera escritura de código**.

### Fases

1. **Explore** (solo lectura): leer código, dependencias, paquetes ProtoBuf, claves `lang` y pruebas antes de modificar. Preguntar al usuario solo ante decisiones realmente ambiguas que el código no resuelva.
2. **Plan**: secuencia concreta basada en hallazgos reales, sin especificaciones especulativas. Si ya existe el ODD, reconciliarlo con el estado del repo y retomar desde ahí.
3. **Implement**: bloques de ~400 líneas modificadas como máximo. TDD por defecto (ver §4); excepciones (render OpenGL/Cairo, APIs visuales del juego) se declaran y se validan por compilación y prueba funcional. Marcar `[x]` en el ODD **apenas** se completa cada punto. Toda feature o cambio visible para el jugador se documenta en `publisher/description.html` y `metadata.md` (y `screenshots/` si toca la UI).
4. **Verify**: correr ambos comandos de verificación tras la última edición, confirmar Zero Dead Code, actualizar `changelogs/unreleased.md` de cada mod afectado, recomendar versión (ver §7) y reportar resultados exactos. `git commit`, `push`, PRs y merges quedan siempre a decisión del usuario.

### Plantilla `odd/{feature-slug}.md`

```markdown
# Task: {Título}

- **Origen:** <mod(s)>
- **Estado:** `in-progress` | `completed` | `blocked`
- **Archivos clave:** `mods/<mod>/src/...`, `tests/<Mod>.Tests/...`

## Objetivo y Alcance

Problema y resultado esperado, en pocas líneas.

## Checklist

- [ ] 1. Contratos / tipos
- [ ] 2. Pruebas unitarias (TDD)
- [ ] 3. Implementación + localización
- [ ] 4. Verificación (tests, `-BuildOnly`, Zero Dead Code)

## Notas

Decisiones técnicas y bloqueos.
```

**Contenido permitido**: objetivo, decisiones cerradas, cómo se implementará, archivos relevantes y checklist. El ODD es un plan del estado objetivo, no un informe: nada de hallazgos, riesgos, alternativas descartadas, dudas abiertas ni análisis de terceros.

## 3. Arquitectura

- **Dominio aislado**: la lógica vive junto a su estado en objetos de dominio (`PriceCalculator`, `InventorySortPlanner`, `AlloyCalculatorLogic`, etc.), no en `ModSystem`, `GuiDialog` ni parches Harmony. Estos solo orquestan (ciclo de vida, eventos, red, settings) y delegan de inmediato.
- **Sin motor en el núcleo**: el dominio no depende de `ICoreAPI`/`ICoreServerAPI`/`ICoreClientAPI`, `GuiComposer` ni Harmony; recibe modelos puros o abstracciones pequeñas (`ISharedStateReader`, `ITraderClientGateway`) y dependencias inyectadas por constructor, para testear sin disco, red ni `Lang.CurrentLocale`.
- **Extensión por datos**: preferir JSON en `assets/<modid>/config/`, tablas y composición antes que cadenas de `if/else`/`switch`.
- **Subclases y dobles de prueba** (`UiDialogBase`, `TestItem`, etc.) respetan el contrato del tipo base.
- **UI**: componer con `modules/ui` sin acoplar estado global del mod.

### DRY y `modules/`

- Todo código usado por más de un mod vive en `modules/` (`ui`, `utils` o un nuevo `modules/<name>`). No duplicar helpers entre mods.
- **Si detectás lógica repetida o candidata a repetirse (en Explore, Plan o al cerrar una tarea sustancial), detené la implementación y preguntá al usuario** si se extrae a `modules/`. No crear copias locales sin confirmación.

## 4. TDD, Localización y Testing

Todo cambio en reglas de negocio, cálculos, config, contratos de red o localización sigue **Red → Green → Refactor**: prueba primero en `tests/<Mod>.Tests` (si la clase no es testeable sin el juego, extraer antes la frontera limpia), implementación mínima, limpieza con todo en verde.

- Los tests no dependen del juego en ejecución: usar stubs (`TestItem`, `TestBlock` en `TestHelpers.cs`) y evitar Cairo/servidores reales.
- Todo texto para el jugador existe en `en.json`, `es-es.json`, `es-419.json` y `ru.json` y pasa `LocalizationTests` (mismas claves, valores no vacíos, mismos marcadores `{0}`..`{n}`, coherencia schema↔claves de localización de proveedores).
- Reportar tests o build como exitosos solo si se ejecutaron tras la última edición.

## 5. Seguridad y Rendimiento

### Seguridad

- **Servidor autoritativo**: validar en servidor toda acción o paquete del cliente (existencia de entidad/slot, rango, permisos, cantidades y precios); nunca confiar en valores calculados por el cliente.
- **Entrada no confiable**: paquetes `[ProtoContract]`, JSON de `ModConfig/` y claves de `lang` se tratan como entrada externa: validar, aplicar límites y usar valores por defecto ante datos inválidos, sin lanzar excepciones que tumben el servidor.
- **Sin secretos ni rutas absolutas** en código, config o logs. Sin `Process`, reflexión ni carga dinámica de ensamblados fuera de Harmony.
- **Parches Harmony mínimos**: preferir `Prefix`/`Postfix` acotados y fallar de forma segura si el objetivo cambia; no sobrescribir métodos completos sin necesidad.

### Rendimiento

- **Hot paths** (`OnGameTick`, render, `OnRenderGUI`, listeners de inventario): sin asignaciones por frame/tick (LINQ, `new` de colecciones, interpolación de strings, lambdas capturantes); reutilizar buffers y cachear resultados.
- **Cairo y texturas**: regenerar solo cuando cambia el estado y liberar los recursos (`Dispose`) de superficies, texturas y handlers.
- **Red**: enviar solo deltas o cambios reales, no por tick; agrupar paquetes y mantener los `[ProtoContract]` compactos.
- **Eventos**: desregistrar listeners y callbacks al descargar o cerrar el diálogo.
- **No optimizar a ciegas**: medir antes de optimizar fuera de los hot paths y no sacrificar claridad sin evidencia.

---

## 6. Zero Dead Code

- Sin código comentado, métodos/clases sin referencias, `using` innecesarios, parámetros o propiedades sin lector, `[ProtoMember]` sin consumidor ni ramas inalcanzables.
- Toda clave `lang` y descriptor de schema tiene uso activo. Al retirar una feature se eliminan también sus archivos, claves, config, docs y pruebas.
- Resolver las advertencias (`CS0168`, `CS0169`, `CS0219`, `CS0414`, `IDE0051`, etc.); no silenciarlas con `#pragma warning disable`.

## 7. Changelog por Mod

Formato [Keep a Changelog 1.1.0](https://keepachangelog.com/en/1.1.0/) + SemVer, alineado con `version` de `modinfo.json` y `publisher/metadata.md`.

- Sin changelog global ni monolítico. Cada mod usa `mods/<mod>/changelogs/`:
  - En desarrollo: solo en `unreleased.md`.
  - Antes de cada viñeta, escribir un comentario propio en una línea: `<!-- change: SQ-034; action: add; summary: Short public summary. -->`. Usar `SQ-` o `TO-` y un ID libre en el ciclo. El resumen es opcional. Para revisar la misma novedad reutilizar su ID con `update` o `fix`. Ver operaciones y ejemplos en [la guía](docs/mod-publisher-guide.md#41-flujo-de-publicación).
  - **Build and Release** congela cada dev en `<objetivo>/v{VERSION}.md`, mantiene `<objetivo>/cycle.json` y reinicia `unreleased.md`. Las estables generan `v{VERSION}.md` en la raíz de `changelogs/` y actualizan `metadata.md`. Nunca modificar a mano un registro generado.
  - `fix-dev`, `minor-dev` y `major-dev` abren un ciclo. Con un ciclo activo usar `dev` para continuar o `stable` para cerrarlo. `fix`, `minor` y `major` publican estables directas desde una estable. `none` omite el mod.
- Secciones (omitir las vacías): `Added`, `Changed`, `Deprecated`, `Removed`, `Fixed`, `Security`.
- **Estilo**: inglés, una línea por ítem, sin detalles internos de implementación.
  Formato: `- **<Short title> (`<Component>`)**: <one-sentence description>.`
  Ejemplo: `- **Inventory selector hatching (`InventoryButtonsComposer`)**: Warm brown diagonal hatch on inactive slots while Favorite or Lock mode is active.`
- Registrar la entrada en cada mod afectado ante features, mejoras visibles, balance, config o fixes relevantes. En Verify, `unreleased.md` debe acompañar las actualizaciones de `description.html` y `metadata.md`.
- **Excepción: Seraph Diagnostics** es una herramienta interna de desarrollo sin publicación. Omitirla del versionado y de los changelogs, incluida su instrumentación exclusiva de desarrollo en otros mods y módulos. Documentar su uso en `mods/seraph-diagnostics/README.md` y los resultados de Atlas en `mods/seraph-atlas/docs/performance.md`.
- **Bug reportado por un usuario**: al ver un bug, crash o excepción reportado por un usuario (p. ej. en un comentario del mod), registrarlo en el `unreleased.md` del mod afectado **mencionando al usuario** (p. ej. `reported by @user`), aunque el fix aún no esté implementado; la mención se conserva al mover la entrada a `v{VERSION}.md`. Si el análisis queda abierto, abrir además el ODD correspondiente (§2).

### Recomendación de versión (solo en chat)

Al cerrar la tarea, analizar brevemente el `unreleased.md` de cada mod afectado y recomendar el próximo bump SemVer según su contenido, **solo en el chat** (no escribirlo en archivos ni modificar `modinfo.json`):

- **Major**: cambios incompatibles (config o paquetes de red que rompen, features removidas, cambios que invalidan partidas o configs previas).
- **Minor**: `Added` o `Changed` visibles compatibles hacia atrás.
- **Patch**: solo `Fixed`/`Security` o ajustes menores.

Formato: una línea por mod con una justificación mínima, p. ej. `seraphQoL: Major (config rota), tradersOverhaul: Minor (nueva feature)`.
