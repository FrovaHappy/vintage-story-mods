# to-migration.md

Inventario de sistemas heredados detectados durante la revisión de `seraph-qol` y `comerciantes`. **No ejecutar cambios desde este archivo**: cada ítem debe convertirse en un ODD o en una tarea concreta antes de tocarse. Sirve como checklist de futura revisión.

- **Última revisión:** 2026-12-08
- **Alcance revisado:** `mods/seraph-qol/src`, `mods/comerciantes/src`, `modules/ui`, `modules/utils`.

## 1. Sistemas de debug heredados

### 1.1 `ModDebug` como singleton estático global

- **Archivo:** `modules/utils/src/Debug/ModDebug.cs`
- **Qué es:** servicio de log estático con estado mutable global (`Enabled`, `EchoToChat`, `OnLogMessage`, `_capi`, `_logger`, `_modName`) e inicialización por lado (`InitializeClient`/`InitializeServer`) más `Reset()`.
- **Problemas detectados:**
  - Estado global compartido por todos los módulos; el orden de inicialización/reconfiguración importa.
  - `OnLogMessage` solo se usa en pruebas (`tests/SeraphQoL.Tests/ModDebugTests.cs`); API potencialmente muerta o solo para tests.
  - `Log` usa `Logger.Notification` para todo, incluido debug de alto volumen.
  - El eco a chat está activado por defecto (`EchoToChat = true`) y construye HTML con colores hardcodeados (`#ffb050`, `#e0e0e0`) en `ModDebug.Log`.
  - `LogToPlayer` se usa solo en `mods/comerciantes` para mensajes de depuración de trading.
- **Riesgo actual:** el servidor de `seraph-qol` nunca llama `InitializeServer`; `ModDebug.Log` en `TryAutoLootHarvestable` (`SeraphQoLModSystem.cs`) queda como no-op aunque `Enabled` sea verdadero. El cliente sí se inicializa (`SeraphQoLModSystem.cs:297`).
- **Candidato:** reemplazar por un logger inyectado por módulo (sin estáticos), o al menos por una fachada con sinks explícitos y sin eco a chat por defecto.

### 1.2 Dos mecanismos de activación de debug distintos

- **`seraph-qol`:** `SERAPHQOL_DEV_MODE=1` (variable de entorno) + `ClientConfig.EnableDebugLogging`; el eco a chat se desactiva en dev mode (`SeraphQoLModSystem.cs:293-305`). Además se reasigna `ModDebug.Enabled` manualmente al cambiar config (`SeraphQoLModSystem.cs:1165-1168`), duplicando lo que ya hizo `InitializeClient`.
- **`comerciantes`:** `IsDebugActive() => Config.EnableDebugLogging` (`ComerciantesModSystem.cs:533`), sin variable de entorno.
- **Problema:** comportamiento distinto entre mods y dos fuentes de verdad para el mismo flag. Unificar en una sola política de debug (config + variable de entorno documentada) y eliminar la reasignación manual.
- **Archivos:** `mods/seraph-qol/src/SeraphQoLModSystem.cs`, `mods/comerciantes/src/ComerciantesModSystem.cs`.

### 1.3 Mensajes de debug en español y strings libres

- **Archivo:** `mods/comerciantes/src/ComerciantesModSystem.cs` (varias llamadas `ModDebug.Log`/`LogToPlayer` con texto en español).
- **Problema:** no son texto de jugador, pero mezclan idioma con la convención de código en inglés y dependen de concatenación de strings. Candidato a mensajes estructurados por categoría/clave.
- **Archivo relacionado:** `modules/utils/src/Debug/ModDebug.cs` (categorías como strings libres).

### 1.4 `LegacyModGuard` para `seraphui`

- **Archivo:** `modules/utils/src/Compatibility/LegacyModGuard.cs`
- **Qué hace:** avisa si el mod legado `seraphui` sigue instalado; los componentes UI ya están compilados en los mods.
- **Estado:** útil mientras exista el mod legado; candidato a retirar cuando se confirme que ya no se distribuye. No borrar sin verificar.

### 1.5 Sin comandos de chat de debug

- **Hallazgo:** no quedan `RegisterChatCommand`/`RegisterCommand` en el código revisado. Los ODD `remove-all-custom-commands` y `remove-settings-ui-and-commands` indican que ya se limpiaron. Mantener esa restricción.

## 2. System UI hardcodeada / herencia de nombres

### 2.1 Nombres heredados del módulo UI

- **Archivo:** `modules/ui/UI.csproj`
  - `AssemblyName` = `SeraphUI`
  - `RootNamespace` = `SystemUI`
- **Problema:** el módulo se llama `modules/ui`, el ensamblado `SeraphUI` y el namespace `SystemUI`; además existe el mod legado `seraphui` y su guard. Es fácil confundir el módulo compartido con el mod viejo.
- **Candidato:** unificar naming (`Modules.UI` o `SeraphUI.Shared`) y actualizar `LegacyModGuard`/documentación. Es un cambio de refactor, no urgente.

### 2.2 `SystemUITheme` existe pero muchos renderers no lo consumen

- **Archivo central:** `modules/ui/src/Theme/SystemUITheme.cs` (paleta `PositiveColor`, `NegativeColor`, `WarningColor`, `HighlightColor`, `AccentColor`, `NeutralColor`, `MutedColor`, tipografías y métricas).
- **Hardcodes detectados:**
  - `mods/seraph-qol/src/Client/ItemActivityCardRenderer.cs:290-292`: fuente propia con `WithFontSize(14f)`.
  - `mods/seraph-qol/src/Client/SvgIconButton.cs:15-16,133,184,319`: colores hover/shadow/normal/toggle y tamaño `13f`.
  - `mods/seraph-qol/src/Client/InventoryButtonsComposer.cs:70-116`: colores de botones (`84,185,222`, `224,198,111`, `125,230,130`) y fallback procedural marrón `#9F6833` en `:354`.
  - `mods/seraph-qol/src/Visuals/SlotIndicatorRenderer.cs:276-289`: verde salvia `#9BAC7F` y paletas de frescura/salud hardcodeadas.
  - `mods/seraph-qol/src/Compass/CompassHudRenderer.cs:626-628`: fuente/weight propios.
  - `mods/seraph-qol/src/Visuals/BeehiveAlertRenderer.cs:257-259`: fuente/weight propios.
  - `mods/seraph-qol/src/Exploration/GroundItemHighlightRenderer.cs:368`: fuente/weight propios.
  - `mods/seraph-qol/src/Interaction/RadialRenderHelper.cs:296`: fuente/weight propios.
  - `mods/seraph-qol/src/Visuals/AnimalSexIndicatorRenderer.cs:560,613`: Cairo crudo con `SelectFontFace("Sans", ...)`.
- **Problema:** inconsistencia visual y duplicación de valores; un cambio de tema no se propaga a estos puntos.
- **Candidato:** mover colores/fuentes/métricas a `SystemUITheme` (o a un tema específico del mod) y hacer que los renderers lo reciban por constructor.

### 2.3 Métricas y layouts hardcodeados

- **`SeraphQoLModSystem.UpdateCompassLayout` (`SeraphQoLModSystem.cs:1203-1209`):** usa `56.0 * scale` y `10.0` como márgenes mágicos.
- **`SeraphQoLCompassPatches`:** `CompassBlockInfoTopMargin` estático mutable y transpiler sobre `GuiStyle.DialogToScreenPadding` (`SeraphQoLCompassPatches.cs:17-23`).
- **`HandbookFillButtonComponent.cs:198`:** ancho fijo `220` para el hover.
- **`InventoryButtonsComposer` / diálogos:** múltiples bounds fijos y offsets; revisar si deben vivir en el tema o en constantes nombradas.
- **Problema:** valores duplicados entre parche, renderer y layout; difícil de ajustar por resolución/escala.
- **Candidato:** centralizar métricas en el tema o en un `LayoutMetrics` por feature, con nombres semánticos.

### 2.4 Strings de UI y HTML

- **Hallazgo:** no se detectaron textos de jugador hardcodeados en los `GuiDialog*` revisados; la localización parece canalizada por `SeraphQoLLang` y los JSON de `lang`.
- **Excepción:** `ModDebug.Log` construye HTML con colores hardcodeados para el chat (`#ffb050`, `#e0e0e0`). Es debug, no UI de juego, pero conviene sacarlo del logger.
- **Candidato:** si se conserva el eco a chat, usar una constante de tema y no HTML embebido.

## 3. Service locator estático y reflexión

### 3.1 `ClientInstance` / `ServerInstance` en parches

- **Archivos:** `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs:21-22` y otros parches (`SeraphQoLHandbookPatches`, `SeraphQoLResourceParticlePatches`).
- **Qué es:** los parches Harmony acceden al `SeraphQoLModSystem` completo mediante propiedades estáticas.
- **Problema:** acopla los parches a toda la superficie del ModSystem y complica tests; es un service locator global.
- **Candidato:** exponer solo `ISharedStateReader` y servicios de dominio acotados; o un contexto de mod explícito. Se relaciona con la Fase 5 del ODD `shared-policy-authority.md`.

### 3.2 Reflexión para ConfigLib y GUI

- **`SeraphQoLModSystem.cs`:** `GetConfigLibConfig`, `GetSetting`/`SetValue`, `ReadServerConfigFromConfigLib`, `PersistConfigLibSnapshotToJson`, `GetAllConfigLibKeys` (reflexión sobre ConfigLib).
- **`SeraphQoLModSystem.cs:46-47`:** `CreatureContentsEntityField` por reflexión para cerrar el GUI de autoloot.
- **`SeraphQoLCompassPatches.cs`:** reflexión sobre `GuiStyle.DialogToScreenPadding`.
- **Problema:** fragilidad ante cambios de API; la parte de ConfigLib se elimina en la Fase 3 del ODD de política. Las otras dos deberían aislarse en adaptadores con fallback seguro.

## 4. Configuración legada

- **`MergeServerSettingsIfCombinedNewer` / `LoadServerConfigFromCombined` / `StoreMergedConfig`:** heurística por timestamp entre `seraphqol.json` y `seraphqol-server.json` para migrar el formato combinado antiguo. Se retira en la Fase 3 del ODD de política, tras una migración única.
- **`_suppressConfigLibEvents`:** flag para evitar bucles de eventos al escribir en ConfigLib. Se elimina en la Fase 3.
- **`EffectiveServerPolicy`:** record posicional de ~50 parámetros. Se reemplaza por `SharedPolicy` compuesta en el ODD de política.
- **`AssetPolicyApplyGate`:** puerta ad-hoc para single-player. Se reemplaza por `PolicyOwnershipResolver` en la Fase 2.

## 5. Prioridad sugerida para futuras tareas

1. **P0 — Debug:** unificar activación, inicializar servidor, eliminar eco a chat por defecto y HTML hardcodeado. Impacto bajo, mejora de diagnóstico.
2. **P1 — Tema UI:** migrar renderers a `SystemUITheme` y extraer métricas mágicas. Impacto visual, no funcional.
3. **P2 — Naming heredado:** resolver `SeraphUI`/`SystemUI`/`seraphui` y el guard legado.
4. **P3 — Service locator/reflexión:** reducir `ClientInstance` y aislar reflexión restante en adaptadores.

## 6. Relaciones con ODD activos

- `odd/tasks/shared-policy-authority.md`: fuente única de política, `SettingsService` y fachada read-only. Varios ítems de este inventario (ConfigLib, service locator, `EffectiveServerPolicy`) se cierran allí.
- `odd/tasks/item-event-history.md`: reemplazo del sistema de historial de ítems. Consume la identidad estable de `ItemStackResolver` y debe evitar nuevas dependencias de `ModDebug`.
- `odd/tasks/archive/seraphqol-inventory-and-particle-bugfixes.md`: regresiones de cantidades y partículas (cerrado); comparte la verificación de stacks y el cierre visual de partículas.
- `odd/tasks/item-pickup-and-drop-history.md`: ODD anterior, conservado como referencia de la iteración 2 y de la QA visual.

## 7. Notas

- Este archivo es un inventario, no un plan de implementación. Cada ítem que se priorice debe pasar a `odd/tasks/` con objetivo, decisiones cerradas, archivos y checklist.
- No se debe borrar `LegacyModGuard` ni los avisos de `seraphui` sin confirmar que el mod legado ya no se distribuye.
- La migración de política compartida tiene su propio ODD: `odd/tasks/shared-policy-authority.md`.
