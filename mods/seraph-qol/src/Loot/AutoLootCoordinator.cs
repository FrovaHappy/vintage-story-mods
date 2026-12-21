using Modules.Utils;
using SeraphQoL.Network;
using SeraphQoL.Policy;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphQoL.Loot;

internal sealed class AutoLootCoordinator(ICoreServerAPI api, ServerAutoLootService service,
    Func<AutoLootPolicy> policy, Action<IServerPlayer, AutoLootCompletedPacket> reply, ModDebug debug)
{
    private readonly Dictionary<string, AutoLootGate> _gates = new();

    public void Disconnect(IServerPlayer player) => _gates.Remove(player.PlayerUID);

    public void Opened(IServerPlayer player, EntityBehaviorHarvestable behavior)
    {
        if (policy().Enabled) Observe(player, behavior.entity.EntityId, 0);
    }

    public void Request(IServerPlayer player, AutoLootRequestPacket request)
    {
        if (request.RequestId <= 0 || request.EntityId <= 0) return;
        if (!policy().Enabled)
        {
            Send(player, request.EntityId, request.RequestId, new() { Reason = AutoLootReason.Disabled }, true);
            return;
        }
        Observe(player, request.EntityId, request.RequestId);
    }

    private void Observe(IServerPlayer player, long entityId, long request)
    {
        if (!_gates.TryGetValue(player.PlayerUID, out var gate))
            _gates[player.PlayerUID] = gate = new();
        long id = gate.Observe(entityId, request, api.World.ElapsedMilliseconds);
        if (debug.Enabled) debug.Log("AutoLoot", "server actor={0} entity={1} event={2} request={3} matched={4}",
            player.Entity?.EntityId ?? 0, entityId, request == 0 ? "open" : "request", request, id);
        if (id == 0)
        {
            if (request > 0) api.Event.RegisterCallback(_ =>
            {
                if (_gates.GetValueOrDefault(player.PlayerUID) == gate && gate.Expire(request))
                    Send(player, entityId, request, new() { Reason = AutoLootReason.NotOpened }, true);
            }, AutoLootGate.WindowMs);
            return;
        }

        var attempt = new AutoLootAttempt();
        bool leftovers = true;
        try
        {
            var behavior = api.World.GetEntityById(entityId)?.GetBehavior<EntityBehaviorHarvestable>();
            if (behavior == null || !behavior.IsHarvested) attempt.Reason = AutoLootReason.NotHarvested;
            else if (behavior.Inventory is not { } inventory || !inventory.HasOpened(player))
                attempt.Reason = AutoLootReason.NotOpened;
            else if (player.Entity is not { Alive: true } actor ||
                     !InReach(actor.Pos, actor.LocalEyePos, behavior.entity.Pos,
                         behavior.entity.SelectionBox ?? behavior.entity.CollisionBox, player.WorldData.PickingRange))
                attempt.Reason = AutoLootReason.OutOfRange;
            else
            {
                service.TryLoot(player, behavior, policy(), attempt);
                leftovers = !inventory.Empty;
                if (!leftovers) player.InventoryManager.CloseInventory(inventory);
            }
        }
        catch (Exception ex)
        {
            attempt.Reason = AutoLootReason.Failed;
            api.Logger.Warning("[SeraphQoL] AutoLoot failed entity={0}: {1}", entityId, ex.Message);
        }
        Send(player, entityId, id, attempt, leftovers);
    }

    // Vintage Story 1.22.0 exposes picking range but lacks IPlayer.IsInInteractionRangeOf.
    internal static bool InReach(EntityPos actor, Vec3d eye, EntityPos target, Cuboidf? box, double range)
    {
        if (actor.Dimension != target.Dimension || box == null) return false;
        return box.ShortestDistanceFrom(
            (float)(actor.X - target.X + eye.X),
            (float)(actor.Y - target.Y + eye.Y),
            (float)(actor.Z - target.Z + eye.Z)) <= range;
    }

    private void Send(IServerPlayer player, long entityId, long id, AutoLootAttempt attempt, bool leftovers)
    {
        if (debug.Enabled) debug.Log("AutoLoot", "server entity={0} request={1} reason={2} moved={3} leftovers={4}",
            entityId, id, attempt.Reason, attempt.Looted.Sum(s => s.Quantity), leftovers);
        var packet = new AutoLootCompletedPacket
        {
            OperationId = Guid.NewGuid().ToString("N"),
            EntityId = entityId, RequestId = id, Reason = attempt.Reason, HasLeftovers = leftovers,
            Items = attempt.Looted.Select(stack => new AutoLootedItemPacket
            {
                ItemId = stack.Item.ItemId, ItemClass = stack.Item.ItemClass, Code = stack.Item.Code,
                Quantity = stack.Quantity, AttributesBase64 = stack.Item.AttributesBase64
            }).ToList()
        };
        try { reply(player, packet); }
        catch (Exception ex)
        {
            api.Logger.Warning("[SeraphQoL] AutoLoot reply failed entity={0}: {1}", entityId, ex.Message);
        }
    }
}
