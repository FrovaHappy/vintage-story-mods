# Task: Publicación automática de releases a Vintage Story ModDB

- **Origen:** el usuario pidió publicar los mods a ModDB desde el CI junto con el changelog de la versión y el nuevo `publisher/description.html`.
- **Estado:** `completed`
- **Archivos clave:**
  - `scripts/publish-moddb.mjs` (nuevo)
  - `scripts/publish-moddb.test.mjs` (nuevo)
  - `.github/workflows/publish-moddb.yml` (nuevo)
  - `.github/workflows/build.yml`
  - `package.json`, `package-lock.json` (nuevos)
  - `mods/seraph-qol/publisher/moddb.json` (nuevo)
  - `mods/comerciantes/publisher/moddb.json` (nuevo)
  - `docs/mod-publisher-guide.md`, `README.md`, `AGENT.md`, `.gitignore`

## Objetivo y Alcance

Publicar una release existente de cualquiera de los dos mods (`seraphqol`, `tradersoverhaul`) en ModDB, subiendo el `.zip` del GitHub Release con su changelog y reemplazando la descripción de la ficha por `publisher/description.html`. La publicación debe poder reintentarse sin volver a hacer bump, tag ni GitHub Release.

## Decisiones cerradas

### API de ModDB

- La API oficial (`https://mods.vintagestory.at/api`) es de solo lectura para releases. El endpoint v2 de subida responde `400 Not implemented`, por lo que no se usa.
- La publicación reutiliza el formulario web autenticado con la cookie `vs_websessionkey` y el token `at` que la página embebe en `window.user`.
- El login tiene reCAPTCHA: la cookie se renueva manualmente cada ~2 semanas mediante el secret `VSMODDB_COOKIE`. No se intenta automatizar el login.

### Script (`scripts/publish-moddb.mjs`)

- Modos de entrada: `--tag <modid>-v<version>`, `--mod <modid> --version <version>` o `--manifest <release-manifest.json>`.
- Descarga/lectura del `.zip` desde `dist/` (o `--file-dir`), valida el límite de 40 MB y aborta si la versión ya existe (los archivos de ModDB son inmutables).
- Rechaza versiones `-dev.N` salvo `--allow-dev`.
- Actualiza primero la descripción (serializando todos los campos del formulario como un navegador) y después sube la release. Si la descripción ya coincide, omite el POST.
- Convierte el changelog Markdown a HTML simple para el campo `text` de la release.
- `--dry-run` valida mod, `.zip`, changelog, descripción y versiones sin autenticarse ni escribir.
- El parseo de formularios usa `cheerio`; las reglas replican el comportamiento del navegador (inputs deshabilitados, checkboxes solo si están marcados, selects múltiples, etc.).

### Versiones de juego

- Cada mod declara `publisher/moddb.json` con la lista exacta de `gameVersions` que se marcarán en ModDB. El script valida esa lista contra el formulario y falla mostrando las opciones válidas si alguna no existe.

### CI

- Nuevo workflow manual **Publish to ModDB** (`workflow_dispatch`) con el input `tag` como desplegable (`choice`); el tag identifica el mod y la versión (ej. `seraphqol-v0.5.4`). El workflow usa la descripción y `moddb.json` **actuales** de la rama por defecto, y toma del release solo el `.zip` y el changelog, así también sirve para tags antiguos.
- Las opciones del desplegable de tags se regeneran con `scripts/update-publish-options.mjs` (últimos 10 tags por mod) y se incluyen en el commit de release, porque GitHub exige opciones estáticas en `workflow_dispatch`.
- Nuevo workflow **Refresh ModDB publish options** que corre al empujar un tag (`seraphqol-v*` o `tradersoverhaul-v*`) o manualmente, y commitea la lista actualizada. Es la red de seguridad para tags creados fuera de `Build and Release`.
- El `PAT_TOKEN` debe tener scope `workflow` para poder pushear cambios a `publish-moddb.yml`.
- Descarga las notas del GitHub Release (`gh release view`) y el `.zip` (`gh release download`), y ejecuta el script. Se separa del build para poder reintentar sin crear otra release.
- Usa el environment `release` para el secret `VSMODDB_COOKIE`.
- `build.yml` ahora instala las dependencias Node (`npm ci`) y ejecuta `npm test` (incluye las pruebas del publicador).

## Checklist

- [x] 1. Investigar la API oficial y el flujo real de publicación de ModDB.
- [x] 2. Implementar el cliente de sesión, parseo de formularios y serialización.
- [x] 3. Implementar la actualización de descripción y la subida de release con changelog.
- [x] 4. Añadir `publisher/moddb.json` a ambos mods y la validación de versiones.
- [x] 5. Añadir pruebas unitarias y de integración con `fetch` simulado.
- [x] 6. Crear el workflow manual `Publish to ModDB` con selector de tag.
- [x] 7. Generar automáticamente las opciones del selector de tags en cada release y al empujar un tag.
- [x] 8. Actualizar `build.yml`, documentación y `.gitignore`.
- [x] 9. Verificar con `npm ci`, `npm test` y `--dry-run` contra la API real de ModDB.

## Verificación

- `npm ci` + `npm test`: 24 pruebas aprobadas.
- `node scripts/publish-moddb.mjs --tag seraphqol-v0.5.4 --dry-run`: resuelve ModDB id 13656 / assetid 80881 y las 10 versiones de juego.
- `node scripts/publish-moddb.mjs --mod tradersoverhaul --version 0.3.1 --dry-run`: resuelve ModDB id 13657 / assetid 80884.
- `node scripts/update-publish-options.mjs`: genera 12 tags ordenados (9 de Seraph QoL, incluido `seraphqol-v0.5.4`, y 3 de Traders Overhaul) y `--check` confirma que el workflow está al día.
- `node scripts/update-publish-options.mjs --manifest <manifest> --dry-run`: incluye los tags nuevos al principio de cada mod.
- Los dos workflows se validaron con `ConvertFrom-Yaml`.
