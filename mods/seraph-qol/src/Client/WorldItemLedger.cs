using Modules.Utils;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace SeraphQoL.Client;

/// <summary>
/// Client-side tracker of item entities near the player. It reports ground items
/// collected by the local player as the world-side leg of a pickup observation for
/// the canonical item-event pipeline.
/// </summary>
public sealed class WorldItemLedger : IDisposable
{
    private const long PendingResolutionTimeoutMs = 2000;

    private readonly ICoreClientAPI _capi;
    private readonly double _radius;
    private readonly Dictionary<long, TrackedWorldItem> _liveItems = new();
    private readonly Dictionary<long, PendingWorldItem> _pendingItems = new();
    private readonly List<long> _stalePending = new();

    private bool _started;
    private bool _disposed;

    /// <summary>
    /// Raised when a ground item entity was collected by the local player (or very close to them).
    /// </summary>
    public event Action<ItemKey, int>? ItemPickedUp;

    public WorldItemLedger(ICoreClientAPI capi, SeraphQoLClientConfig config)
    {
        _capi = capi;
        _radius = config.ItemActivityWorldCorrelationRadius;

        // Subscribe once here, outside entity dispatch: vanilla entity triggers enumerate
        // their handler lists, so subscribing/unsubscribing from inside a spawn/load
        // callback can throw "Collection was modified".
        _capi.Event.OnEntitySpawn += OnEntitySpawn;
        _capi.Event.OnEntityLoaded += OnEntityLoaded;
        _capi.Event.OnEntityDespawn += OnEntityDespawn;
    }

    public bool IsStarted => _started;

    public void Start()
    {
        if (_started || _disposed) return;

        _started = true;
        _liveItems.Clear();
        _pendingItems.Clear();

        SeedLoadedItems();

        if (ModDebug.Enabled)
        {
            ModDebug.Log(
                "ItemActivity/World",
                $"ledger-started seeded={_liveItems.Count} radius={_radius:0.##}",
                echoToChat: false);
        }
    }

    public void Stop()
    {
        if (!_started) return;

        _started = false;
        _liveItems.Clear();
        _pendingItems.Clear();
    }

    /// <summary>
    /// Resolves item entities whose stack data was not populated yet when the
    /// spawn/load event fired.
    /// </summary>
    public void Prune(long nowMs)
    {
        if (_pendingItems.Count == 0) return;

        _stalePending.Clear();
        foreach ((long entityId, PendingWorldItem pending) in _pendingItems)
        {
            if (TryTrack(pending.Item, pending.RecordSpawn))
            {
                if (ModDebug.Enabled && nowMs - pending.QueuedMs > 100)
                {
                    ModDebug.Log(
                        "ItemActivity/World",
                        $"world-spawn-delayed id={entityId} delayMs={nowMs - pending.QueuedMs}",
                        echoToChat: false);
                }

                _stalePending.Add(entityId);
            }
            else if (nowMs - pending.QueuedMs > PendingResolutionTimeoutMs)
            {
                _stalePending.Add(entityId);
            }
        }

        foreach (long entityId in _stalePending)
        {
            _pendingItems.Remove(entityId);
        }
    }

    private void SeedLoadedItems()
    {
        foreach (Entity entity in _capi.World.LoadedEntities.Values.ToArray())
        {
            if (entity is EntityItem item)
            {
                TryTrack(item, recordSpawn: false);
            }
        }
    }

    private void OnEntitySpawn(Entity entity)
    {
        if (!_started) return;

        if (entity is EntityItem item)
        {
            QueueOrTrack(item, recordSpawn: true);
        }
    }

    private void OnEntityLoaded(Entity entity)
    {
        if (!_started) return;

        if (entity is EntityItem item)
        {
            QueueOrTrack(item, recordSpawn: false);
        }
    }

    private void OnEntityDespawn(Entity entity, EntityDespawnData reasonData)
    {
        _pendingItems.Remove(entity.EntityId, out PendingWorldItem? pending);

        if (!_started || entity is not EntityItem item)
        {
            _liveItems.Remove(entity.EntityId);
            return;
        }

        _liveItems.Remove(entity.EntityId, out TrackedWorldItem? tracked);

        if (ModDebug.Enabled)
        {
            ModDebug.Log(
                "ItemActivity/World",
                $"world-despawn id={entity.EntityId} reason={reasonData.Reason} tracked={(tracked != null ? "yes" : "no")}",
                echoToChat: false);
        }

        // The client can see a pickup as PickedUp, Removed or even Death (when the server
        // clears the stack and the entity reaps itself). Only view/load reasons are excluded;
        // the positive inventory delta is what ultimately confirms a pickup.
        if (reasonData.Reason is EnumDespawnReason.OutOfRange
            or EnumDespawnReason.Unload
            or EnumDespawnReason.Disconnect)
        {
            return;
        }

        ItemKey key = tracked?.Item
            ?? ItemIdentityResolver.ToItemKey(item.Itemstack);

        if (!key.IsValid && pending != null)
        {
            key = ItemIdentityResolver.ToItemKey(pending.Item.Itemstack);
        }

        if (!key.IsValid) return;

        var pos = entity.Pos?.XYZ;
        if (pos == null) return;

        int quantity = tracked?.Quantity
            ?? item.Itemstack?.StackSize
            ?? pending?.Item.Itemstack?.StackSize
            ?? 1;
        if (quantity <= 0) quantity = 1;

        if (ModDebug.Enabled)
        {
            ModDebug.Log(
                "ItemActivity/World",
                $"world-picked id={entity.EntityId} reason={reasonData.Reason} item={key.Code} qty={quantity} pos={pos.X:0.#},{pos.Y:0.#},{pos.Z:0.#} tick={_capi.World.ElapsedMilliseconds}",
                echoToChat: false);
        }

        if (reasonData.Reason == EnumDespawnReason.PickedUp && IsNearLocalPlayer(pos))
        {
            ItemPickedUp?.Invoke(key, quantity);
        }
    }

    private bool IsNearLocalPlayer(Vintagestory.API.MathTools.Vec3d pos)
    {
        var playerPos = _capi.World.Player?.Entity?.Pos?.XYZ;
        if (playerPos == null) return false;

        double dx = pos.X - playerPos.X;
        double dy = pos.Y - playerPos.Y;
        double dz = pos.Z - playerPos.Z;
        return dx * dx + dy * dy + dz * dz <= _radius * _radius;
    }

    private void QueueOrTrack(EntityItem item, bool recordSpawn)
    {
        if (TryTrack(item, recordSpawn)) return;

        long entityId = item.EntityId;
        if (_pendingItems.TryGetValue(entityId, out PendingWorldItem? pending))
        {
            pending.RecordSpawn |= recordSpawn;
            return;
        }

        _pendingItems[entityId] = new PendingWorldItem
        {
            Item = item,
            RecordSpawn = recordSpawn,
            QueuedMs = _capi.World.ElapsedMilliseconds
        };
    }

    private bool TryTrack(EntityItem item, bool recordSpawn)
    {
        ItemStack? stack = item.Itemstack;
        if (stack == null || stack.StackSize <= 0) return false;

        ItemKey key = ItemIdentityResolver.ToItemKey(stack);
        if (!key.IsValid) return false;

        var pos = item.Pos?.XYZ;
        if (pos == null) return false;

        long entityId = item.EntityId;

        if (_liveItems.TryGetValue(entityId, out TrackedWorldItem? existing))
        {
            existing.Quantity = stack.StackSize;
            existing.X = pos.X;
            existing.Y = pos.Y;
            existing.Z = pos.Z;
            return true;
        }

        _liveItems[entityId] = new TrackedWorldItem
        {
            Item = key,
            Quantity = stack.StackSize,
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z
        };

        if (recordSpawn && ModDebug.Enabled)
        {
            ModDebug.Log(
                "ItemActivity/World",
                $"world-spawn id={entityId} item={key.Code} qty={stack.StackSize} pos={pos.X:0.#},{pos.Y:0.#},{pos.Z:0.#} tick={_capi.World.ElapsedMilliseconds}",
                echoToChat: false);
        }

        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        Stop();
        _capi.Event.OnEntitySpawn -= OnEntitySpawn;
        _capi.Event.OnEntityLoaded -= OnEntityLoaded;
        _capi.Event.OnEntityDespawn -= OnEntityDespawn;
    }

    private sealed class TrackedWorldItem
    {
        public ItemKey Item = null!;
        public int Quantity;
        public double X;
        public double Y;
        public double Z;
    }

    private sealed class PendingWorldItem
    {
        public EntityItem Item = null!;
        public bool RecordSpawn;
        public long QueuedMs;
    }
}
