# Task: Librería compartida de configuración y diálogo de settings

- **Origen:** `mods/comerciantes` (`tradersoverhaul`) y `mods/seraph-qol` (`seraphqol`).
- **Estado:** `completed`
- **Tamaño:** Sustancial / multi-módulo (`modules/setting`, ambos mods, tests, empaquetado).
- **Archivos clave:**
  - `modules/setting/` (módulo compartido por fuente: `Setting.props`, motor, hub de versión dominante, UI, red, persistencia, assets)
  - `mods/comerciantes/src/Config/ComerciantesConfig.cs`
  - `mods/comerciantes/src/ComerciantesModSystem.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLServerConfig.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `tests/Setting.Tests/*`
  - `tests/Comerciantes.Tests/*`, `tests/SeraphQoL.Tests/*`, `tests/Utils.Tests/*`
  - `scripts/package-mods.ps1`, `VintageStoryMods.sln`
  - `AGENT.md`, `docs/mod-publisher-guide.md`

## Objetivo y Alcance

Centralizar toda la configuración de `tradersoverhaul` y `seraphqol` en un módulo compartido por código fuente (`modules/setting`) cargado dentro de ambos mods con:

1. Un motor único de settings: descriptores, primitivas modulares, schema, validación, normalización, presets/hooks, JSON y draft/commit.
2. Clases `*Config` tipadas conservadas como modelo de dominio de cada mod, enlazadas explícitamente a descriptores.
3. Configuración en capas: global y por partida en singleplayer; aislada por mundo/servidor con permisos en multiplayer.
4. Un diálogo propio con pantalla de selección de mod, pestañas superiores por mod, subpestañas por submódulo, secciones, ayuda contextual, reset y guardado.
5. Eliminación completa de ConfigLib en ambos mods.
6. Compatibilidad de versiones internas entre la librería y los proveedores de cada mod.

Fuera de alcance inicial: editores visuales avanzados para estructuras complejas (mapas, overrides, listas). Estas estructuras se preservan por codec JSON y quedan preparadas para integrarse a la UI en el futuro.

## Decisiones Cerradas

### 1. Módulo compartido y versionado

- `modules/setting` se integra por código fuente mediante `Setting.props` dentro de cada mod; no es un mod independiente, no se empaqueta como zip separado y ambos `modinfo.json` no declaran dependencia de settings.
- El módulo contiene el motor, el registro de proveedores, la persistencia, la sincronización, los permisos, el diálogo genérico, los assets de UI y las traducciones genéricas de la ventana, incluidos en cada mod consumidor.
- Cada copia cargada se registra en un hub de proceso por lado de API (`SettingModuleHub`); la copia con mayor `ImplementationVersion` (desempate por versión de mod y luego modid) actúa como host único de diálogo, red y persistencia.
- Las copias no host exponen su proveedor mediante un puente JSON de schema/hooks y reenvían lecturas/escrituras/eventos de commit al host; la versión dominante concentra las tarjetas y pestañas de todos los mods cargados.
- Cada mod registra un `ISettingsProvider` con su identidad, logo, versión mínima de API, schema, bindings a su clase `*Config` y hooks de dominio.
- El módulo expone `ApiVersion` e `ImplementationVersion`; los proveedores declaran el rango de `ApiVersion` requerido. Al iniciar se valida la compatibilidad y, si un proveedor es incompatible, solo ese proveedor se desactiva con un log claro.
- El schema incluye una versión de configuración propia para migraciones JSON por capa.

### 2. Modelo de settings y clases tipadas

- Se conservan `ComerciantesConfig`, `SeraphQoLClientConfig` y `SeraphQoLServerConfig` con sus propiedades, claves JSON (`JsonProperty`/nombres existentes) y comportamiento de dominio.
- Cada variable editable se declara con un `SettingDescriptor` enlazado explícitamente a su propiedad mediante getter/setter tipados.
- El descriptor define: id interno, clave JSON, primitiva, valor por defecto, límites/restricciones, autoridad (`Client`/`Server`), admite override de mundo, ubicación UI (mod, pestaña, subpestaña, sección, orden), claves de etiqueta/ayuda, migraciones legacy y si actúa como activador de sección.
- Flujo único: `JSON → árbol genérico → descriptores/primitivas → normalización y hooks → clase tipada → JSON`.
- Primitivas iniciales: `Bool`, `Int`, `Float`, `String`, `Enum/Choice`, `StringList`, `StringSet` y mapas básicos. Los tipos estructurados específicos (`SaturationGroups`, `SaturationCaps`, `ItemValueOverrides`, `LockedSlots`, `StackSizeOverrides`, etc.) usan codecs registrados por el mod para parsear/validar/serializar sin editor visual inicial.
- Cada primitiva encapsula parseo, validación/normalización, serialización y metadatos de UI (rango, paso, opciones, control). Agregar una variable no requiere editar switches; agregar un tipo requiere una primitiva y sus tests.
- Los hooks de dominio viven en el proveedor del mod: presets, detección de `Custom`, valores dependientes, normalización, migraciones y construcción de policy/cachés. Se eliminan `ApplySetting` con switches y `SyncConfigSettingsFrom` manuales.
- Los JSON desconocidos se preservan en un bloque de extras para no perder datos de versiones futuras.

### 3. Capas, autoridad y aislamiento

- **Singleplayer (SP):**
  - Capa global en `ModConfig/*.json`: afecta a todos los mundos SP.
  - Capa de partida en `SaveGame.StoreData` (JSON UTF-8, overrides dispersos): solo Sobrescribe el mundo SP actual.
  - Precedencia: `defaults → global SP → override de la partida`.
  - La capa de partida contiene overrides de settings de cliente y servidor del mundo SP.
- **Multiplayer (MP):**
  - Aislamiento total respecto a SP y respecto a otros mundos/servidores MP; no hay herencia de la capa global SP.
  - Settings de servidor/mundo: JSON canónico completo en `SaveGame.StoreData` del mundo; el servidor es autoridad exclusiva y requiere `Privilege.controlserver` para editar.
  - Settings de cliente: se guardan localmente aislados por identificador de servidor/mundo en un JSON bajo `ModConfig/` (mapa por mundo/servidor), editables por el jugador.
  - Clientes no administradores ven los settings de servidor en solo lectura y reciben la configuración efectiva/policy sincronizada.
- El módulo centraliza claves de `SaveGame.StoreData` con prefijo `seraphsettinglib:<modid>:...`; toda la persistencia es JSON y tolera archivos ausentes/corruptos volviendo a defaults/global con log.
- Cada cambio de servidor se valida en servidor (permisos, tipo, límites y hooks), se persiste una sola vez, se aplica en vivo si el dominio lo permite, se versiona y se sincroniza a los clientes conectados.
- El snapshot enviado al cliente es monotónico por versión; el cliente ignora versiones viejas o duplicadas.

### 4. Persistencia y migraciones

- **Singleplayer:**
  - `seraphqol.json` (cliente) y `seraphqol-server.json` (servidor) son las capas globales de Seraph QoL.
  - `tradersoverhaul.json` (cliente) y `tradersoverhaul-server.json` (servidor) son las capas globales de Comerciantes.
  - Se conserva la migración única del formato combinado legado de Seraph QoL.
  - Se agrega migración única del `tradersoverhaul.json` combinado legado: los valores de servidor se mueven a `tradersoverhaul-server.json` y el archivo principal queda con los valores de cliente; la operación es idempotente y no pierde valores.
  - Los overrides SP de ambos mods se guardan en `SaveGame.StoreData` como JSON con las claves modificadas.
- **Multiplayer:**
  - Los settings de servidor se persisten como JSON canónico en `SaveGame.StoreData` del mundo, sin leer `*-server.json` de SP.
  - Los settings de cliente MP se persisten localmente en JSON aislado por mundo/servidor; no leen la capa global SP.
- Los archivos y registros se escriben mediante adaptadores de almacenamiento inyectables para testear sin disco ni servidor real.

### 5. Diálogo propio y comportamiento de UI

- Pantalla inicial: tarjetas de mods registrados con logo y nombre visible (`Seraph QoL`, `Trader Overhaul`); solo aparecen mods instalados/activos.
- Pantalla de configuración de un mod:
  - cabecera con flecha atrás y nombre del mod;
  - barra lateral izquierda con títulos de grupo y subpestañas seleccionables, con la activa resaltada;
  - panel derecho con scroll propio, título del submódulo, secciones en cajas y filas de settings;
  - cada fila muestra etiqueta, ayuda `(?)`, control según primitiva y, cuando corresponda, iconos de ámbito/reset;
  - las secciones pueden tener un setting de activación en su cabecera (checkbox) que habilita/deshabilita el módulo o sección y atenúa sus controles hijos;
  - pie fijo con `Reset All` y `Save`.
- Controles iniciales: checkbox para bool, dropdown para enum/choice, slider + campo numérico para rangos numéricos y campo de texto para strings. Los tipos complejos no muestran editor en esta fase.
- **Icono globo (solo SP):**
  - globo activo = el valor actual coincide/hereda del global SP;
  - globo desactivado = el valor es un override solo del mundo actual;
  - al pulsarlo, el valor actual de esa setting se guarda inmediatamente en la capa global SP, se eliminan los overrides dependientes necesarios y el override del mundo para esa setting si queda igual al global; los hooks/presets se aplican de forma atómica a la capa global.
  - En MP el globo se muestra desactivado y no permite promoción a global: toda configuración MP es aislada al mundo/servidor.
- **Icono naranja `≈` por fila:** restablece el valor de esa setting al default del schema dentro del borrador de la capa editable.
- **`Reset All`:** restablece todos los settings del mod actual al default del schema dentro del borrador de la capa editable (todas las subpestañas, no solo la visible).
- **Borrador y guardado:**
  - los controles editan un borrador clonado del estado efectivo del mod;
  - `Save` valida/normaliza, ejecuta hooks/presets, persiste atómicamente una vez, aplica en vivo la configuración si el dominio lo permite (policy de Seraph QoL, calculadoras/refresco de comerciantes) y sincroniza clientes si corresponde;
  - la flecha atrás descarta el borrador si no hay cambios; si está sucio, pide confirmación antes de descartar;
  - `Reset All` y los controles no persisten hasta `Save`, salvo la promoción a global del globo descrita arriba.
- Todos los textos del diálogo genérico viven en `modules/setting/assets/seraphsettinglib/lang` y se copian a ambos mods en `en`, `es-es`, `es-419` y `ru`; etiquetas y ayudas de cada setting viven en los assets de idioma de su mod con las mismas cuatro variantes. No se permiten claves vacías ni marcadores inconsistentes.
- La UI se compone con los componentes de `modules/ui`/estilo visual existente y no acopla lógica de dominio.

### 6. Eliminación completa de ConfigLib

- Se eliminan `assets/<modid>/config/configlib-patches.json` de ambos mods.
- Se elimina `mods/seraph-qol/src/Config/ConfigLibAdapter.cs`.
- Se eliminan de ambos ModSystem todos los eventos `configlib:*`, reflexión sobre `ConfigLibModSystem`, siembra, supresión, previews y sincronizaciones ligadas a ConfigLib.
- Se reemplaza el antiguo flujo de preview/commit de ConfigLib por el protocolo y borrador del módulo compartido.
- Se retiran las referencias a ConfigLib en `modinfo.json`, documentación, guías y tests.
- `LocalizationTests` deja de validar `configlib-patches.json` y pasa a validar paridad de claves de cuatro idiomas y coherencia schema↔claves de localización.
- `AGENT.md` y `docs/mod-publisher-guide.md` se actualizan: la configuración es JSON, la UI es el diálogo propio y `modules/setting` se documenta como módulo compartido por fuente con host de versión dominante y sin dependencia externa.

### 7. Integración por mod

- **Comerciantes:** proveedor con secciones Economía, Saturación, Reglas y Debug; conserva presets de `EconomyMode`, valuaciones, grupos/caps, overrides de ítems y refresco en vivo de comerciantes/calculadoras mediante hooks.
- **Seraph QoL:** proveedor con pestañas de submódulos de cliente y servidor, logos/etiquetas, presets de fauna/stacks/backpacks, auto-detección de `Custom`, valores forzados (`TrackContainers`), estado bloqueado/migraciones y reconstrucción de `SharedPolicy`/aplicación de assets mediante hooks existentes.
- Los settings internos/legacy no editables (migraciones, campos forzados/internos) no se exponen como filas UI, pero se conservan en schema/codec con sus reglas.

## Modelo de Contratos

```csharp
public enum SettingAuthority { Client, Server }

public sealed class SettingDescriptor<TConfig, T>
{
    public string Id { get; init; }
    public string JsonKey { get; init; }
    public ISettingPrimitive<T> Primitive { get; init; }
    public T Default { get; init; }
    public SettingAuthority Authority { get; init; }
    public bool SupportsWorldOverride { get; init; }
    public string TabId { get; init; }
    public string SubTabId { get; init; }
    public string SectionId { get; init; }
    public string LabelKey { get; init; }
    public string HelpKey { get; init; }
    public Func<TConfig, T> Get { get; init; }
    public Action<TConfig, T> Set { get; init; }
}

public interface ISettingPrimitive<T>
{
    bool TryParse(SettingRawValue raw, out T value);
    T Normalize(T value, SettingConstraints constraints);
    SettingRawValue Serialize(T value);
}

public interface ISettingsProvider
{
    string ModId { get; }
    string DisplayName { get; }
    string LogoAsset { get; }
    string RequiredApiRange { get; }
    void Register(ISettingRegistry registry);
}

public interface ISettingRegistry
{
    void AddDescriptor(SettingDescriptor descriptor);
    void AddTab(string id, string labelKey, int order);
    void AddSubTab(string tabId, string id, string labelKey, int order);
    void AddSection(string tabId, string subTabId, string id, string labelKey, int order);
    void AddHook(ISettingHook hook);
}
```

## Implementación y Checklist

- [x] 1. **Contratos y pruebas base (`tests/Setting.Tests`)**
  - [x] 1.1 Crear proyecto de tests y contratos de primitivas, descriptores, schema, proveedores, versionado y almacenamiento.
  - [x] 1.2 Pruebas RED de parseo/normalización/serialización de primitivas simples y codecs complejos.
  - [x] 1.3 Pruebas RED de roundtrip `JSON → setting → JSON` con fixtures reales de ambos mods y preservación de claves desconocidas.
  - [x] 1.4 Pruebas RED de descarte de valores inválidos, clamps, defaults y migraciones legacy.
- [x] 2. **Motor de settings y JSON**
  - [x] 2.1 Implementar `modules/setting` como módulo compartido por fuente con `SettingModuleHub` de versión dominante por lado, `ApiVersion`/`ImplementationVersion`, registro de proveedores y handshake de compatibilidad.
  - [x] 2.2 Implementar primitivas modulares, schema, resolución de claves y codec JSON con orden estable.
  - [x] 2.3 Implementar hooks de cambio/normalización y expansión de presets/dependientes en una capa.
  - [x] 2.4 Implementar borrador, clonado, dirty tracking, reset individual, reset de mod, commit y eventos de cambio.
  - [x] 2.5 Implementar almacenamiento global `ModConfig` y almacenamiento de mundo `SaveGame.StoreData` con adaptadores inyectables.
- [x] 3. **Capas, autoridad, red y permisos**
  - [x] 3.1 Implementar resolución SP `defaults → global → override de partida`; edición en capa de partida y promoción a global con globo.
  - [x] 3.2 Implementar aislamiento MP: servidor canónico en `SaveGame.StoreData`, cliente local aislado por mundo/servidor y sin herencia SP.
  - [x] 3.3 Implementar validación server-side de permisos (`Privilege.controlserver`), límites y hooks; snapshot versionado y sincronización al entrar/cambiar.
  - [x] 3.4 Implementar protocolo genérico de commit/snapshot del diálogo y pruebas de paquetes viejos/duplicados/rechazados por permisos.
  - [x] 3.5 Pruebas de aislamiento SP/MP, herencia, override disperso, promoción a global y persistencia sin corrupción.
- [x] 4. **Schema y migración de Comerciantes**
  - [x] 4.1 Declarar descriptores y bindings de todas las propiedades de `ComerciantesConfig`, incluyendo codecs de estructuras complejas y autoridad cliente/servidor.
  - [x] 4.2 Implementar hooks de presets de economía, normalización, saturación, valuaciones y refresco en vivo.
  - [x] 4.3 Implementar migración del JSON combinado legado a `tradersoverhaul.json` + `tradersoverhaul-server.json`.
  - [x] 4.4 Integrar el `ISettingsProvider` en `ComerciantesModSystem`; eliminar `ApplySetting`, `SyncConfigSettingsFrom` y código ConfigLib/reflexión/bidireccional.
  - [x] 4.5 Pruebas de roundtrip, presets, migración y equivalencia funcional con la configuración previa.
- [x] 5. **Schema y migración de Seraph QoL**
  - [x] 5.1 Declarar descriptores/bindings de `SeraphQoLClientConfig` y `SeraphQoLServerConfig`, incluyendo codecs de sets/mapas/locks y campos internos.
  - [x] 5.2 Implementar hooks de presets de fauna/stacks/backpacks, detección de `Custom`, valores forzados y reconstrucción de `SharedPolicy`/aplicación de assets.
  - [x] 5.3 Conservar migración única del formato combinado legado y adaptar el flujo de policy/snapshot existente a los eventos de commit del módulo.
  - [x] 5.4 Integrar el `ISettingsProvider` en `SeraphQoLModSystem`; eliminar `ApplySetting`, `SyncConfigSettingsFrom`, `ConfigLibAdapter` y todo manejo ConfigLib.
  - [x] 5.5 Pruebas de roundtrip cliente/servidor, presets, migración, policy y sincronización.
- [x] 6. **Diálogo propio**
  - [x] 6.1 Implementar pantalla de selección de mods con tarjetas, logo y nombre; registrar apertura del diálogo.
  - [x] 6.2 Implementar pantalla de configuración con cabecera, barra lateral agrupada de subpestañas, panel derecho con secciones/scroll, filas de controles, ayuda y activadores de sección.
  - [x] 6.3 Implementar checkbox, dropdown, slider+numérico, texto, icono globo SP, icono `≈`, `Reset All`, `Save`, descarte con confirmación y aplicación en vivo.
  - [x] 6.4 Implementar estados de solo lectura/permisos MP y localización completa en cuatro idiomas (módulo compartido + mods).
  - [x] 6.5 Validación funcional del diálogo en SP y MP (visual/UI según excepción de AGENT) y pruebas de lógica de presentación/borrador.
- [x] 7. **Eliminación de ConfigLib y documentación**
  - [x] 7.1 Borrar `configlib-patches.json`, `ConfigLibAdapter.cs`, eventos/reflexión/helpers ConfigLib y referencias en `modinfo`/docs.
  - [x] 7.2 Actualizar `LocalizationTests` y tests existentes de ambos mods para schema/localización sin ConfigLib.
  - [x] 7.3 Actualizar `AGENT.md`, `docs/mod-publisher-guide.md`, `VintageStoryMods.sln`, `scripts/package-mods.ps1` (sin zip/dependencia de settings) y publisher descriptions/screenshots.
  - [x] 7.4 Actualizar `changelogs/unreleased.md` de ambos mods y del módulo; Zero Dead Code de restos ConfigLib/ApplySetting.
- [x] 8. **Verificación final**
  - [x] 8.1 `dotnet test VintageStoryMods.sln --no-restore -m:1`
  - [x] 8.2 `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`
  - [x] 8.3 Confirmar roundtrip JSON de configs reales, migraciones, SP/MP, permisos, globo/reset/borrador y Zero Dead Code.
