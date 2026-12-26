# Task: Dependencias, ayuda y aplicación de cambios

- **Origen:** Settings compartido · Comerciantes y Seraph QoL.
- **Estado:** `in-progress` · beta 1.7.0 · P2 · pendiente de verificación en juego.
- **Archivos clave:** `modules/setting/src/Core/{SettingDescriptor,SettingRegistry}.cs`, `modules/setting/src/Runtime/{SettingProviderBridge,RemoteProviderAdapter}.cs`, `modules/setting/src/UI/GuiDialogSettings.cs`, proveedores de ambos mods.

## Objetivo y alcance

Explicar por qué una opción está bloqueada, qué efecto tendrá y cuándo se aplicará.

## Decisiones

- Ampliar los activadores de sección con requisitos declarativos por ajuste. Evaluarlos contra el borrador, detectar ciclos y referencias inválidas al registrar el esquema. Conservar el valor desactivado y mostrar el motivo junto a un acceso al requisito visible.
- Mantener separados los permisos del servidor y las dependencias funcionales. Una dependencia satisfecha nunca concede permisos.
- El proveedor declara el momento de aplicación: al guardar, al recargar el mundo, al reiniciar el juego o mediante una acción del servidor. Omitir el indicador si falta información. Resumir las acciones necesarias tras confirmar el guardado.
- Compartir el contrato de aplicación y los resultados confirmados con [sincronización en caliente](archive/settings-live-sync.md). Distinguir valor configurado, valor efectivo y acción pendiente.
- Enriquecer la ayuda con valor predeterminado, rango, unidades y ejemplos calculados por el proveedor sobre el borrador, sin modificar el juego. Usar los cálculos del dominio para ilustrar cantidades de inventario o precios. Ofrecer la misma ayuda mediante foco y puntero.

## Checklist

- [x] Retirar el botón de requisito, conservar el control desactivado y abrir el requisito desde la etiqueta. Diferenciar propiedades, valores y avisos con VTML.

- [x] Probar cadenas de requisitos, ciclos, permisos, cambios sin guardar, proveedores antiguos y ejemplos coherentes con los cálculos reales.
- [x] Integrar metadatos opcionales en el puente, motivos de bloqueo, ayuda contextual e indicadores de aplicación.
- [ ] Verificar en ambos mods que los ejemplos se actualizan al editar y que un guardado rechazado no anuncia cambios aplicados.
- [ ] Completar la [verificación común](index.md#settings).
