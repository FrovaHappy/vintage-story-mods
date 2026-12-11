# Task: Extraer utilidades compartidas y corregir identidad de ítems

- **Estado:** `completed`
- **Tamaño:** Sustancial / Multi-módulo
- **Archivos clave:**
  - `modules/utils/Utils.props`, `modules/utils/Utils.csproj`
  - `modules/utils/src/Config/ConfigValueParser.cs`
  - `modules/utils/src/Localization/ModLang.cs`
  - `modules/utils/src/Inventory/ItemStackResolver.cs`
  - `modules/utils/src/Compatibility/LegacyModGuard.cs`
  - `mods/comerciantes/src/Config/ComerciantesConfig.cs`
  - `mods/comerciantes/src/ComerciantesLang.cs`
  - `mods/comerciantes/src/ComerciantesModSystem.cs`
  - `mods/comerciantes/assets/tradersoverhaul/config/configlib-patches.json`
  - `mods/comerciantes/assets/tradersoverhaul/lang/*.json`
  - `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLLang.cs`
  - `mods/seraph-qol/src/Inventory/ItemActivityModels.cs`
  - `mods/seraph-qol/src/Client/ItemActivityMonitor.cs`
  - `mods/seraph-qol/src/Client/ItemActivityOverlayRenderer.cs`
  - `mods/seraph-qol/src/Client/GuiDialogItemActivityHistory.cs`
  - `scripts/package-mods.ps1`
  - `tests/Utils.Tests/*`
  - `tests/SeraphQoL.Tests/*`
  - `AGENT.md`

## Objetivo y Alcance

Completar la deuda técnica detectada al cerrar `embed-ui-module` y corregir el bug de identidad de ítems del historial de actividad:

1. Controlar el debug de `tradersoverhaul` exclusivamente desde ConfigLib, también en builds Release, y retirar el selector Debug/Release del empaquetador.
2. Extraer `ConfigValueParser` a `modules/utils` con actualización en vivo y migrar ambos mods.
3. Extraer el helper i18n a `modules/utils` conservando los wrappers públicos de cada mod.
4. Extraer la resolución de `ItemStack` y corregir el nombre genérico del farol en el historial.
5. Avisar por consola si `seraphui` sigue instalado, sin borrar archivos automáticamente.

## Decisiones Tomadas

1. **Debug de traders:** `IsDebugActive()` devuelve `Config.EnableDebugLogging` sin `#if DEBUG`. La opción se mueve a una sección propia de ConfigLib, equivalente a la de `seraph-qol`.
2. **Empaquetador:** se elimina el toggle interactivo de Debug/Release; el empaquetado por menú usa Release. El parámetro CLI `-Configuration` se conserva para usos avanzados.
3. **`seraphui`:** solo se emite un warning de consola indicando que ya no es requerido y que debe eliminarse. No se borran archivos ni carpetas.
4. **`ConfigValueParser`:** se comparte en `Modules.Utils.Config` con overloads `out` y `Action<T>` para no perder la actualización en vivo de ConfigLib.
5. **`ModLang`:** helper estático con dominio como parámetro; `ComerciantesLang` y `SeraphQoLLang` quedan como wrappers delgados.
6. **Identidad de ítems:** `ItemIdentity` añade `DisplayName` y lo incluye en la igualdad; el nombre capturado desde el `ItemStack` real actúa como discriminante de variante (p. ej. material del farol). La resolución de iconos se centraliza en `ItemStackResolver` usando `Code` antes que `ItemId`.
7. **Alcance:** no se mueve `ItemIdentity` a `modules/utils` en esta tarea; solo se comparte el resolver. Se reevaluará si otro mod necesita la identidad.

## Checklist de Ejecución

- [x] 1. Explorar implementaciones actuales, API de `ItemStack`/`AssetLocation` y confirmar decisiones.
- [x] 2. Debug de traders:
  - [x] 2.1 `IsDebugActive()` controlado por `Config.EnableDebugLogging`.
  - [x] 2.2 Sección Debug en `configlib-patches.json` y claves lang en los 4 idiomas.
  - [x] 2.3 Retirar el toggle Debug/Release de `scripts/package-mods.ps1`.
- [x] 3. `ConfigValueParser` compartido:
  - [x] 3.1 Pruebas RED en `tests/Utils.Tests`.
  - [x] 3.2 Implementar `modules/utils/src/Config/ConfigValueParser.cs` y componente `Config`.
  - [x] 3.3 Migrar `SeraphQoLClientConfig` y `ComerciantesConfig`; eliminar parsers locales.
- [x] 4. `ModLang` compartido:
  - [x] 4.1 Pruebas RED de fallback/format.
  - [x] 4.2 Implementar `modules/utils/src/Localization/ModLang.cs` y componente `Localization`.
  - [x] 4.3 Adaptar `ComerciantesLang` y `SeraphQoLLang` sin cambiar su API pública.
- [x] 5. Identidad de ítems:
  - [x] 5.1 Pruebas RED: dos faroles con mismo `Id`/`Code` y distinto `DisplayName` son identidades distintas y conservan su nombre.
  - [x] 5.2 Añadir `DisplayName` a `ItemIdentity` y capturarlo desde el `ItemStack` en `ItemActivityMonitor`.
  - [x] 5.3 Implementar `modules/utils/src/Inventory/ItemStackResolver.cs` y componente `Inventory`.
  - [x] 5.4 Reemplazar `ResolveItemStack` duplicados en historial y overlay.
- [x] 6. Aviso de `seraphui`:
  - [x] 6.1 Implementar `modules/utils/src/Compatibility/LegacyModGuard.cs`.
  - [x] 6.2 Invocar el aviso desde `ComerciantesModSystem` y `SeraphQoLModSystem`.
  - [x] 6.3 Documentar la regla en `AGENT.md`.
- [x] 7. Documentación y changelogs:
  - [x] 7.1 `AGENT.md`: marcar cada punto ODD inmediatamente al completarlo.
  - [x] 7.2 `mods/comerciantes/changelogs/unreleased.md`: debug por ConfigLib.
  - [x] 7.3 `mods/seraph-qol/changelogs/unreleased.md`: fix del nombre de variantes.
  - [x] 7.4 Actualizar `publisher/description.html` y `metadata.md` si el cambio es visible.
- [x] 8. Verificación final:
  - [x] 8.1 `dotnet test VintageStoryMods.sln --no-restore -m:1` (275 pruebas correctas).
  - [x] 8.2 `pwsh -NoProfile -ExecutionPolicy Bypass -File scripts/package-mods.ps1 -BuildOnly` (0 warnings, 0 errores).
  - [x] 8.3 Revisión de Zero Dead Code y duplicación restante.

## Notas de Continuidad / Decisiones

- `AssetLocation` no expone `TryCreate`; se usa `AssetLocation.CreateOrNull(code)` para evitar excepciones al resolver códigos inválidos.
- `ItemStack.Attributes` puede incluir atributos volátiles (durabilidad, temperatura); por eso no se usa como clave de identidad. `DisplayName` capturado del stack real es más estable y refleja la variante.
- El aviso de `seraphui` se emite una vez por lado del juego al iniciar el `ModSystem`.
