# Task: Ciclos de desarrollo y publicación de versiones inmutables

- **Origen:** SeraphQoL (`seraphqol`) y Comerciantes (`tradersoverhaul`).
- **Estado:** `completed`
- **Archivos clave:** `.github/workflows/{build,publish-moddb,update-publish-options}.yml`, `scripts/{bump-mods,update-publish-options,publish-moddb}.mjs` y sus pruebas, `mods/<mod>/changelogs/`, `mods/<mod>/publisher/`, `docs/mod-publisher-guide.md`, `AGENT.md`.

## Objetivo y Alcance

Publicar cada experimental con sus propios cambios y cerrar el ciclo con un resumen de lo que recibe quien actualiza desde la estable anterior. Cada mod mantiene su propio ciclo. El primer objetivo es pasar SeraphQoL de `0.5.4` a `1.0.0-dev.0` y, tras las experimentales necesarias, a `1.0.0`. Comerciantes queda en `none` para esa publicación.

**Build and Release** publica directamente en GitHub, sin modo `preview`. **Publish to ModDB** sigue siendo manual e independiente y reutiliza los archivos de la versión elegida.

```mermaid
flowchart TD
    A["unreleased.md de cada mod"] --> B{"Build and Release"}
    B -->|fix-dev / minor-dev / major-dev| C["Abrir ciclo en dev.0"]
    B -->|dev| D["Incrementar dev.N"]
    C --> E["Congelar cambios de esta experimental"]
    D --> E
    B -->|stable| F["Consolidar el ciclo y los cambios pendientes"]
    B -->|fix / minor / major| G["Estable directa"]
    E --> H["Validar, probar y empaquetar"]
    F --> H
    G --> H
    H --> I["Commit, tag y GitHub Release inmutable"]
    I --> J["Publish to ModDB: seleccionar tag y verificar archivos"]
    J --> K{"Canal del tag"}
    K -->|"Dev con allow_dev"| L["Subir ZIP y notas; conservar ficha"]
    K -->|Estable| M["Subir ZIP y notas; aplicar HTML del tag"]
```

## Checklist

- [x] Adjuntar `description.html` a cada nueva GitHub Release y cubrir el HTML y el ZIP con `SHA256SUMS.txt`.
- [x] Eliminar `update_description` del formulario de ModDB, recuperar el HTML del tag estable y proteger la ficha durante las publicaciones dev, incluso con `allow_dev`.
- [x] Añadir la prueba de publicación dev sin acceso al formulario de descripción y documentar la política de la ficha.
- [x] Escribir pruebas de transiciones, aislamiento entre mods, consolidación, archivos publicados y recuperación antes de implementar cada bloque.
- [x] Ampliar los selectores y `scripts/bump-mods.mjs` según la tabla de transiciones. Validar todos los mods seleccionados antes de escribir cambios.
- [x] Implementar el registro por ciclo y la consolidación en `scripts/versionlog.mjs` y `scripts/changelog-summary.mjs`, con sus respectivos `.test.mjs`.
- [x] Asignar identificadores y resúmenes a las entradas actuales de `mods/seraph-qol/changelogs/unreleased.md` para el primer ciclo, conservando atribuciones y contenido.
- [x] Integrar los archivos del ciclo en el manifiesto de release, sincronizar `modinfo.json` y actualizar la versión estable en `publisher/metadata.md` al publicar una estable.
- [x] Publicar el ZIP versionado y el Markdown junto al HTML y los checksums. Serializar ejecuciones y permitir recuperar una publicación incompleta por tag.
- [x] Actualizar el selector de ModDB y el publicador para validar checksums, aceptar ZIP versionados y conservar compatibilidad con releases anteriores.
- [x] Actualizar `AGENT.md` y `docs/mod-publisher-guide.md` con el formato de entradas, los selectores y el procedimiento de recuperación.
- [x] Verificar los criterios de aceptación en fixtures, revisar ambos workflows y ejecutar `npm test`, `dotnet test VintageStoryMods.sln --no-restore -m:1` y `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly`. Confirmar Zero Dead Code.

Verificación local: 27 pruebas de Node y 1044 de .NET aprobadas. Ambos ZIP compilados sin advertencias ni errores. YAML y sintaxis Bash revisados. Se ensayó `0.5.4 → 1.0.0-dev.0 → 1.0.0` sobre copias de los archivos reales. La recuperación y las escrituras en servicios externos se verificaron con simulaciones, sin publicar.

## Notas

### 1. Selectores y transiciones

Cada selector de mod tiene `none` por defecto. El canal se deriva de la versión resultante, también al abrir el ciclo. Rechazar una ejecución sin mods seleccionados.

| Selector | Estado requerido | Resultado |
| --- | --- | --- |
| `none` | Cualquiera | Conservar versión, archivos y ciclo del mod. |
| `fix-dev`, `minor-dev`, `major-dev` | Estable | Desde `0.5.4`: `0.5.5-dev.0`, `0.6.0-dev.0` o `1.0.0-dev.0`. |
| `dev` | Ciclo abierto | Incrementar solo el contador: `1.0.0-dev.2` → `1.0.0-dev.3`. |
| `stable` | Ciclo abierto | Cerrar en el objetivo exacto: `1.0.0-dev.3` → `1.0.0`. |
| `fix`, `minor`, `major` | Estable | Aplicar el incremento estable directo correspondiente. |

### 2. Registro por mod

```text
mods/seraph-qol/changelogs/
├── unreleased.md
├── v0.5.4.md
├── 1.0.0/
│   ├── cycle.json
│   ├── v1.0.0-dev.0.md
│   ├── v1.0.0-dev.1.md
│   ├── v1.0.0-dev.2.md
│   └── v1.0.0-dev.3.md
└── v1.0.0.md
```

- Escribir únicamente en `unreleased.md` durante el desarrollo. Congelar cada entrega con `# Release v{VERSION} (YYYY-MM-DD)` y reiniciar el archivo en el mismo commit. Conservar intactos los Markdown publicados.
- Generar `cycle.json` con mod, estable base, objetivo, contador, estado y cambios por ID. Cada cambio registra categoría, estado, primera y última versión, resumen vigente y atribuciones. Cerrar el ciclo al generar `v<objetivo>.md` y conservar su historial.
- Asociar cada entrada a un ID estable mediante un comentario Markdown, por ejemplo `<!-- change: SQ-001; action: add -->`. Permitir varias operaciones sucesivas sobre un ID; rechazar altas duplicadas, referencias desconocidas y reemplazos sin destino válido.
- Consolidar en orden numérico de `dev.N`, incluyendo al final `unreleased.md`. Usar el resumen definitivo de cada ID y conservar las menciones a quienes reportaron errores. Mantener las notas en inglés y agrupar bajo las secciones no vacías de Keep a Changelog.

| Operación | Efecto en la estable |
| --- | --- |
| `add` | Incorporar una novedad. |
| `update`, `fix` | Integrar las revisiones en el resumen del mismo cambio. Una corrección independiente de la estable anterior aparece en `Fixed`. |
| `discard` | Excluir una novedad abandonada durante el ciclo. |
| `replace` | Conservar la entrada sustituta y excluir la sustituida. |
| `remove` | Informar en `Removed` de una funcionalidad presente en la estable base. |
| `internal` | Conservar la trazabilidad técnica fuera del resumen público. |

### 3. Contrato de publicación

- Validar tests, versión, notas, HTML y archivos de todos los mods seleccionados antes del push. Rechazar tags duplicados y experimentales vacías. Permitir `stable` con `unreleased.md` vacío si el ciclo aporta cambios publicables.
- Por cada tag `<modid>-v<versión>`, publicar el changelog como cuerpo y adjuntar `<tag>.zip`, `v<versión>.md`, `description.html` y `SHA256SUMS.txt` con las sumas de los tres archivos. Marcar las experimentales como pre-release. Completar los adjuntos antes de hacer pública la release inmutable.
- Si el push ya creó el tag y falta la publicación, recuperar el commit exacto y validar los archivos antes de completar el borrador o crear la release faltante. Evitar otro incremento, cambios en el tag o ediciones de releases ya publicadas. Comprobar cada mod por separado.
- En ModDB, mantener `tag` y `allow_dev` (desmarcado por defecto). La autorización permite subir una dev y nunca modifica la ficha. Las estables usan el HTML del commit etiquetado. Conservar `publisher/moddb.json` de la rama de ejecución para la compatibilidad con versiones del juego.
- Descargar el ZIP y las notas de la release elegida sin recompilar. Verificar el archivo contra su checksum antes de escribir en ModDB. Admitir el nombre histórico `<modid>.zip` y las notas del cuerpo en releases antiguas. Rechazar archivos ambiguos, sumas incorrectas y versiones ya publicadas en ModDB.

### 4. Criterios de aceptación

1. Con `major-dev` para SeraphQoL y `none` para Comerciantes se genera `seraphqol-v1.0.0-dev.0` sin tocar Comerciantes. Una ejecución con ambos mods mantiene separados sus archivos, canales y tags.
2. Tras `dev.0` a `dev.3`, cada Markdown contiene solo su entrega. Al cerrar, una novedad revisada aparece una vez, una descartada desaparece y una retirada de `0.5.4` figura en `Removed`. Los registros experimentales permanecen idénticos.
3. Un cambio pendiente al cerrar se incluye una vez. Un ciclo incoherente o un segundo mod inválido impide publicar ambos.
4. Un tag dev sin autorización no realiza escrituras en ModDB; autorizado sube únicamente la release. Una estable usa el HTML de su tag aunque `main` haya cambiado.
5. Un ZIP alterado bloquea la subida. Reintentar tras una interrupción conserva la versión y deja intactas las releases completas.
