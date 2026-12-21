# Task: Actualización independiente de la ficha de ModDB

- **Origen:** Seraph QoL (`seraphqol`) y Traders Overhaul (`tradersoverhaul`).
- **Estado:** `completed`
- **Archivos clave:** `.github/workflows/{update-moddb-metadata,publish-moddb}.yml`, `scripts/{moddb-client,moddb-media,update-moddb-metadata,publish-moddb}.mjs`, sus pruebas, `mods/<mod>/publisher/` y `docs/mod-publisher-guide.md`.

## Objetivo y Alcance

Crear **Update ModDB Metadata**, un workflow manual para actualizar únicamente los campos seleccionados de la ficha desde el commit de la rama elegida. El repositorio define el contenido deseado. Cada ejecución consulta la ficha y la galería actuales sin guardar hashes, identificadores remotos ni estado de sincronización entre ejecuciones.

La actualización es directa, sin preview. No requiere tag, release, compilación ni ZIP. No modifica `modinfo.json`, versiones, changelogs, archivos del repositorio ni publicaciones existentes. La publicación de versiones conserva sus reglas para dev y estable.

## Checklist

- [x] Definir campos, límite de 100 caracteres, orden de galería y secuencia de guardado.
- [x] Ajustar las descripciones cortas editoriales de ambos mods y la guía de publicación.
- [x] Registrar las 211 etiquetas compartidas como referencia para pruebas y ajustar las sugerencias editoriales.
- [x] Probar y validar etiquetas contra el catálogo del formulario antes de cualquier escritura.
- [x] Documentar el contrato del formulario autenticado mediante fixtures anonimizadas de lectura, edición, subida, selección de logos, eliminación, guardado y reordenamiento.
- [x] Escribir pruebas antes de cada bloque: selección, validaciones, conservación de campos, comparación de imágenes, orden, reintentos y errores parciales.
- [x] Ampliar ambos `moddb.json` con los datos de ficha, conservando `gameVersions`. Migrar las descripciones cortas desde `metadata.md` y dejar allí una referencia a la fuente estructurada.
- [x] Extraer el cliente compartido y mantener las pruebas de publicación de versiones.
- [x] Implementar la actualización de campos y la sincronización de imágenes con guardado, recarga, orden y verificación.
- [x] Crear el workflow manual, compartir la exclusión mutua con **Publish to ModDB** y generar el resumen por mod.
- [x] Documentar el uso y verificar con `npm test`, `dotnet test VintageStoryMods.sln --no-restore -m:1`, `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` y revisión de código sin uso.

## Notas

### Formulario y fuentes

Contrato reproducido con datos sintéticos en `scripts/update-moddb-metadata.test.mjs` a partir de [VSModDB](https://github.com/anegostudios/vsmoddb/tree/23e761dbdf87202799a87f5513a55fd2bdcff694): `templates/edit-mod.tpl`, `edit-mod.php`, `web/js/edit-asset.js`, `edit-uploadfile.php`, `edit-deletefile.php` y `lib/upload-limits.php`. Las altas y bajas son inmediatas. El formulario guarda `fileIds[]`, `cardLogoFileId` y `embedLogoFileId`. La portada se identifica por `cover.jpg`. Se valida capacidad antes de subir (12 adjuntos, incluso durante la sustitución).

`mod` permite `seraphqol`, `tradersoverhaul` o `all`. Todas las casillas comienzan desmarcadas. `update_everything` activa todos los campos. Sin selección, abortar antes de autenticar. La selección de mods y la de campos son independientes.

| Casilla | Fuente relativa a `mods/<mod>/publisher/` |
| --- | --- |
| `title` | `moddb.json` → `title` |
| `short_description` | `moddb.json` → `shortDescription`, una línea en inglés de 1 a 100 caracteres, sin truncar |
| `description` | `description.html` |
| `tags` | `moddb.json` → `tags` |
| `links` | `moddb.json` → `links` |
| `moddb_logo` | `images/moddb-logo.jpg`, 480 × 480 |
| `cover` | `images/cover.jpg`, portada de la galería |
| `screenshots` | Imágenes numeradas de `screenshots/`, ordenadas por prefijo numérico |
| `external_logo` | `images/external-logo.jpg`, 480 × 320 |

`gameVersions`, `images/icon.jpg` y `images/modicon.png` quedan fuera de esta sincronización. Ignorar `screenshots/README.md`. Rechazar prefijos duplicados, archivos inválidos y una carpeta de capturas vacía cuando se seleccione su sincronización.

### Etiquetas de ModDB

- `moddb.json.tags` contiene los nombres deseados. Solo se admiten etiquetas existentes. Consultar las opciones habilitadas del formulario autenticado, incluidas las ya seleccionadas, al marcar `tags` o `update_everything`.
- Resolver cada nombre al valor de envío del control original. Nunca usar `data-option-array-index` como ID. Decodificar entidades HTML y quitar solo los contadores numéricos finales de las etiquetas visuales seleccionadas: `Economy (1)` → `Economy`. Conservar `Entity Logic(AI)` y distinguir `NPC` de `NPCs`.
- Si el catálogo no se puede leer o hay nombres desconocidos, ambiguos o duplicados, identificar el mod y las etiquetas afectadas y abortar antes de escribir en cualquier ficha. No crear etiquetas, omitirlas ni sustituirlas automáticamente.
- Comparar conjuntos sin depender del orden. Si son distintos, enviar exactamente la selección del repo y verificarla al recargar. Con la casilla desmarcada, preservar la selección remota.
- Usar [el catálogo de ejemplo](../scripts/fixtures/moddb-tag-names.json) solo en pruebas. Probar `Inventory` como nombre ausente en esta muestra y comprobar que se acepta si un formulario posterior lo incorpora con un valor válido.

### Secuencia de publicación

1. Fijar el SHA de la rama elegida. Validar los datos seleccionados de todos los mods antes de escribir. Usar el entorno `release`, `VSMODDB_COOKIE` y acceso de lectura al repo.
2. Recuperar la ficha autenticada y, si se seleccionaron imágenes, la galería completa. Identificar los roles actuales. Si no se pueden distinguir los recursos protegidos, detener la edición de imágenes.
3. Comparar campos y originales descargables. Calcular SHA-256 en memoria; si ModDB transforma los archivos, comparar imágenes decodificadas normalizadas con criterios validados en fixtures. No eliminar recursos ante una comparación ambigua.
4. Conservar los valores y referencias no seleccionados. Si solo cambia texto, guardar la ficha y verificarla sin editar la galería. Si no hay diferencias, terminar sin escrituras.
5. **Guardar las imágenes antes de ordenar.** Subir las nuevas y guardar el formulario. Recargar la ficha y la galería para obtener los identificadores definitivos, tokens y referencias actualizados. Verificar que todas las altas existen. Nunca ordenar con identificadores temporales.
6. Asignar los logos seleccionados, verificar sus referencias y retirar los recursos sustituidos. Solo al sincronizar capturas, retirar también las sobrantes o duplicadas de esa categoría. Guardar cada cambio de composición y volver a leer la galería antes de ordenar. Proteger siempre los roles no seleccionados.
7. **Ordenar la galería guardada** con los identificadores definitivos. Si cambia el orden, guardar de nuevo. Recargar y verificar contenido, asignaciones y orden final. Si únicamente cambió el orden, usar directamente los identificadores de la galería ya guardada.
8. Informar por mod los campos omitidos, idénticos, actualizados y fallidos, las altas y bajas, el orden final y el SHA de origen. Ante un fallo, detener las operaciones dependientes y reconstruir el estado remoto en el siguiente intento. No registrar credenciales ni formularios sensibles.

### Orden obligatorio

```text
[moddb-logo.jpg, cover.jpg, 01-….jpg, 02-….jpg, 03-….jpg, 04-….jpg, external-logo.jpg]
```

El logo de ModDB ocupa el primer lugar, la portada el segundo y el logo externo el último. Entre ambos van todas las capturas, sin límite fijo de cuatro. Si se actualiza solo la portada, reutilizar los logos y las capturas remotas en su orden relativo. Si se actualizan solo las capturas, conservar los tres recursos especiales.

### Criterios de aceptación

- Una descripción de 100 caracteres se acepta; con 101 se rechaza antes de escribir, también con `all`.
- Una actualización de texto conserva la galería y los campos desmarcados.
- Al añadir capturas, la prueba exige `subir → guardar → recargar → ordenar → guardar → verificar`. Un guardado fallido o una imagen nueva sin ID impiden el ordenamiento.
- Una galería con cuatro capturas produce exactamente `[logo, cover, 01, 02, 03, 04, external]`. Con diez capturas, `10` va después de `09`.
- Tras interrumpir la ejecución después del primer guardado, el reintento reutiliza las altas existentes. Una segunda ejecución completa sin cambios realiza cero escrituras.
