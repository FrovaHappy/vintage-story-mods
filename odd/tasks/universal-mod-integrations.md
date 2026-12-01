# Task: Integraciones universales para mochilas modulares y crisoles de forja

- **Estado:** `in-progress`
- **Tamaño:** Sustancial / Multi-módulo (`mods/seraph-qol`, `tests/SeraphQoL.Tests`)
- **Orden de ejecución:**
  1. **Parte 1:** Integración con Modular Backpacks (`immersivemodularbackpacks`)
  2. **Parte 2:** Integración con Crucibulum (`CrucibulumForge`)

## Objetivo y alcance

Dar soporte sin referencias obligatorias a DLLs de terceros a:

1. **Parte 1 — Modular Backpacks (`immersivemodularbackpacks` 1.7.10):** permitir que Equip Shield encuentre un escudo guardado en un punto de anclaje externo de mochila (`placed_addons`), lo equipe y lo devuelva al mismo punto al alternar, con soporte extensible mediante detección automática y perfiles JSON avanzados.
2. **Parte 2 — Crucibulum (1.8.0):** permitir usar la calculadora de aleaciones al trabajar con el crisol de una forja Crucibulum (`GuiDialogCrucibleForge` / `BlockEntityCrucibulumForge`), manteniendo intacto el soporte existente para fogatas (`BlockEntityFirepit`), con soporte extensible mediante detección automática y perfiles JSON avanzados.

## Decisiones transversales confirmadas

- **Sin dependencias duras:** no exigir DLLs de mods compatibles para compilar ni ejecutar Seraph QoL.
- **Extensibilidad universal:** combinar detección/adaptadores automáticos para casos comunes con perfiles JSON avanzados para mods con estructuras propias (presets en `assets/seraphqol/config/` y/o overrides en `ModConfig/`, sin comandos de chat ni `/worldconfig`).
- **ConfigLib:** reutilizar controles existentes para Quick Swap y calculadora; evitar nuevos ajustes por mod salvo necesidad explícita.
- **Aislamiento y reutilización (`AGENT.md`):** mantener la lógica de planificación/resolución aislada de Harmony, red y GUI; si surge lógica compartible (p. ej., carga de perfiles o helpers transversales), evaluar su extracción a `modules/utils` previa confirmación.
- **TDD y verificación por parte:** cada parte sigue `Red → Green → Refactor`, actualiza i18n (`en`, `es-es`, `es-419`, `ru`), `mods/seraph-qol/changelogs/unreleased.md`, `publisher/` (si hay cambios visibles) y se verifica de forma independiente antes de pasar a la siguiente.

---

## Parte 1: Integración con Modular Backpacks (`immersivemodularbackpacks`)

### Archivos clave (Parte 1)
- `mods/seraph-qol/src/Client/EquipLightClientService.cs`
- `mods/seraph-qol/src/Inventory/EquipLightPlanner.cs`
- `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs`
- `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
- `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json` (si requiere ajuste)
- `tests/SeraphQoL.Tests/`

### Hallazgos y diseño (Parte 1)
- Modular Backpacks define categorías de anclaje por atributos (incluyendo `shield`) y persiste los accesorios como `ItemStack` anidados en el árbol `placed_addons` de la mochila, no como una `IInventory` independiente.
- La implementación actual de Equip Shield solo escanea hotbar/mochila ordinaria y el servidor solo permite intercambios en inventarios de jugador con nombres de clase de hotbar/mochila.
- El cambio previo de capacidad de mochilas comparte la captura base entre instancias cliente/servidor; conservar esa corrección y no reintroducir dependencias por código de mod.
- Un intercambio seguro debe validar y modificar `placed_addons` en el servidor, conservando el punto de anclaje original para devolver el escudo al alternar.

### Checklist de ejecución — Parte 1
- [x] 1.1. Analizar `immersivemodularbackpacks` y confirmar persistencia en `placed_addons` y flujo de retorno al anclaje.
- [ ] 1.2. Definir contratos de origen/destino para anclajes externos y perfiles JSON de equipamiento/anclajes.
- [ ] 1.3. Escribir pruebas unitarias TDD (`tests/SeraphQoL.Tests`) para detección en `placed_addons`, planificación de swap, retorno al anclaje original y validación autoritativa en servidor.
- [ ] 1.4. Implementar adaptador de Modular Backpacks + soporte de perfiles JSON en dominio, cliente y `ServerInventoryExecutor`.
- [ ] 1.5. Actualizar localización (`en`, `es-es`, `es-419`, `ru` si aplica), `mods/seraph-qol/changelogs/unreleased.md` y `publisher/` si hay cambios visibles.
- [ ] 1.6. Verificar Parte 1 (`dotnet test VintageStoryMods.sln --no-restore -m:1`, `scripts/package-mods.ps1 -BuildOnly`, Zero Dead Code y prueba manual con Modular Backpacks instalado y ausente).

### Criterios de aceptación (Parte 1)
- Equip Shield detecta el escudo anclado en `placed_addons`, intercambia sin duplicar ni perder ítems y devuelve el escudo al anclaje de origen al alternar.
- El servidor valida de forma autoritativa el origen y destino del intercambio.
- Funciona automáticamente cuando Modular Backpacks está presente y no falla cuando está ausente.

---

## Parte 2: Integración con Crucibulum (`CrucibulumForge`)

### Archivos clave (Parte 2)
- `mods/seraph-qol/src/Alloy/AlloyDepositService.cs`
- `mods/seraph-qol/src/Alloy/GuiDialogAlloyCalculator.cs`
- `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs`
- `mods/seraph-qol/src/SeraphQoLModSystem.cs`
- `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
- `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json` (si requiere ajuste)
- `tests/SeraphQoL.Tests/`

### Hallazgos y diseño (Parte 2)
- Crucibulum parchea la clase y entidad de la forja vanilla a `CrucibulumForge` (`BlockEntityCrucibulumForge : BlockEntityForge`), mantiene crisol en slot `0` y carga metálica en slots `2–5`, y abre `GuiDialogCrucibleForge : GuiDialogBlockEntity`.
- Publica `CrucibleStack` y `ChargeSlots`; el metal expone su temperatura mediante la API normal de `CollectibleObject`.
- La calculadora actual solo se abre desde `GuiDialogBlockEntityFirepit`; inspección y depósito requieren `BlockEntityFirepit` e `InventorySmelting`.
- **Alcance seguro:** exponer en la calculadora el contexto real del crisol (`CrucibleStack`), carga (`ChargeSlots`) y temperatura actuales. No habilitar depósitos ni retornos automáticos salvo que exista una ruta servidor segura y autoritativa. La fogata vanilla mantiene su flujo actual intacto.

### Checklist de ejecución — Parte 2
- [ ] 2.1. Confirmar contrato de lectura de contexto (`CrucibleStack`, `ChargeSlots`, temperatura) y evaluar si existe ruta servidor segura para depósito o si queda en solo lectura/contexto.
- [ ] 2.2. Escribir pruebas unitarias TDD (`tests/SeraphQoL.Tests`) para resolución de contexto de crisol/forja, lectura de temperatura y perfiles JSON de forjas/crisoles, manteniendo en verde las pruebas de fogata.
- [ ] 2.3. Implementar adaptador de Crucibulum + perfiles JSON en `GuiDialogAlloyCalculator`, parches de UI y servicios asociados.
- [ ] 2.4. Actualizar localización (`en`, `es-es`, `es-419`, `ru` si aplica), `mods/seraph-qol/changelogs/unreleased.md` y `publisher/` si hay cambios visibles.
- [ ] 2.5. Verificar Parte 2 (`dotnet test VintageStoryMods.sln --no-restore -m:1`, `scripts/package-mods.ps1 -BuildOnly`, Zero Dead Code y prueba manual con Crucibulum instalado y ausente).

### Criterios de aceptación (Parte 2)
- La calculadora se abre desde `GuiDialogCrucibleForge` mostrando crisol, carga metálica y temperatura reales.
- El comportamiento existente con fogatas (`BlockEntityFirepit` / `InventorySmelting`) permanece intacto.
- No se habilitan depósitos inseguros ni se introducen dependencias obligatorias a DLLs de Crucibulum.

---

## Notas de continuidad
- Los ítems previos 1–3 del plan original (análisis de paquetes, persistencia `placed_addons`, estructura de Crucibulum y acuerdo de UX universal) quedan consolidados como base de ambas partes.

