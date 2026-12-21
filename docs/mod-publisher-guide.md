# Guía de Buenas Prácticas y Publicación de Mods (`publisher/`)

Esta guía define los estándares técnicos, visuales y editoriales para preparar, mantener y publicar los mods del monorepo en **Vintage Story** (Gestor de Mods del juego y [ModDB](https://mods.vintagestory.at)).

---

## 1. Estructura estándar por mod (`mods/<mod>/publisher/`)

Cada mod debe mantener una carpeta `publisher/` fuera del paquete distribuible final (excepto `modicon.png`, que se enlaza a la raíz del `.zip`):

```text
mods/<mod>/
├── modinfo.json
├── <Mod>.csproj                  # Enlaza publisher/images/modicon.png -> modicon.png
└── publisher/
    ├── description.html          # Template HTML (100% inline CSS, TinyMCE-safe) para ModDB
    ├── moddb.json                # Título, descripción corta, tags, enlaces y versiones del juego
    ├── metadata.md               # Notas editoriales y checklist de publicación
    ├── images/
    │   ├── modicon.png           # Ícono del gestor de mods in-game (256x256 PNG)
    │   ├── moddb-logo.jpg        # ModDB Logo image (exacto 480x480 px, subir a Screenshots y elegir como ModDB Logo)
    │   ├── external-logo.jpg     # External Logo image (exacto 480x320 px, subir a Screenshots para embeds sociales)
    │   ├── icon.jpg              # Ícono/tarjeta cuadrada fuente (1024x1024 JPG/PNG)
    │   └── cover.jpg             # Portada / banner fuente (1376x768 o 16:9 JPG/PNG)
    └── screenshots/
        ├── README.md             # Lista de capturas recomendadas para ese mod
        └── *.png / *.jpg         # Capturas limpias dentro del juego
```

> [!IMPORTANT]
> **Regla obligatoria por nueva feature:** cada vez que se añada, modifique o elimine una funcionalidad visible para el jugador, atajo de teclado o regla de configuración, se debe actualizar en el mismo ciclo de trabajo:
> 1. `mods/<mod>/publisher/description.html` (sección de módulos/features, controles o configuración).
> 2. `mods/<mod>/publisher/metadata.md` (notas y checklist de capturas) y `moddb.json` si cambian los datos de ficha.
> 3. `mods/<mod>/publisher/screenshots/` (añadir o reemplazar capturas si cambia la UI).

---

## 2. Datos obligatorios a rellenar en cada mod

### 2.1. `modinfo.json` (Gestor de Mods y Runtime)
Campos mínimos requeridos y buenas prácticas:
- `type`: `"code"` para mods compilados en C#.
- `modid`: identificador único en minúsculas sin espacios ni guiones (`tradersoverhaul`, `seraphqol`).
- `name`: nombre legible público (`Traders Overhaul`, `Seraph QoL`).
- `version`: **SemVer** (`MAJOR.MINOR.PATCH`, p. ej. `0.1.0`), alineado con la release en ModDB.
- `side`: `"Client"`, `"Server"` o `"Universal"` según su alcance real.
- `authors` y `contributors`: atribución explícita de autoría e inspiraciones/referencias.
- `description`: una sola frase en inglés, precisa y de máximo 150 caracteres, para el listado del Gestor de Mods.
- `iconPath`: `"modicon.png"` (junto al archivo `modicon.png` copiado a la raíz del `.zip` compilado).
- `dependencies`: incluir `"game": "1.22.0"` y `"survival": "1.22.0"` (si aplica). Los mods de este monorepo ya no dependen de `seraphui`, `ConfigLib`, `seraphsettinglib` ni `vsimgui`; `modules/ui`, `modules/utils` y `modules/setting` se compilan dentro de cada proyecto (el módulo de settings selecciona en runtime la copia más reciente como host).

### 2.2. `publisher/moddb.json` y `publisher/metadata.md`
Todo mod debe tener completos y revisados los siguientes campos antes de publicar:
- **Mod Name & `modid`**
- **Tagline / Summary** (inglés, una línea de hasta 100 caracteres para la tarjeta de ModDB; independiente de la descripción de `modinfo.json`).
- **Side** (`Client` / `Server` / `Universal`) & **Supported Game Versions**
- **Category & Tags** (etiquetas existentes en ModDB, p. ej. `QoL`, `UI`, `Economy`)
- **Dependencies & Compatibility** (incluyendo enlaces reales a ModDB en reemplazo de placeholders como `#SERAPH_UI_MODDB_URL`)
- **Configuration Channels** (`ModConfig/<modid>.json` / `ModConfig/<modid>-server.json` + diálogo propio de settings compartido con `Ctrl+Alt+O`; capas de mundo en `SaveGame.StoreData`; sin comandos personalizados de chat)
- **Media & Assets Status** (`modicon.png`, `icon.jpg`, `cover.jpg`, `screenshots/`)
- **Release Checklist & Changelog**

### 2.3. Actualizar la ficha sin publicar una versión

1. Subí los cambios de `publisher/` a la rama elegida. En **Actions → Update ModDB Metadata → Run workflow**, elegí esa rama y `seraphqol`, `tradersoverhaul` o `all`.
2. Marcá los campos que querés sincronizar. Para corregir solo el HTML, marcá únicamente `description`. `update_everything` incluye todas las casillas y puede eliminar capturas. Sin selección, la ejecución se detiene antes de iniciar sesión.
3. Ejecutá el workflow. Aplica los cambios directamente desde el SHA elegido, sin generar tag, release ni ZIP. Revisá el resumen por mod en Actions. Usa `VSMODDB_COOKIE` del entorno `release` y comparte la cola de **Publish to ModDB**. Evitá editar la ficha manualmente durante la ejecución.

| Casilla | Fuente y efecto |
| --- | --- |
| `title`, `short_description` | `moddb.json`: `title` y `shortDescription` (inglés, una línea de 1 a 100 caracteres). |
| `description` | `description.html` completo. Una publicación estable posterior vuelve a usar el HTML de su tag. |
| `tags` | `moddb.json.tags` reemplaza el conjunto remoto. Usá los nombres exactos del selector, sin contadores de votos. Si falta una etiqueta en cualquier mod elegido, se detiene antes de escribir. |
| `links` | `moddb.json.links`: `homepageUrl`, `sourceCodeUrl`, `issueTrackerUrl`, `wikiUrl`, `donateUrl`, `trailerVideoUrl`. Usá HTTPS, omití una clave para conservar su valor o escribí `""` para borrarlo. |
| `moddb_logo`, `cover`, `external_logo` | `images/moddb-logo.jpg` (480 × 480), `images/cover.jpg`, `images/external-logo.jpg` (480 × 320), respectivamente. |
| `screenshots` | `screenshots/` con prefijos numéricos únicos (`01-…`, `02-…`). Se ignora `README.md`. La carpeta debe contener al menos una captura. Se retiran las capturas remotas sobrantes y duplicadas. |

Al seleccionar imágenes, se comparan los originales por SHA-256 y por píxeles decodificados. Se conservan las categorías desmarcadas y se ordena la galería completa: **logo → portada → capturas → logo externo**. Las altas se guardan y verifican antes de asignar logos, retirar sustituciones y ordenar. Usá imágenes estáticas de hasta 1920 × 1080 y 2 MiB. Si la sustitución superaría los 12 adjuntos temporales, liberá espacio en ModDB antes de repetirla.

Las altas y bajas tienen efecto inmediato. Si la ejecución se interrumpe, revisá el último orden leído y repetí la misma selección: el workflow vuelve a consultar ModDB y reutiliza los originales coincidentes. `gameVersions`, `icon.jpg` y `modicon.png` quedan fuera del flujo.

---

## 3. Buenas prácticas de desarrollo y publicación en Vintage Story

1. **Ícono en el Gestor de Mods (`modicon.png`)**:
   - Debe residir en la **raíz del `.zip`** (al lado de `modinfo.json`) y referenciarse con `"iconPath": "modicon.png"` en `modinfo.json`.
   - En el `.csproj`, vincular `publisher\images\modicon.png` con `<Link>modicon.png</Link>` y `<CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>` para no incluir el resto de `publisher/` dentro del `.zip`.
   - Formato recomendado: PNG `256x256` px, fondo opaco o silueta legible incluso a tamaño reducido en el menú de mods.
2. **Logos en ModDB (`moddb-logo.jpg` y `external-logo.jpg`)**:
   - ModDB exige que tanto **ModDB Logo image** (tarjeta del mod) como **External Logo image** (embeds en redes sociales/Discord) se seleccionen desde **Screenshots** y midan exactamente **`480x480`** o **`480x320`** px (las imágenes elegidas como logo no se muestran en el slideshow).
   - Si no se elige un External Logo dedicado, ModDB recorta los `480x320` px superiores del ModDB Logo. Por eso cada mod mantiene `moddb-logo.jpg` (`480x480`) y `external-logo.jpg` (`480x320`).
3. **Template HTML de ModDB (`publisher/description.html`)**:
   - Usar **100% CSS inline** compatible con TinyMCE (`mods.vintagestory.at` -> *Source code `<>`*); evitar `<style>`, `<script>` o clases externas.
   - Mantener idioma **inglés** en el HTML público de ModDB, con la paleta retro de Vintage Story (`#4a3b2c`, `#31261c`, `#534231`, bordes biselados).
   - No documentar comandos o atajos inexistentes o retirados; mantener sincronía exacta con `assets/<modid>/lang/*.json` y los descriptores `SettingDescriptor` del proveedor del mod.
3. **Capturas de pantalla (`publisher/screenshots/`)**:
   - Formato 16:9 (`1920x1080` o `1376x768`), PNG o JPG de alta calidad, sin overlay de FPS/debug (`F3`) ni marcas de agua.
   - Nombres descriptivos en kebab-case (`01-trade-window.png`, `02-alloy-calculator.png`).
4. **Configuración limpia (módulo compartido de settings + `.json`)**:
   - Persistir preferencias en `ModConfig/<modid>.json` (y `<modid>-server.json` si hay reglas autoritativas de servidor), más overrides de partida en `SaveGame.StoreData` y ajustes aislados de cliente MP gestionados por la librería.
   - Declarar un `ISettingsProvider` con descriptores, rangos, defaults, presets y claves de localización completas en los 4 idiomas (`en`, `es-es`, `es-419`, `ru`).
   - No implementar comandos personalizados de chat (usar el diálogo propio con `Ctrl+Alt+O` y archivos `.json`).
5. **Empaquetado y prueba aislada**:
   - Compilar en `Release` y verificar el contenido del `.zip` con `scripts/package-mods.ps1` (incluyendo prueba aislada con `-IsolateMods` antes de publicar una nueva versión).

### Línea de diseño obligatoria para `description.html`

Aplica a **todos** los `publisher/description.html` del monorepo (la ficha pública de ModDB). El HTML de ejemplo de Seraph QoL es la referencia visual; el contenido de cada ficha se genera contra el proyecto real (features, defaults, hotkeys y config vigentes), nunca copiando texto de otro mod.

1. **Contenedor único:** todo el HTML es auto-contenido en un solo `<div>` exterior con `width:100%`, 100% CSS inline compatible con TinyMCE; sin `<style>`, `<script>`, clases externas ni flexbox (las grillas son `<table>`).
2. **Paleta marrón de Vintage Story:** fondo `#4a3b2c`, paneles `#31261c`, chips `#534231`, bordes biselados claro `#78634c`/oscuro `#241c14` (interiores `#1e1711`/`#695641`), acento ámbar `#e8a835`, subtítulos `#ffd57e` y texto secundario `#dfd6cb`.
3. **Encabezado fijo:** chips superiores (sección, `Side`, versión de VS, `Settings & JSON`, idiomas), título 24px con el `modid` en `<code>`, panel de introducción de una frase y aviso ámbar de *Early development* con borde izquierdo ámbar.
4. **Descripciones cortas pero precisas:** cada módulo muestra una frase corta visible y el resto va en un spoiler nativo `Details`. Se recorta la prosa, nunca el dato: nombres de presets, números, rangos, defaults, teclas y nombres de archivos/claves se conservan visibles o dentro del spoiler.
5. **What's New (máximo 4 cards):** grilla de 2 columnas en `<table>` con borde superior ámbar y máximo **4** cards con las últimas adiciones/novedades interesantes. Es una lista *rolling*: al entrar una novedad, sale la más antigua; nunca hay más de cuatro. Las cards corresponden exactamente a los módulos marcados `NEW` en la lista de módulos.
6. **Módulos agrupados por categoría:** tabla `Module | What it does` con filas de categoría en mayúsculas. Seraph QoL usa sus 5 categorías fijas (*Inventory & Storage*, *Crafting & Tools*, *Exploration & HUD*, *Creatures & Loot*, *Feedback*); cada mod define las suyas coherentes y las mantiene estables.
7. **Insignias:** los módulos nuevos llevan insignia `NEW` (ámbar `#e8a835`), fondo `#3a2d20` y borde izquierdo ámbar de 4px — solo mientras figuren en *What's New*. Los módulos controlados por el servidor llevan insignia `SERVER` (azul `#2d4252`/`#cfe6f5`); no se usa en mods de config universal compartida.
8. **Hotkeys y archivos como chips/código:** los atajos se muestran como chips biselados en la tabla *Default Hotkeys* (verificados contra el registro de hotkeys del código, con su tecla real por defecto); nombres de archivo, claves y teclas sueltas van en `<code>`.
9. **Configuration Files:** panel con las rutas `ModConfig/*.json` reales de cada mod y la nota de edición vía el diálogo propio (`Ctrl+Alt+O`) o el JSON directo.
10. **Known Bugs contraído:** la sección se omite si no hay bugs conocidos (no listar «ninguno»). Si hay bugs, cada uno es un `<details>` **cerrado por defecto** (nunca una lista expandida) con la descripción y el *workaround* dentro, en lenguaje ámbar.
11. **Credits & Inspirations:** solo con créditos reales del mod; enlaces tipo botón biselado con `target="_blank"` y `rel="noopener noreferrer"`. El pie siempre lleva `Author: FrovaHappy`, `AI-Assisted` y `Made in Argentina`.
12. **Idioma:** inglés en el HTML público; sincronía exacta con `lang/*.json`, el schema del proveedor y las clases `*Config` (ningún atajo, preset o default inexistente o retirado).
13. **Al cerrar una feature visible:** entran la card y la insignia `NEW` (sacando la card/insignia más antigua si ya hay 4), se actualiza la frase corta y los `Details` del módulo, y se revisa que hotkeys/config sigan coincidiendo con el código.

---

## 4. Publicación automática a ModDB (GitHub Actions)

ModDB no ofrece una API de escritura oficial (el endpoint `PUT /api/v2/mods/{id}/releases/new` responde `400 Not implemented`). La publicación se hace con `scripts/publish-moddb.mjs`, que reutiliza el formulario web autenticado con la cookie de sesión `vs_websessionkey`.

### 4.1. Flujo de publicación

1. Ejecutar el workflow **Build and Release** con el bump deseado para `tradersoverhaul` y/o `seraphqol`. Ese workflow crea el commit, el tag (`<modid>-v<version>`), el `.zip` en `dist/` y el GitHub Release con su changelog.
2. Cada GitHub Release usa el changelog como cuerpo y adjunta `<tag>.zip`, `v<versión>.md`, `description.html` y `SHA256SUMS.txt` antes de publicarse. Las sumas cubren los tres primeros archivos. El nombre del ZIP local en `dist/` sigue siendo `<modid>.zip`.
3. Ejecutar **Publish to ModDB** y seleccionar el tag. El workflow descarga los archivos, valida las sumas y usa las versiones de juego configuradas en el `publisher/moddb.json` actual. Para releases históricas admite `<modid>.zip` con su suma y usa el cuerpo si falta el Markdown. Un ZIP ambiguo, una suma ausente o incorrecta y una versión ya publicada bloquean la subida.

- **Estable**: se recupera `publisher/description.html` del commit etiquetado, incluso para releases antiguas sin el adjunto. Si falta o está vacío, la publicación falla antes de subir el ZIP.
- **Experimental**: se conserva la descripción pública. Para subir un `-dev.N` hay que marcar `allow_dev`. Esta autorización solo permite subir la versión.

El desplegable de tags se regenera automáticamente al empujar un tag (`Refresh ModDB publish options`) y también dentro de cada release de `Build and Release`. Conserva los últimos 10 tags por mod, ordenados del más nuevo al más viejo.

El workflow es manual y separado del build para poder reintentarlo sin volver a hacer bump ni crear otro release. Los `.zip` subidos a ModDB son inmutables: para corregir una release hay que retirarla desde el sitio y publicar una versión nueva.

#### Ciclos y notas

Cada selector empieza en `none`. Desde una estable, `fix`, `minor` y `major` publican directamente. Para abrir un ciclo usar `fix-dev`, `minor-dev` o `major-dev`. Por ejemplo, `major-dev` desde `0.5.4` genera `1.0.0-dev.0`. Luego `dev` avanza el contador y `stable` cierra en `1.0.0`. Cada mod puede estar en una fase distinta. La ejecución publica directamente en GitHub.

Editar solo `changelogs/unreleased.md`. Cada viñeta ocupa una línea y lleva un comentario inmediatamente antes. Usar títulos de nivel 2 o 3 de Keep a Changelog y texto en inglés:

```markdown
# Unreleased

## Added
<!-- change: SQ-034; action: add; summary: Sort bags by name. -->
- **Bag sorting**: Sort equipped bags alphabetically from the inventory menu.

## Fixed
<!-- change: SQ-035; action: fix -->
- **Inventory**: Preserve locked slots after sorting (reported by @player).
```

Elegir un ID libre del ciclo (`SQ-` para SeraphQoL, `TO-` para Comerciantes). `add` crea la entrada; `update` o `fix` sobre ese ID sustituye el resumen. `fix` con ID nuevo corrige un problema de la estable anterior. El resumen opcional `summary` sustituye el texto largo en la estable y conserva los créditos. Para abandonar una novedad usar `discard`; para sustituirla por una ya registrada usar `<!-- change: SQ-034; action: replace; with: SQ-036 -->`. `remove` con un ID nuevo documenta una retirada de la estable anterior. `internal` queda fuera del resumen estable.

Cada dev requiere cambios y guarda solo su entrega en `changelogs/<objetivo>/v<versión>.md`. El registro `cycle.json` se genera en esa carpeta. `stable` consolida las dev en orden numérico y añade una sola vez los cambios pendientes a `changelogs/v<objetivo>.md`. Se permite cerrar sin pendientes si hay cambios públicos. Cada entrega reinicia `unreleased.md`; solo las estables cambian la versión de `publisher/metadata.md`.

#### Recuperar una publicación interrumpida

Si el push creó el tag pero falta la GitHub Release, ejecutar **Build and Release** con ambos selectores en `none` y `recover_tag` igual al tag completo. El workflow prueba y empaqueta el commit etiquetado sin incrementar la versión. Crea la release faltante o completa su borrador; omite cualquier release pública. Repetir por cada tag incompleto. Si falló antes del push y no existe el tag, repetir los selectores originales con `recover_tag` vacío.

### 4.2. Secret `VSMODDB_COOKIE`

- **Valor**: la cookie `vs_websessionkey` de una sesión iniciada en `mods.vintagestory.at`, ya sea el valor suelto o el header completo (`vs_websessionkey=...`). Para obtenerla: iniciar sesión en el sitio, abrir las herramientas de desarrollo del navegador → *Application/Storage → Cookies → `https://mods.vintagestory.at`* y copiar el valor de `vs_websessionkey`.
- **Renovación**: el login de ModDB usa reCAPTCHA, por lo que no se puede automatizar de cero. La cookie caduca aproximadamente cada dos semanas; cuando el workflow falle con `The ModDB session has expired`, iniciar sesión de nuevo y reemplazar el secret.
- **Seguridad**: tratarla como una contraseña. Configurarla en *Settings → Environments → `release` → Environment secrets* (o en repository secrets) y nunca commitearla.
- El script también acepta la variable local `VSMODDB_COOKIE` para pruebas manuales.

### 4.3. `publisher/moddb.json`

Cada mod declara las versiones de juego compatibles que se marcarán en ModDB:

```json
{
  "gameVersions": ["1.22.0", "1.22.1", "1.22.7", "1.23.0-pre.1", "1.23.0-pre.2"]
}
```

- Debe ser un subconjunto exacto de las versiones que ofrece el formulario de ModDB. Si alguna no existe, el script falla e imprime las opciones válidas.
- Actualizar este archivo cuando salga una versión nueva de Vintage Story que el mod soporte.

### 4.4. Uso local y verificación

```powershell
npm ci
$env:VSMODDB_COOKIE = "<valor de vs_websessionkey>"
gh release download seraphqol-v0.5.4 --dir release-assets/seraphqol
node scripts/publish-moddb.mjs --tag seraphqol-v0.5.4 --file-dir release-assets/seraphqol --dry-run
```

- `--dry-run` valida el mod, el `.zip`, el changelog y las versiones sin autenticarse ni subir nada.
- Sin `--dry-run` publica de verdad. En local, las estables usan el HTML del árbol de trabajo; comprueba que corresponde al tag seleccionado.
- `--no-description` sube solo la release y deja la ficha de ModDB intacta.
- `--allow-dev` permite publicar una versión `-dev.N` (por defecto se rechaza).
- Si la versión ya existe en ModDB, el script aborta antes de subir para no duplicarla.
- **Tests del publicador**: `npm test` (incluye `scripts/publish-moddb.test.mjs` y `scripts/update-publish-options.test.mjs`).

### 4.5. Regenerar los desplegables manualmente

El desplegable de tags es una lista estática dentro del workflow, porque GitHub no permite leer tags en tiempo de ejecución. Se actualiza de dos formas:

- Automáticamente al empujar un tag (`Refresh ModDB publish options`).
- Dentro de `Build and Release`, antes de crear el commit del release.

Si agregás o borrás tags sin usar esos workflows, o si un tag nuevo no aparece, ejecutá **Refresh ModDB publish options** desde Actions o, en local:

```powershell
node scripts/update-publish-options.mjs
```

El script lee `git tag`, se queda con los últimos 10 tags de cada mod, ordena por versión y reescribe únicamente el bloque entre `# BEGIN MODDB_PUBLISH_TAGS` y `# END MODDB_PUBLISH_TAGS` en `.github/workflows/publish-moddb.yml`.

> **PAT_TOKEN**: configurar el secreto en *Settings → Environments → release → Environment secrets*. Tanto `Build and Release` como `Refresh ModDB publish options` usan ese entorno para actualizar `.github/workflows/publish-moddb.yml`. Si el entorno restringe ramas y tags, permitir la rama de publicación y los tags `seraphqol-v*` y `tradersoverhaul-v*` que activan el refresco. Para un PAT clásico se requieren los scopes `repo` y `workflow`. Si el secreto no está disponible, el refresco falla antes del checkout.
