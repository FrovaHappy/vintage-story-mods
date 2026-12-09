# Task: El ordenamiento debe preservar variantes de ítems (cajas y herramientas)

- **Origen:** `mods/seraph-qol` (`seraphqol`). Reporte del usuario durante la QA en juego: al ordenar inventario se fusionaron cajas de distintos tipos (todas con `code=crate`) perdiendo las variantes; también se fusionan herramientas con distinta durabilidad. Requisito: la identidad de fusión respeta todas las propiedades del ítem y solo la comida ignora la durabilidad.
- **Estado:** `completed`
- **Archivos clave:**
  - `mods/seraph-qol/src/Inventory/ItemMergeIdentity.cs` (nuevo)
  - `mods/seraph-qol/src/Inventory/InventoryPlanningModels.cs`
  - `mods/seraph-qol/src/Inventory/InventorySortPlanner.cs`
  - `mods/seraph-qol/src/Inventory/ServerInventoryExecutor.cs`
  - `modules/utils/src/Inventory/ItemStackResolver.cs`
  - `mods/seraph-qol/src/Inventory/ItemTemperatureBlend.cs` (nuevo)
  - `tests/SeraphQoL.Tests/ItemMergeIdentityTests.cs` (nuevo)
  - `tests/SeraphQoL.Tests/ItemTemperatureBlendTests.cs` (nuevo)
  - `tests/SeraphQoL.Tests/InventorySortPlannerTests.cs`
  - `tests/Utils.Tests/ItemStackResolverTests.cs`
  - `mods/seraph-qol/changelogs/unreleased.md`

## Objetivo y Alcance

Al compactar/ordenar, dos stacks solo se fusionan si comparten la misma identidad de ítem: clase (`item`/`block`), id de collectible, durabilidad restante y todos los atributos. La única excepción es la comida: al ser apilable, ignora la durabilidad y el subárbol `transitionstate` (la frescura se sigue comparando por el ratio perecedero existente). La temperatura es transitoria para todos los ítems: al fusionar se promedia ponderada por cantidad, como en vanilla (pepitas y placas de metal calientes y frías).

## Decisiones cerradas

### Identidad de fusión (`ItemMergeIdentity`)

- `ItemMergeIdentity.Build(stackClass, collectibleId, attributes, remainingDurability, isPerishable)` devuelve una clave determinista.
- La clave parte de `stackClass + ':' + collectibleId` (evita colisiones entre ítem/bloque y distingue variantes de bloque como `crate`).
- No perecedero: añade `|dur={remainingDurability}` e incluye todos los atributos salvo `temperature` (transitoria, se promedia al fusionar).
- Perecedero: omite la durabilidad y excluye las claves `transitionstate` y `temperature`; el resto de atributos se respeta. La frescura y la temperatura se comparan en el planner con tolerancia `0.01`, y solo se permite que difieran cuando `Force-Stack Perishables` está activo.
- El crisol nunca se fusiona porque su `MaxStackSize` se mantiene en 1 (categoría no afectada por `AllowUnstackableContainersAndFurniture`).
- Serialización determinista: claves ordenadas con `StringComparison.Ordinal`, `TreeAttribute` filtrado con `Clone()` y `Convert.ToBase64String(ToBytes())`; `null` si no queda nada.

### Reutilización en `modules/utils`

- `ItemStackResolver` expone `SerializeAttributes(ITreeAttribute?, IReadOnlySet<string>?)` con la lógica determinista y `SerializeIdentityAttributes` delega en ella con `TransientAttributeKeys`. No se duplica el serializador.

### Planner y snapshots

- `SortSlotSnapshot` incorpora `MergeKey` como último campo del record.
- `InventorySortPlanner`: el bucket guarda `MergeKey`; `CanMergeWith` exige `MergeKey` idéntico (`Ordinal`) además del `ItemCode` y las reglas actuales de tamaño/frescura.
- `ServerInventoryExecutor` calcula `MergeKey` en los snapshots de ordenamiento y de quick store con `stack.Class`, `Collectible.Id`, `stack.Attributes`, `GetRemainingDurability` (solo no perecedero) e `isPerishable`.
- Al fusionar, `ItemTemperatureBlend.Average` calcula la media ponderada por cantidad y el executor la aplica con `Collectible.SetTemperature` solo si algún stack lleva temperatura explícita, tanto en el ordenamiento como en el force-stack de comida.

### Excepción declarada (AGENT §2.3)

- El cálculo de `MergeKey` dentro de `ServerInventoryExecutor` depende de `ItemStack`/`ICoreAPI` reales y no se ejecuta en tests sin el juego; se valida por compilación y suite completa. La identidad pura (`ItemMergeIdentity`) y el planner sí llevan pruebas TDD.

## Checklist

- [x] 1. Contratos / tipos: `ItemMergeIdentity`, `SortSlotSnapshot.MergeKey`, sobrecarga `ItemStackResolver.SerializeAttributes`.
- [x] 2. Pruebas unitarias (TDD, Red primero): identidad por id/clase/variante/durabilidad; comida ignora durabilidad, `transitionstate` y `temperature` pero conserva el resto de atributos (comidas, cuencos, tartas); temperatura ignorada en no perecederos en todos los formatos de metal (pepitas, metalbits, lingotes, placas, clavos, cabezas de herramientas, cadenas, etc.) conservando la distinción por `type`; orden de inserción indiferente; media ponderada de temperatura; planner no fusiona distinto `MergeKey`, sí fusiona igual `MergeKey`, fusiona no perecederos a distinta temperatura siempre y solo permite distinta frescura/temperatura en comida con Force-Stack activo.
- [x] 3. Implementación: planner, snapshots del executor y serializador compartido.
- [x] 4. Documentación: `unreleased.md` (`Fixed`) y `description.html`; fila P0 en `odd/tasks/index.md`.
- [x] 5. Verificación: `dotnet test VintageStoryMods.sln --no-restore -m:1` (599 pruebas en verde en la suite final), `scripts/package-mods.ps1 -BuildOnly` (0 errores) y Zero Dead Code. QA en juego confirmada por el usuario (cajas de distintos tipos, herramientas con distinto desgaste y metales a distinta temperatura).
