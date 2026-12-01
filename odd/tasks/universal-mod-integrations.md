# Task: Integraciones universales para mochilas modulares y crisoles de forja

- **Estado:** `in-progress`
- **Tamaño:** Sustancial / Multi-módulo (`mods/seraph-qol`, `tests/SeraphQoL.Tests`)
- **Archivos clave:**
  - `mods/seraph-qol/src/Client/EquipLightClientService.cs`
  - `mods/seraph-qol/src/Inventory/EquipLightPlanner.cs`
  - `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs`
  - `mods/seraph-qol/src/Alloy/AlloyDepositService.cs`
  - `mods/seraph-qol/src/Alloy/GuiDialogAlloyCalculator.cs`
  - `mods/seraph-qol/src/Patches/SeraphQoLInventoryPatches.cs`
  - `mods/seraph-qol/src/SeraphQoLModSystem.cs`
  - `mods/seraph-qol/src/Config/SeraphQoLClientConfig.cs`
  - `mods/seraph-qol/assets/seraphqol/config/configlib-patches.json`
  - `tests/SeraphQoL.Tests/`

## Objetivo y alcance

Dar soporte a:

1. **Modular Backpacks (`immersivemodularbackpacks` 1.7.10):** permitir que Equip Shield encuentre un escudo guardado en un punto de anclaje externo de mochila, lo equipe y lo devuelva al mismo punto al alternar.
2. **Crucibulum (1.8.0):** permitir usar la calculadora de aleaciones al trabajar con el crisol de una forja Crucibulum, además del soporte existente para fogatas.

La integración debe ser simple para quien juega, extensible a otros mods y no debe introducir referencias obligatorias a DLLs de terceros.

## Hallazgos iniciales

- El ZIP de Modular Backpacks define categorías de anclaje por atributos, incluyendo `shield`, y agrega almacenamiento modular a las mochilas. La implementación actual de Equip Shield solo escanea hotbar/mochila ordinaria; el servidor solo permite intercambios en inventarios de jugador con nombres de clase de hotbar/mochila.
- El ZIP de Crucibulum parchea la clase y entidad de la forja vanilla a `CrucibulumForge`. La calculadora actual se abre únicamente desde `GuiDialogBlockEntityFirepit`; inspección y depósito requieren `BlockEntityFirepit` e `InventorySmelting`.
- ConfigLib ya expone controles principales para Quick Swap y la calculadora. Evitar nuevos ajustes por mod si la detección automática y los controles existentes cubren la experiencia solicitada.
- El cambio anterior de capacidad de mochilas comparte la captura base entre instancias cliente/servidor; conservar esa corrección y no reintroducir dependencias por código de mod.
- Inspección adicional del código incluido por los mods: Modular Backpacks persiste los accesorios como `ItemStack` anidados en el árbol `placed_addons` de la mochila, no como una `IInventory` independiente. Un intercambio seguro debe validar y modificar ese árbol en el servidor, conservando el punto de anclaje original.
- Crucibulum implementa `BlockEntityCrucibulumForge : BlockEntityForge`, mantiene crisol en slot 0 y carga metálica en slots 2–5, y abre `GuiDialogCrucibleForge : GuiDialogBlockEntity`. Publica `CrucibleStack` y `ChargeSlots`; el metal ofrece su temperatura mediante la API normal de `CollectibleObject`.

## Decisiones confirmadas y pendientes

- **Confirmado por el usuario:** “universal” debe incluir compatibilidad configurable para mods desconocidos, no solo adaptadores incorporados para los dos casos de este pedido.
- **Confirmado por el usuario:** Crucibulum debe exponer el contexto real del crisol y su temperatura; el depósito/retorno solo se añade si puede mantenerse seguro y autoritativo.
- **Confirmado por el usuario:** combinar detección/adaptadores automáticos para casos comunes con perfiles JSON avanzados para casos especiales. El JSON es la vía de extensión para mods con estructuras propias; no se presupone que sus datos puedan descubrirse automáticamente.
- **Diseño a conservar:** el soporte de Modular Backpacks debe operar sobre `placed_addons` en servidor y devolver el escudo a su anclaje de origen. El soporte de Crucibulum debe mostrar el crisol, carga y temperatura actuales; no habilitar depósitos hasta tener una ruta servidor segura. La fogata vanilla mantiene su flujo actual.

## Checklist de ejecución

- [x] 1. Analizar los dos paquetes, el código existente y confirmar con el usuario el alcance universal y el contexto de Crucibulum.
- [x] 2. Identificar cómo Modular Backpacks persiste accesorios y cómo Crucibulum expone slots, temperatura y diálogo.
- [x] 3. Acordar la UX de compatibilidad: detección automática más perfiles JSON avanzados para casos especiales.
- [ ] 4. Implementar adaptadores/extensiones reutilizables con detección automática y perfiles configurables.
- [ ] 5. Añadir pruebas, actualizar changelog/localización/documentación directamente afectada y verificar con `dotnet test`, empaquetado Release y prueba manual con ambos mods instalados y ausentes.

## Criterios de aceptación

- Equip Shield detecta el escudo anclado, intercambia sin duplicar ni perder ítems y devuelve el escudo al anclaje de origen al alternar; el servidor valida el origen y destino.
- La calculadora se abre con el crisol Crucibulum correspondiente y mantiene intacto el comportamiento con fogatas.
- Las integraciones se activan automáticamente cuando el mod compatible está presente, salvo que se confirme una preferencia configurable diferente.
- No se exige instalar las DLL de los mods compatibles como dependencias de Seraph QoL.
