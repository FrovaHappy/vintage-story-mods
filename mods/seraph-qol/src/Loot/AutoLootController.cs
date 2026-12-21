using Modules.Utils;
using SeraphQoL.Network;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphQoL.Loot;

internal sealed class AutoLootController(ICoreClientAPI api, IClientNetworkChannel channel, ModDebug debug)
{
    private readonly AutoLootDialog _dialog = new();
    private bool _manual;

    public void Reset() => _dialog.Reset();
    public void Tick() => _dialog.Tick(api.World.ElapsedMilliseconds);

    public void Complete(AutoLootCompletedPacket packet)
    {
        if (debug.Enabled) debug.Log("AutoLoot", "client entity={0} request={1} reason={2} leftovers={3}",
            packet.EntityId, packet.RequestId, packet.Reason, packet.HasLeftovers);
        _dialog.Complete(packet.EntityId, packet.RequestId, packet.HasLeftovers);
    }

    public bool Defer(EntityBehaviorHarvestable behavior, EntityAgent actor, ItemSlot slot, Vec3d hit, bool enabled)
    {
        var player = api.World.Player;
        if (_manual || player?.Entity != actor || !behavior.IsHarvested || behavior.Inventory is not { } inventory)
            return false;
        var entity = behavior.entity;
        long id = entity.EntityId;
        if (!enabled)
        {
            _dialog.Cancel(id);
            return false;
        }
        var position = hit.Clone();
        void Release(bool sync)
        {
            if (api.World.Player != player || !inventory.HasOpened(player)) return;
            if (sync) player.InventoryManager.CloseInventoryAndSync(inventory);
            else player.InventoryManager.CloseInventory(inventory);
        }
        void Present()
        {
            if (api.World.Player?.Entity != actor || api.World.GetEntityById(id) != entity ||
                !behavior.IsHarvested || behavior.Inventory != inventory ||
                entity.Pos.XYZ.Add(position).DistanceTo(actor.Pos.XYZ.Add(actor.LocalEyePos)) > 5)
            {
                Release(true);
                return;
            }
            if (debug.Enabled) debug.Log("AutoLoot", "manual entity={0}", id);
            _manual = true;
            try
            {
                EnumHandling handling = EnumHandling.PassThrough;
                behavior.OnInteract(actor, slot, position, EnumInteractMode.Interact, ref handling);
            }
            finally { _manual = false; }
        }

        if (!_dialog.Defer(id, api.World.ElapsedMilliseconds, Present, Release)) return false;
        try
        {
            if (debug.Enabled) debug.Log("AutoLoot", "client entity={0} request={1}", id, _dialog.RequestId);
            channel.SendPacket(new AutoLootRequestPacket { EntityId = id, RequestId = _dialog.RequestId });
            return true;
        }
        catch
        {
            _dialog.Reset();
            throw;
        }
    }
}
