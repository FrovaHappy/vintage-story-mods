using System.Reflection;
using HarmonyLib;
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
/// Menú autoritativo del bajo horno. Mientras el menú está abierto el contenido vive en un
/// inventario temporal sincronizado con el protocolo vanilla; al cerrar se vuelca al bloque con
/// las mismas reglas de tipo y capacidad que aplica el propio bajo horno.
/// </summary>
public sealed partial class ServerInventoryExecutor
{
    private const int BloomeryFuelSlotIndex = 0;
    private const int BloomeryOreSlotIndex = 1;
    private const int BloomeryOutputSlotIndex = 2;
    private const string BloomeryChimneyCodeFragment = "bloomerychimney";

    private static readonly Lazy<FieldInfo?> BloomeryInventoryField = new(
        () => AccessTools.Field(typeof(BlockEntityBloomery), "bloomeryInv"));

    private readonly Dictionary<string, BloomeryMenuSession> _bloomerySessions = new(StringComparer.Ordinal);

    private sealed record BloomeryMenuSession(BlockPos Pos, IServerPlayer Player, BloomeryMenuInventory Inventory);

    public BloomeryScanResultPacket HandleBloomeryScan(
        IServerPlayer player,
        RequestBloomeryScanPacket packet,
        InventoryPolicy policy)
    {
        var result = new BloomeryScanResultPacket
        {
            Pos = packet.Pos?.Copy() ?? new BlockPos(0),
            FeatureEnabled = policy.BloomeryCalculatorEnabled,
            CapacityMultiplier = BloomeryInteractionGuard.ClampMultiplier(policy.BloomeryCapacityMultiplier)
        };

        IWorldAccessor? world = player.Entity?.World;
        if (world == null || packet.Pos == null)
        {
            result.MessageKey = "bloomery-error-block-missing";
            return result;
        }

        BlockEntityBloomery? bloomery = world.BlockAccessor.GetBlockEntity(packet.Pos) as BlockEntityBloomery;
        InventoryGeneric? inventory = bloomery != null ? GetBloomeryInventory(bloomery) : null;
        bool hasOutput = inventory?[BloomeryOutputSlotIndex].Itemstack is { StackSize: > 0 };

        var state = new BloomeryOpenState(
            policy.BloomeryCalculatorEnabled,
            bloomery != null,
            inventory != null,
            bloomery != null ? DistanceToBlockCenter(player, bloomery.Pos) : -1,
            bloomery?.IsBurning ?? false,
            hasOutput);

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

            var menu = new BloomeryMenuInventory(inventoryId, world.Api);
            menu.Configure(policy.BloomeryCapacityMultiplier);
            MoveBloomeryContentsIntoMenu(bloomery, inventory, menu);

            player.InventoryManager.Inventories[inventoryId] = menu;
            player.InventoryManager.OpenInventory(menu);
            session = new BloomeryMenuSession(packet.Pos.Copy(), player, menu);
            _bloomerySessions[inventoryId] = session;
        }

        result.Valid = true;
        FillBloomerySnapshot(world, bloomery, session.Inventory, result);
        return result;
    }

    public void HandleBloomeryClose(IServerPlayer player, BloomeryClosePacket packet, InventoryPolicy policy)
    {
        if (packet.Pos == null) return;

        string inventoryId = BloomeryMenuInventory.BuildInventoryId(packet.Pos, player.PlayerUID);
        if (!_bloomerySessions.Remove(inventoryId, out BloomeryMenuSession? session)) return;

        player.InventoryManager.CloseInventory(session.Inventory);

        IWorldAccessor? world = player.Entity?.World;
        if (world != null) DrainMenuIntoWorld(world, player, session, dropAtBlock: false);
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
            if (world != null) DrainMenuIntoWorld(world, player, session, dropAtBlock: true);
        }
    }

    /// <summary>
    /// Antes de guardar el mundo devuelve el contenido de todos los menús abiertos al bloque,
    /// para que nunca se pierda si el servidor se cae con un diálogo abierto.
    /// </summary>
    public List<(IServerPlayer Player, BlockPos Pos)> HandleBloomerySaveAll()
    {
        var affected = new List<(IServerPlayer, BlockPos)>();

        foreach ((string inventoryId, BloomeryMenuSession session) in _bloomerySessions.ToList())
        {
            _bloomerySessions.Remove(inventoryId);

            IServerPlayer player = session.Player;
            player.InventoryManager.CloseInventory(session.Inventory);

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

    private void MoveBloomeryContentsIntoMenu(
        BlockEntityBloomery bloomery,
        InventoryGeneric inventory,
        BloomeryMenuInventory menu)
    {
        ItemSlot oreSlot = inventory[BloomeryOreSlotIndex];
        ItemSlot fuelSlot = inventory[BloomeryFuelSlotIndex];

        if (oreSlot.Itemstack != null)
        {
            menu[BloomeryMenuInventory.OrePrimarySlotIndex].Itemstack = oreSlot.Itemstack;
            oreSlot.Itemstack = null;
            oreSlot.MarkDirty();
        }

        if (fuelSlot.Itemstack != null)
        {
            menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack = fuelSlot.Itemstack;
            fuelSlot.Itemstack = null;
            fuelSlot.MarkDirty();
        }

        bloomery.MarkDirty(true);
    }

    private void FillBloomerySnapshot(
        IWorldAccessor world,
        BlockEntityBloomery bloomery,
        BloomeryMenuInventory menu,
        BloomeryScanResultPacket result)
    {
        ItemStack? fuel = menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack;
        ItemStack? output = GetBloomeryInventory(bloomery)?[BloomeryOutputSlotIndex].Itemstack;

        result.IsBurning = bloomery.IsBurning;
        result.HasOutput = output is { StackSize: > 0 };
        result.OreCount = menu.TotalOreCount;
        result.OreCode = menu.CanonicalOre?.Code ?? string.Empty;
        result.FuelCount = fuel?.StackSize ?? 0;
        result.FuelCode = fuel?.Collectible?.Code?.ToString() ?? string.Empty;
        result.EffectiveRatio = menu.EffectiveRatio;
        result.HasChimney = HasBloomeryChimney(world, bloomery.Pos);
    }

    /// <summary>
    /// Vuelca el inventario del menú al bloque. Si el bloque desapareció (o sus casillas ya no
    /// están libres) los ítems vuelven al jugador, nunca se pierden.
    /// </summary>
    private void DrainMenuIntoWorld(
        IWorldAccessor world,
        IServerPlayer player,
        BloomeryMenuSession session,
        bool dropAtBlock)
    {
        BloomeryMenuInventory menu = session.Inventory;
        int effectiveRatio = menu.EffectiveRatio;
        int capacityMultiplier = menu.CapacityMultiplier;
        ItemStack? oreA = menu[BloomeryMenuInventory.OrePrimarySlotIndex].Itemstack;
        ItemStack? oreB = menu[BloomeryMenuInventory.OreEquivalentSlotIndex].Itemstack;
        ItemStack? fuel = menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack;
        int oreTotal = (oreA?.StackSize ?? 0) + (oreB?.StackSize ?? 0);

        menu[BloomeryMenuInventory.OrePrimarySlotIndex].Itemstack = null;
        menu[BloomeryMenuInventory.OreEquivalentSlotIndex].Itemstack = null;
        menu[BloomeryMenuInventory.FuelSlotIndex].Itemstack = null;

        BlockEntityBloomery? bloomery = world.BlockAccessor.GetBlockEntity(session.Pos) as BlockEntityBloomery;
        InventoryGeneric? target = bloomery != null ? GetBloomeryInventory(bloomery) : null;

        bool targetAvailable = bloomery != null
            && target != null
            && target[BloomeryOreSlotIndex].Empty
            && target[BloomeryFuelSlotIndex].Empty
            && target[BloomeryOutputSlotIndex].Empty;

        if (!targetAvailable)
        {
            if (oreA != null) ReturnStack(world, player, oreA, session.Pos, dropAtBlock);
            if (oreB != null) ReturnStack(world, player, oreB, session.Pos, dropAtBlock);
            if (fuel != null) ReturnStack(world, player, fuel, session.Pos, dropAtBlock);

            bloomery?.MarkDirty(true);
            return;
        }

        int oreKeep = 0;
        if (oreTotal > 0)
        {
            ItemStack basis = (oreA ?? oreB)!;
            int capacity = BloomeryCalculatorLogic.OreCapacity(effectiveRatio, capacityMultiplier);
            oreKeep = Math.Min(oreTotal, capacity);

            if (oreKeep > 0)
            {
                ItemStack kept = basis.Clone();
                kept.StackSize = oreKeep;
                target![BloomeryOreSlotIndex].Itemstack = kept;
                target[BloomeryOreSlotIndex].MarkDirty();
            }

            int overflow = oreTotal - oreKeep;
            if (overflow > 0)
            {
                ItemStack extra = basis.Clone();
                extra.StackSize = overflow;
                ReturnStack(world, player, extra, session.Pos, dropAtBlock);
            }
        }

        if (fuel != null)
        {
            int fuelCapacity = BloomeryCalculatorLogic.FuelCapacity(capacityMultiplier);
            int keep = Math.Min(fuel.StackSize, fuelCapacity);

            if (keep > 0)
            {
                ItemStack kept = fuel.Clone();
                kept.StackSize = keep;
                target![BloomeryFuelSlotIndex].Itemstack = kept;
                target[BloomeryFuelSlotIndex].MarkDirty();
            }

            int overflow = fuel.StackSize - keep;
            if (overflow > 0)
            {
                ItemStack extra = fuel.Clone();
                extra.StackSize = overflow;
                ReturnStack(world, player, extra, session.Pos, dropAtBlock);
            }
        }

        bloomery!.MarkDirty(true);
        player.InventoryManager.BroadcastHotbarSlot();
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

    private static InventoryGeneric? GetBloomeryInventory(BlockEntityBloomery bloomery)
    {
        return BloomeryInventoryField.Value?.GetValue(bloomery) as InventoryGeneric;
    }
}
