# Task: Cupos de venta por unidades/GEV y presets de economía con markup independiente

- **Origen:** `mods/comerciantes` (`tradersoverhaul`)
- **Estado:** `completed`
- **Tamaño:** Sustancial / Multi-módulo
- **Archivos clave:**
  - `mods/comerciantes/src/Economy/PriceCalculator.cs`
  - `mods/comerciantes/src/Economy/WorldSaturationRegistry.cs`
  - `mods/comerciantes/src/Economy/SaturationGroupRegistry.cs`
  - `mods/comerciantes/src/Economy/SaturationCapRegistry.cs`
  - `mods/comerciantes/src/Economy/SaturationCapLedger.cs`
  - `mods/comerciantes/src/Config/ComerciantesConfig.cs`
  - `mods/comerciantes/src/ComerciantesModSystem.cs`
  - `mods/comerciantes/src/Network/TraderPackets.cs`
  - `mods/comerciantes/src/Client/GuiDialogCustomTrader.cs`
  - `mods/comerciantes/assets/tradersoverhaul/config/configlib-patches.json`
  - `mods/comerciantes/assets/tradersoverhaul/config/saturation_caps.json`
  - `mods/comerciantes/assets/tradersoverhaul/config/saturation_groups.json`
  - `mods/comerciantes/assets/tradersoverhaul/lang/{en,es-es,es-419,ru}.json`
  - `mods/comerciantes/changelogs/unreleased.md`
  - `mods/comerciantes/publisher/description.html`
  - `mods/comerciantes/publisher/metadata.md`
  - `tests/Comerciantes.Tests/PriceCalculatorTests.cs`
  - `tests/Comerciantes.Tests/SaturationCapRegistryTests.cs`
  - `tests/Comerciantes.Tests/SaturationCapLedgerTests.cs`
  - `tests/Comerciantes.Tests/ComerciantesConfigTests.cs`

## Objetivo y Alcance

### A. Cupos de venta

- Cada ítem/grupo tiene dos cupos independientes:
  - **Unidades** (`MaxUnits`), default global `2` (rango `0–20`), contadas localmente por comerciante.
  - **GEV** (`MaxVolumeGev`), contados globalmente entre comerciantes.
- Se bloquea al alcanzar cualquiera de los dos cupos.
- El GEV máximo automático se calcula como:
  $$\text{GEV}_{max} = \text{ValorBase} \times \text{MaxUnits} \times \text{SellPayoutMultiplier}$$
  donde `ValorBase` es el valor estimado por el juego.
- Un `MaxVolumeGev` explícito en JSON reemplaza la fórmula. `0` desactiva el cupo GEV; `MaxUnits = 0` desactiva el cupo de unidades.
- Los overrides viven en `SaturationCaps` (asset + `ModConfig`), con patrones exactos o wildcards. Un campo omitido hereda el default global.
- Si un lote cruza un cupo, se permite **un lote extra** y luego se detiene.
- Unidades y GEV usan una ventana móvil configurable (`SaturationCapWindowDays`, default `3` días).
- La saturación de precio conserva su `SaturationScope`/spillover y su recuperación diaria actual.
- La UI muestra unidades locales y GEV global en el tooltip de venta.
- El servidor es autoritativo y aplica los mismos cupos en comercio presencial y por snapshot.

### B. Presets de economía y markup

- Mantener `EconomyMode` (`Stingy`, `Balanced`, `Businessman`) y agregar `Custom`.
- `BuyPriceMultiplier` y `SellPayoutMultiplier` independientes, default `1.0`, rango `0.1–20.0`.
- Presets actuales: `Stingy` `1.25/0.75`, `Balanced` `1.0/1.0`, `Businessman` `1.0/1.2`.
- Cambiar preset actualiza los multiplicadores vinculados en ConfigLib; editar un multiplicador detecta el preset o pasa a `Custom`.
- `BuyPriceMultiplier` se aplica al precio raw; `SellPayoutMultiplier` al payout final del slot, con mínimo `1 ⚙`.
- Anti-arbitraje: precio raw unitario normalizado por `StackSize`, oferta más restrictiva y cap final contra la compra efectiva (`rawUnitPrice × BuyPriceMultiplier`).

## Checklist de Ejecución

- [x] 1. Contratos y modelos: `SaturationCapRegistry`, `SaturationCapLedger`, `SaturationCapSimulation`, campos de red y configuración.
- [x] 2. Pruebas unitarias: cupo de unidades, cupo GEV explícito, GEV automático, lote extra, ventana móvil, unidades locales/GEV global, presets y anti-arbitraje.
- [x] 3. Dominio: cupos en `Evaluate`/`EvaluateSellSlot`, ledger con ventana móvil y simulación multi-slot.
- [x] 4. Integración: carga/guardado del ledger, ConfigLib, tooltips, `lang` y `configlib-patches.json`.
- [x] 5. Documentación: `balance.md`, changelog y publisher.
- [x] 6. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1`, `scripts/package-mods.ps1 -BuildOnly` y revisión Zero Dead Code.

## Notas de Continuidad / Decisiones

- Unidades: locales por comerciante.
- GEV: global compartido entre comerciantes.
- Ventana móvil: `3` días por defecto, configurable.
- `MaxUnits = 0`: sin cupo de unidades.
- `MaxVolumeGev = 0` explícito: sin cupo GEV.
- Campo omitido en un override: hereda el default.
- GEV automático: `ValorBase × MaxUnits × SellPayoutMultiplier`.
- Se permite un lote extra al cruzar cualquiera de los cupos.
- La saturación de precio mantiene su scope y recuperación diaria.
- `SaturationVolumeCapMultiplier` fue reemplazado por `SaturationMaxUnits`, `SaturationCapWindowDays` y `SaturationCaps`.
