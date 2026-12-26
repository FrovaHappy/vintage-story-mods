# Traders: pago excesivo al ofrecer cuatro lotes de semillas de lino

- **Mod:** Comerciantes (`tradersoverhaul`)
- **Estado:** `open` · pendiente de reproducción
- **Reporte:** usuario en esta conversación, 2026-12-25, con captura del panel «What am I buying?».

## Reproducción

1. Abrir el comercio con un mercader que compre semillas de lino a razón de 2 unidades por 1 engranaje. En la captura aparece una tendencia de +25 %.
2. Colocar 2 semillas en cada una de 4 ranuras de venta, dejando la quinta vacía (8 semillas en total).
3. Revisar la cotización antes de confirmar.

**Observado:** las cuatro filas muestran `Flax seeds 2×1` y `+25 %`. La primera muestra 6 engranajes y las otras tres una flecha de agrupación. La captura no confirma cuánto se abona al cerrar el trato.

**Esperado según el reporte:** como máximo 4 engranajes por los cuatro lotes; puede ser menos si se aplican reducciones. La distribución entre ranuras no debería aumentar el pago.

## Investigación pendiente

- [ ] Comparar `1×8`, `2×4` y `4×2` con el mismo estado inicial del mercader y repetir con tendencia neutra.
- [ ] Verificar la tarifa efectiva por lote, el ajuste de +25 %, la agrupación y el redondeo. Distinguir el tamaño del lote del precio unitario.
- [ ] Comparar `sale.Payout` en `MarketSession`, `TotalPayoutGears` en `GuiDialogCustomTrader` y el saldo real tras confirmar. Determinar si el fallo afecta a la cotización, al pago o a ambos.
- [ ] Añadir una prueba de regresión para el caso reportado antes de corregirlo.
