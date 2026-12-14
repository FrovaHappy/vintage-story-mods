using SeraphQoL.Bloomery;
using SeraphQoL.Config;
using SeraphQoL.Network;
using SeraphQoL.Policy;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphQoL.Inventory;

/// <summary>
/// Menú autoritativo del bajo horno. En preparación el contenido vive en un inventario temporal
/// sincronizado con el protocolo vanilla y se vuelca al bloque al cerrar. Durante la combustión
/// la sesión es una copia de solo lectura que nunca mueve los ítems del bloque.
/// </summary>
public sealed partial class ServerInventoryExecutor
{
    private const int BloomeryFuelSlotIndex = BloomeryBlockAccess.FuelSlotIndex;
    private const int BloomeryOreSlotIndex = BloomeryBlockAccess.OreSlotIndex;
    private const int BloomeryOutputSlotIndex = BloomeryBlockAccess.OutputSlotIndex;
    private const int BloomeryFuelSecondarySlotIndex = BloomeryBlockAccess.FuelSecondarySlotIndex;
    private const int BloomeryOreSecondarySlotIndex = BloomeryBlockAccess.OreSecondarySlotIndex;
    private const int BloomeryOreTertiarySlotIndex = BloomeryBlockAccess.OreTertiarySlotIndex;
    private const string BloomeryChimneyCodeFragment = "bloomerychimney";

    private readonly Dictionary<string, BloomeryMenuSession> _bloomerySessions = new(StringComparer.Ordinal);

    private sealed record BloomeryMenuSession(
        BlockPos Pos,
        IServerPlayer Player,
        BloomeryMenuInventory Inventory,
        bool ReadOnly);

    public BloomeryScanResultPacket HandleBloomeryScan(
        IServerPlayer player,
        RequestBloomeryScanPacket packet,
        InventoryPolicy policy)
    {
        var result = new BloomeryScanResultPacket
        {
            Pos = packet.Pos?.Copy() ?? new BlockPos(0),
            FeatureEnabled = policy.BloomeryCalculatorEnabled,
            CapacityMultiplier = BloomeryInteractionGuard.ClampMultiplier(policy.BloomeryCapacityMultiplier),
            MixedFuelEnabled = policy.BloomeryMixedFuelEnabled
        };

        IWorldAccessor? world = player.Entity?.World;
        if (world == null || packet.Pos == null)
        {
            result.MessageKey = "bloomery-error-block-missing";
            return result;
        }

        BlockEntityBloomery? bloomery = world.BlockAccessor.GetBlockEntity(packet.Pos) as BlockEntityBloomery;
        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(bloomery);
        bool hasOutput = inventory?[BloomeryOutputSlotIndex].Itemstack is { StackSize: > 0 };
        bool isBurning = bloomery?.IsBurning ?? false;

        var state = new BloomeryOpenState(
            policy.BloomeryCalculatorEnabled,
            bloomery != null,
            inventory != null,
            bloomery != null ? DistanceToBlockCenter(player, bloomery.Pos) : -1,
            isBurning,
            hasOutput,
            policy.BloomeryAllowMenuWhileBurning,
            policy.BloomeryAllowEarlyExtinguish);

        BloomeryRejection rejection = BloomeryInteractionGuard.ValidateOpen(state);
        if (rejection != BloomeryRejection.None)
        {
            result.MessageKey = BloomeryInteractionGuard.MessageKey(rejection);
            return result;
        }

        if (policy.RequireLandClaimPermission
            && !world.Claims.TryAccess(player, packet.Pos, EnumBlockAccessFlags.Use))
        {
            result.MessageKey = "bloomery-error-claim";
            return result;
        }

        if (bloomery == null || inventory == null) return result;

        string inventoryId = BloomeryMenuInventory.BuildInventoryId(packet.Pos, player.PlayerUID);
        if (!_bloomerySessions.TryGetValue(inventoryId, out BloomeryMenuSession? session))
        {
            if (FindBloomerySessionAt(packet.Pos) != null)
            {
                result.MessageKey = "bloomery-error-busy";
                return result;
            }

            bool readOnly = isBurning;
            var menu = new BloomeryMenuInventory(inventoryId, world.Api);
            menu.Configure(policy.BloomeryCapacityMultiplier, policy.BloomeryMixedFuelEnabled, readOnly);
            if (readOnly)
            {
                CopyBloomeryContentsToMenu(bloomery, inventory, menu, policy.BloomeryMixedFuelEnabled);
            }
            else
            {
                MoveBloomeryContentsIntoMenu(bloomery, inventory, menu, policy.BloomeryMixedFuelEnabled);
            }

            player.InventoryManager.Inventories[inventoryId] = menu;
            player.InventoryManager.OpenInventory(menu);
            session = new BloomeryMenuSession(packet.Pos.Copy(), player, menu, readOnly);
            _bloomerySessions[inventoryId] = session;
        }

        result.Valid = true;
        FillBloomerySnapshot(world, bloomery, session.Inventory, result, policy);
        return result;
    }

    public void HandleBloomeryClose(IServerPlayer player, BloomeryClosePacket packet, InventoryPolicy policy)
    {
        if (packet.Pos == null) return;

        string inventoryId = BloomeryMenuInventory.BuildInventoryId(packet.Pos, player.PlayerUID);
        if (!_bloomerySessions.Remove(inventoryId, out BloomeryMenuSession? session)) return;

        player.InventoryManager.CloseInventory(session.Inventory);

        IWorldAccessor? world = player.Entity?.World;
        if (session.ReadOnly)
        {
            session.Inventory.DiscardAll();
            return;
        }

        if (world != null) DrainMenuIntoWorld(world, player, session, dropAtBlock: false);
    }

    /// <summary>
    /// Valida y ejecuta el apagado anticipado. Devuelve un snapshot de error si falla, o
    /// <c>null</c> si el horno se apagó y la sesión se cerró correctamente.
    /// </summary>
    public BloomeryScanResultPacket? HandleBloomeryExtinguish(
        IServerPlayer player,
        BloomeryExtinguishPacket packet,
        InventoryPolicy policy)
    {
        var error = new BloomeryScanResultPacket
        {
            Pos = packet.Pos?.Copy() ?? new BlockPos(0),
            FeatureEnabled = policy.BloomeryCalculatorEnabled,
            CapacityMultiplier = BloomeryInteractionGuard.ClampMultiplier(policy.BloomeryCapacityMultiplier),
            MixedFuelEnabled = policy.BloomeryMixedFuelEnabled
        };

        IWorldAccessor? world = player.Entity?.World;
        if (world == null || packet.Pos == null)
        {
            error.MessageKey = "bloomery-error-block-missing";
            return error;
        }

        BlockEntityBloomery? bloomery = world.BlockAccessor.GetBlockEntity(packet.Pos) as BlockEntityBloomery;
        InventoryGeneric? inventory = BloomeryBlockAccess.GetInventory(bloomery);
        bool hasOutput = inventory?[BloomeryOutputSlotIndex].Itemstack is { StackSize: > 0 };

        var state = new BloomeryExtinguishState(
            policy.BloomeryCalculatorEnabled,
            policy.BloomeryAllowEarlyExtinguish,
            bloomery != null,
            inventory != null,
            bloomery != null ? DistanceToBlockCenter(player, bloomery.Pos) : -1,
            bloomery?.IsBurning ?? false,
            hasOutput);

        BloomeryRejection rejection = BloomeryInteractionGuard.ValidateExtinguish(state);
        if (rejection != BloomeryRejection.None)
        {
            error.MessageKey = BloomeryInteractionGuard.MessageKey(rejection);
            return error;
        }

        if (policy.RequireLandClaimPermission
            && !world.Claims.TryAccess(player, packet.Pos, EnumBlockAccessFlags.Use))
        {
            error.MessageKey = "bloomery-error-claim";
            return error;
        }

        if (bloomery == null) return error;

        BloomeryBlockAccess.StopBurning(bloomery);

        string inventoryId = BloomeryMenuInventory.BuildInventoryId(packet.Pos, player.PlayerUID);
        if (_bloomerySessions.Remove(inventoryId, out BloomeryMenuSession? session))
        {
            player.InventoryManager.CloseInventory(session.Inventory);
            if (session.ReadOnly)
            {
                session.Inventory.DiscardAll();
            }
            else
            {
                DrainMenuIntoWorld(world, player, session, dropAtBlock: false);
            }
        }

        return null;
    }

    public void HandleBloomeryDisconnect(IServerPlayer player)
    {
        IWorldAccessor? world = player.Entity?.World;
        List<KeyValuePair<string, BloomeryMenuSession>> pending = _bloomerySessions
            .Where(entry => string.Equals(entry.Value.Player.PlayerUID, player.PlayerUID, StringComparison.Ordinal))
            .ToList();

        foreach ((string inventoryId, BloomeryMenuSession session) in pending)
        {
            _bloomerySessions.Remove(inventoryId);
            player.InventoryManager.CloseInventory(session.Inventory);
            if (session.ReadOnly)
            {
                session.Inventory.DiscardAll();
            }
            else if (world != null)
            {
                DrainMenuIntoWorld(world, player, session, dropAtBlock: true);
            }
        }
    }

    /// <summary>
    /// Antes de guardar el mundo devuelve el contenido de todos los menús de preparación al bloque,
    /// para que nunca se pierda si el servidor se cae con un diálogo abierto. Las sesiones de solo
    /// lectura solo descartan su copia.
    /// </summary>
    public List<(IServerPlayer Player, BlockPos Pos)> HandleBloomerySaveAll()
    {
        var affected = new List<(IServerPlayer, BlockPos)>();

        foreach ((string inventoryId, BloomeryMenuSession session) in _bloomerySessions.ToList())
        {
            _bloomerySessions.Remove(inventoryId);

            IServerPlayer player = session.Player;
            player.InventoryManager.CloseInventory(session.Inventory);

            if (session.ReadOnly)
            {
                session.Inventory.DiscardAll();
                continue;
            }

            if (player.Entity?.World is { } world)
            {
                DrainMenuIntoWorld(world, player, session, dropAtBlock: false);
                affected.Add((player, session.Pos));
            }
            else
            {
                session.Inventory.DiscardAll();
            }
        }

        return affected;
    }

    private BloomeryMenuSession? FindBloomerySessionAt(BlockPos pos)
    {
        foreach (BloomeryMenuSession session in _bloomerySessions.Values)
        {
            if (session.Pos.Equals(pos)) return session;
        }

        return null;
    }

    private static void MoveBloomeryContentsIntoMenu(
        BlockEntityBloomery bloomery,
        InventoryGeneric inventory,
        BloomeryMenuInventory menu,
        bool mixedFuelEnabled)
    {
        MoveBlockSlotIntoMenu(
            inventory,
            BloomeryOreSlotIndex,
            menu,
            BloomeryMenuInventory.OrePrimarySlotIndex);
        MoveBlockSlotIntoMenu(
            inventory,
            BloomeryOreSecondarySlotIndex,
            menu,
            BloomeryMenuInventory.OreEquivalentSlotIndex);
        MoveBlockSlotIntoMenu(
            inventory,
            BloomeryOreTertiarySlotIndex,
            menu,
            BloomeryMenuInventory.OreEquivalent2SlotIndex);

        MoveBlockSlotIntoMenu(inventory, BloomeryFuelSlotIndex, menu, BloomeryMenuInventory.FuelSlotIndex);
        if (mixedFuelEnabled)
        {
            MoveBlockSlotIntoMenu(
                inventory,
                BloomeryFuelSecondarySlotIndex,
                menu,
                BloomeryMenuInventory.FuelSecondarySlotIndex);
        }

        bloomery.MarkDirty(true);
    }

    private static void MoveBlockSlotIntoMenu(
        InventoryGeneric inventory,
        int blockSlotIndex,
        BloomeryMenuInventory menu,
        int menuSlotIndex)
    {
        if (blockSlotIndex >= inventory.Count) return;
        ItemSlot slot = inventory[blockSlotIndex];
        if (slot.Itemstack == null) return;

        menu[menuSlotIndex].Itemstack = slot.Itemstack;
        slot.Itemstack = null;
        slot.MarkDirty();
    }

    /// <summary>
    /// Copia el contenido del bloque a la sesión de solo lectura sin vaciar el bloque.
    /// </summary>
    private static void CopyBloomeryContentsToMenu(
        BlockEntityBloomery bloomery,
        InventoryGeneric inventory,
        BloomeryMenuInventory menu,
        bool mixedFuelEnabled)
    {
        CopyBlockSlotIntoMenu(inventory, BloomeryOreSlotIndex, menu, BloomeryMenuInventory.OrePrimarySlotIndex);
        CopyBlockSlotIntoMenu(inventory, BloomeryOreSecondarySlotIndex, menu, BloomeryMenuInventory.OreEquivalentSlotIndex);
        CopyBlockSlotIntoMenu(inventory, BloomeryOreTertiarySlotIndex, menu, BloomeryMenuInventory.OreEquivalent2SlotIndex);
        CopyBlockSlotIntoMenu(inventory, BloomeryFuelSlotIndex, menu, BloomeryMenuInventory.FuelSlotIndex);
        if (mixedFuelEnabled)
        {
            CopyBlockSlotIntoMenu(
                inventory,
                BloomeryFuelSecondarySlotIndex,
                menu,
                BloomeryMenuInventory.FuelSecondarySlotIndex);
        }
    }

    private static void CopyBlockSlotIntoMenu(
        InventoryGeneric inventory,
        int blockSlotIndex,
        BloomeryMenuInventory menu,
        int menuSlotIndex)
    {
        if (blockSlotIndex >= inventory.Count) return;
        ItemStack? stack = inventory[blockSlotIndex].Itemstack;
        if (stack != null) menu[menuSlotIndex].Itemstack = stack.Clone();
    }

    private static void FillBloomerySnapshot(
        IWorldAccessor world,
        BlockEntityBloomery bloomery,
        BloomeryMenuInventory menu,
        BloomeryScanResultPacket result,
        InventoryPolicy policy)
    {
        ItemStack? orePrimary = menu[BloomeryMenuInventory.OrePrimarySlotIndex].Itemstack;
        ItemStack? oreSecondary = menu[BloomeryMenuInventory.OreEquivalentSlotIndex].Itemstack;
        ItemStack? oreTertiary = menu[BloomeryMenuInventory.OreEquivalent2SlotIndex].Itemstack;
        ItemStack? fuel = menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack;
        ItemStack? fuelSecondary = menu[BloomeryMenuInventory.FuelSecondarySlotIndex].Itemstack;
        ItemStack? output = BloomeryBlockAccess.GetInventory(bloomery)?[BloomeryOutputSlotIndex].Itemstack;
        bool hasOutput = output is { StackSize: > 0 };

        result.IsBurning = bloomery.IsBurning;
        result.HasOutput = hasOutput;
        result.OreCount = orePrimary?.StackSize ?? 0;
        result.OreCode = orePrimary?.Collectible?.Code?.ToString() ?? string.Empty;
        result.OreSecondaryCount = oreSecondary?.StackSize ?? 0;
        result.OreSecondaryCode = oreSecondary?.Collectible?.Code?.ToString() ?? string.Empty;
        result.OreTertiaryCount = oreTertiary?.StackSize ?? 0;
        result.OreTertiaryCode = oreTertiary?.Collectible?.Code?.ToString() ?? string.Empty;
        result.FuelCount = fuel?.StackSize ?? 0;
        result.FuelCode = fuel?.Collectible?.Code?.ToString() ?? string.Empty;
        result.FuelSecondaryCount = fuelSecondary?.StackSize ?? 0;
        result.FuelSecondaryCode = fuelSecondary?.Collectible?.Code?.ToString() ?? string.Empty;
        result.EffectiveRatio = menu.EffectiveRatio;
        result.HasChimney = HasBloomeryChimney(world, bloomery.Pos);
        result.IsReadOnly = menu.IsReadOnly;
        result.BurningStartTotalDays = BloomeryBlockAccess.GetBurningStartTotalDays(bloomery);
        result.BurningUntilTotalDays = BloomeryBlockAccess.GetBurningUntilTotalDays(bloomery);
        result.CanExtinguish = bloomery.IsBurning
            && policy.BloomeryCalculatorEnabled
            && policy.BloomeryAllowEarlyExtinguish
            && !hasOutput;
        result.MixedFuelEnabled = menu.MixedFuelEnabled;
    }

    /// <summary>
    /// Vuelca el inventario de preparación al bloque. Si el bloque desapareció (o sus casillas ya no
    /// están libres) los ítems vuelven al jugador, nunca se pierden.
    /// </summary>
    private void DrainMenuIntoWorld(
        IWorldAccessor world,
        IServerPlayer player,
        BloomeryMenuSession session,
        bool dropAtBlock)
    {
        BloomeryMenuInventory menu = session.Inventory;
        if (session.ReadOnly)
        {
            menu.DiscardAll();
            return;
        }

        int effectiveRatio = menu.EffectiveRatio;
        int capacityMultiplier = menu.CapacityMultiplier;
        bool mixedFuel = menu.MixedFuelEnabled;
        ItemStack? oreA = menu[BloomeryMenuInventory.OrePrimarySlotIndex].Itemstack;
        ItemStack? oreB = menu[BloomeryMenuInventory.OreEquivalentSlotIndex].Itemstack;
        ItemStack? oreC = menu[BloomeryMenuInventory.OreEquivalent2SlotIndex].Itemstack;
        ItemStack? fuelA = menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack;
        ItemStack? fuelB = menu[BloomeryMenuInventory.FuelSecondarySlotIndex].Itemstack;
        ItemStack?[] menuOres = { oreA, oreB, oreC };
        int[] blockOreSlots = { BloomeryOreSlotIndex, BloomeryOreSecondarySlotIndex, BloomeryOreTertiarySlotIndex };
        BloomeryMaterial? canonicalMaterial = null;
        foreach (ItemStack? ore in menuOres)
        {
            if (ore == null) continue;
            canonicalMaterial = BloomeryMaterialClassifier.DescribeOre(ore, world);
            if (canonicalMaterial != null) break;
        }

        menu[BloomeryMenuInventory.OrePrimarySlotIndex].Itemstack = null;
        menu[BloomeryMenuInventory.OreEquivalentSlotIndex].Itemstack = null;
        menu[BloomeryMenuInventory.OreEquivalent2SlotIndex].Itemstack = null;
        menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack = null;
        menu[BloomeryMenuInventory.FuelSecondarySlotIndex].Itemstack = null;

        BlockEntityBloomery? bloomery = world.BlockAccessor.GetBlockEntity(session.Pos) as BlockEntityBloomery;
        InventoryGeneric? target = BloomeryBlockAccess.GetInventory(bloomery);

        bool targetAvailable = bloomery != null
            && target != null
            && target.Count >= BloomeryBlockAccess.BlockSlotCount
            && target[BloomeryOreSlotIndex].Empty
            && target[BloomeryOreSecondarySlotIndex].Empty
            && target[BloomeryOreTertiarySlotIndex].Empty
            && target[BloomeryFuelSlotIndex].Empty
            && target[BloomeryOutputSlotIndex].Empty
            && (!mixedFuel || target[BloomeryFuelSecondarySlotIndex].Empty);

        if (!targetAvailable)
        {
            if (oreA != null) ReturnStack(world, player, oreA, session.Pos, dropAtBlock);
            if (oreB != null) ReturnStack(world, player, oreB, session.Pos, dropAtBlock);
            if (oreC != null) ReturnStack(world, player, oreC, session.Pos, dropAtBlock);
            if (fuelA != null) ReturnStack(world, player, fuelA, session.Pos, dropAtBlock);
            if (fuelB != null) ReturnStack(world, player, fuelB, session.Pos, dropAtBlock);

            bloomery?.MarkDirty(true);
            return;
        }

        InventoryGeneric targetInventory = target!;
        int oreCapacity = BloomeryCalculatorLogic.OreCapacity(effectiveRatio, capacityMultiplier);
        int remainingOreCapacity = oreCapacity;
        for (int i = 0; i < menuOres.Length; i++)
        {
            ItemStack? ore = menuOres[i];
            if (ore == null) continue;

            BloomeryMaterial? material = BloomeryMaterialClassifier.DescribeOre(ore, world);
            if (canonicalMaterial == null || material == null
                || !BloomeryCalculatorLogic.AreEquivalent(canonicalMaterial, material))
            {
                ReturnStack(world, player, ore, session.Pos, dropAtBlock);
                continue;
            }

            int slotIndex = blockOreSlots[i];
            if (slotIndex >= targetInventory.Count)
            {
                ReturnStack(world, player, ore, session.Pos, dropAtBlock);
                continue;
            }

            int keep = Math.Min(ore.StackSize, remainingOreCapacity);
            if (keep > 0)
            {
                ItemStack kept = ore.Clone();
                kept.StackSize = keep;
                targetInventory[slotIndex].Itemstack = kept;
                targetInventory[slotIndex].MarkDirty();
                remainingOreCapacity -= keep;
            }

            int overflow = ore.StackSize - keep;
            if (overflow > 0)
            {
                ItemStack extra = ore.Clone();
                extra.StackSize = overflow;
                ReturnStack(world, player, extra, session.Pos, dropAtBlock);
            }
        }

        int fuelCapacity = BloomeryCalculatorLogic.FuelCapacity(capacityMultiplier);
        int written = WriteFuelStack(world, player, targetInventory, fuelA, BloomeryFuelSlotIndex, fuelCapacity, session.Pos, dropAtBlock);
        int remainingCapacity = Math.Max(0, fuelCapacity - written);
        if (mixedFuel && fuelB != null)
        {
            WriteFuelStack(
                world,
                player,
                targetInventory,
                fuelB,
                BloomeryFuelSecondarySlotIndex,
                remainingCapacity,
                session.Pos,
                dropAtBlock);
        }
        else if (fuelB != null)
        {
            ReturnStack(world, player, fuelB, session.Pos, dropAtBlock);
        }

        bloomery!.MarkDirty(true);
        player.InventoryManager.BroadcastHotbarSlot();
    }

    /// <summary>
    /// Escribe hasta <paramref name="capacity"/> unidades de combustible en la casilla indicada y
    /// devuelve el excedente al jugador o al bloque.
    /// </summary>
    private static int WriteFuelStack(
        IWorldAccessor world,
        IServerPlayer player,
        InventoryGeneric target,
        ItemStack? fuel,
        int slotIndex,
        int capacity,
        BlockPos pos,
        bool dropAtBlock)
    {
        if (fuel == null || fuel.StackSize <= 0 || capacity <= 0) return 0;

        int keep = Math.Min(fuel.StackSize, capacity);
        if (keep > 0)
        {
            if (slotIndex >= target.Count)
            {
                keep = 0;
            }
            else
            {
                ItemStack kept = fuel.Clone();
                kept.StackSize = keep;
                target[slotIndex].Itemstack = kept;
                target[slotIndex].MarkDirty();
            }
        }

        int overflow = fuel.StackSize - keep;
        if (overflow > 0)
        {
            ItemStack extra = fuel.Clone();
            extra.StackSize = overflow;
            ReturnStack(world, player, extra, pos, dropAtBlock);
        }

        return keep;
    }

    private static void ReturnStack(
        IWorldAccessor world,
        IServerPlayer player,
        ItemStack stack,
        BlockPos pos,
        bool dropAtBlock)
    {
        if (stack.StackSize <= 0) return;

        if (!dropAtBlock && player.InventoryManager.TryGiveItemstack(stack)) return;

        world.SpawnItemEntity(
            stack,
            new Vec3d(pos.X + 0.5, pos.Y + 0.9, pos.Z + 0.5),
            new Vec3d(0, 0.08, 0));
    }

    private static bool HasBloomeryChimney(IWorldAccessor world, BlockPos pos)
    {
        Block above = world.BlockAccessor.GetBlock(pos.UpCopy());
        return above?.Code?.Path?.Contains(BloomeryChimneyCodeFragment, StringComparison.Ordinal) == true;
    }
}
