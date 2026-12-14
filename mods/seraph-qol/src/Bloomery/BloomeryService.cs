using SeraphQoL.Network;
using SeraphQoL.Policy;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Bloomery;

/// <summary>
/// Puente entre el diálogo del bajo horno y la red. El cliente nunca lee el contenido del bloque
/// por su cuenta: pide un escaneo autoritativo y, si el horno está en preparación, abre un
/// inventario temporal sincronizado con el servidor mediante el protocolo de inventarios vanilla.
/// </summary>
public sealed class BloomeryService
{
    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLModSystem _modSystem;

    public BloomeryService(ICoreClientAPI capi, SeraphQoLModSystem modSystem)
    {
        _capi = capi;
        _modSystem = modSystem;
    }

    public BloomeryScanResultPacket? Snapshot { get; private set; }

    public BloomeryMenuInventory? Menu { get; private set; }

    public BlockPos? MenuPos { get; private set; }

    public bool IsEnabled => _modSystem.SharedState.Policy.Inventory.BloomeryCalculatorEnabled;

    public InventoryPolicy Policy => _modSystem.SharedState.Policy.Inventory;

    public bool IsBurningMenuAllowed =>
        IsEnabled && BloomeryInteractionGuard.AllowsBurningMenu(
            Policy.BloomeryAllowMenuWhileBurning,
            Policy.BloomeryAllowEarlyExtinguish);

    public void RequestScan(BlockPos pos)
    {
        if (pos == null) return;
        _modSystem.RequestBloomeryScanFromClient(pos);
    }

    public void RequestExtinguish(BlockPos? pos)
    {
        if (!IsEnabled || pos == null) return;
        _modSystem.SendBloomeryExtinguishPacket(new BloomeryExtinguishPacket { Pos = pos.Copy() });
    }

    public void ApplySnapshot(BloomeryScanResultPacket packet)
    {
        Snapshot = packet;
    }

    /// <summary>
    /// Crea el inventario local y lo abre en el gestor del jugador. El servidor ya lo registró al
    /// responder el escaneo, por lo que el paquete de apertura solo activa la sincronización normal.
    /// </summary>
    public void OpenMenu(BloomeryScanResultPacket packet)
    {
        CloseMenu(notifyServer: true);

        if (packet.Pos == null) return;

        string inventoryId = BloomeryMenuInventory.BuildInventoryId(
            packet.Pos,
            _capi.World.Player.PlayerUID);

        var menu = new BloomeryMenuInventory(inventoryId, _capi);
        menu.Configure(packet.CapacityMultiplier, packet.MixedFuelEnabled, packet.IsReadOnly);
        FillSlot(menu, BloomeryMenuInventory.OrePrimarySlotIndex, packet.OreCode, packet.OreCount);
        FillSlot(menu, BloomeryMenuInventory.OreEquivalentSlotIndex, packet.OreSecondaryCode, packet.OreSecondaryCount);
        FillSlot(menu, BloomeryMenuInventory.OreEquivalent2SlotIndex, packet.OreTertiaryCode, packet.OreTertiaryCount);
        FillSlot(menu, BloomeryMenuInventory.FuelSlotIndex, packet.FuelCode, packet.FuelCount);
        FillSlot(
            menu,
            BloomeryMenuInventory.FuelSecondarySlotIndex,
            packet.FuelSecondaryCode,
            packet.FuelSecondaryCount);

        Menu = menu;
        MenuPos = packet.Pos.Copy();

        object? openPacket = _capi.World.Player.InventoryManager.OpenInventory(menu);
        if (openPacket != null) _capi.Network.SendPacketClient(openPacket);
    }

    public void CloseMenu(bool notifyServer)
    {
        BloomeryMenuInventory? menu = Menu;
        if (menu == null) return;

        BlockPos pos = MenuPos?.Copy() ?? new BlockPos(0);
        Menu = null;
        MenuPos = null;
        Snapshot = null;

        if (notifyServer)
        {
            _modSystem.SendBloomeryClosePacket(new BloomeryClosePacket { Pos = pos });
            _capi.World.Player.InventoryManager.CloseInventoryAndSync(menu);
        }
        else
        {
            _capi.World.Player.InventoryManager.CloseInventory(menu);
        }
    }

    public void Reset()
    {
        CloseMenu(notifyServer: false);
    }

    private static void FillSlot(BloomeryMenuInventory menu, int slot, string? code, int count)
    {
        if (count <= 0 || string.IsNullOrWhiteSpace(code)) return;

        ItemStack? stack = menu.Api.World.GetItem(new AssetLocation(code)) is { } item
            ? new ItemStack(item, count)
            : menu.Api.World.GetBlock(new AssetLocation(code)) is { } block
                ? new ItemStack(block, count)
                : null;

        if (stack != null) menu[slot].Itemstack = stack;
    }
}
