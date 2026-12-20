using Modules.Utils;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;

namespace SeraphQoL.Client;

/// <summary>
/// World evidence only. A nearby despawn alone never confirms a local pickup.
/// </summary>
public sealed class WorldObserver : IDisposable
{
    private const long PendingResolutionTimeoutMs = 2000;

    private readonly ICoreClientAPI _capi;
    private double _radius;
    internal void SetRadius(double radius) => _radius = radius;
    private readonly Dictionary<long, TrackedWorldItem> _liveItems = new();
    private readonly Dictionary<long, PendingWorldItem> _pendingItems = new();
    private readonly List<long> _stalePending = new();

    private bool _started;
    private bool _disposed;

    /// <summary>
    /// Despawn evidence only. The last argument marks a weaker proximity candidate.
    /// </summary>
    public event Action<long, ItemKey, int, bool>? ItemPickedUp;

    internal static bool IsNearbyCandidate(bool tracked, EnumDespawnReason reason) =>
        tracked && reason == EnumDespawnReason.OutOfRange;

    internal static bool CompetingPlayer(double distanceSquared, double radius, bool nearby)
    {
        double exclusion = nearby ? Math.Max(4, radius) : radius;
        return distanceSquared <= exclusion * exclusion;
    }

    private readonly ModDebug _diagnostics;

    public WorldObserver(ICoreClientAPI capi, SeraphQoLClientConfig config, ModDebug diagnostics)
    {
        _diagnostics = diagnostics;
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

        if (_diagnostics.Enabled)
        {
            _diagnostics.Log(
                "ItemActivity/World",
                $"ledger-started seeded={_liveItems.Count} radius={_radius:0.##}");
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
                if (_diagnostics.Enabled && nowMs - pending.QueuedMs > 100)
                {
                    _diagnostics.Log(
                        "ItemActivity/World",
                        $"world-spawn-delayed id={entityId} delayMs={nowMs - pending.QueuedMs}");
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

        if (_diagnostics.Enabled)
        {
            _diagnostics.Log(
                "ItemActivity/World",
                $"world-despawn id={entity.EntityId} reason={reasonData.Reason} tracked={(tracked != null ? "yes" : "no")}");
        }

        bool nearby = IsNearbyCandidate(tracked != null, reasonData.Reason);
        if (!nearby && reasonData.Reason != EnumDespawnReason.PickedUp) return;

        ItemKey key = tracked?.Item
            ?? ItemIdentityResolver.ToItemKey(item.Itemstack);

        if (!key.IsValid && pending != null)
        {
            key = ItemIdentityResolver.ToItemKey(pending.Item.Itemstack);
        }

        if (!key.IsValid) return;

        var pos = entity.Pos?.XYZ;
        if (pos == null) return;

        int quantity = item.Itemstack is { StackSize: > 0 } stack ? stack.StackSize : tracked?.Quantity ?? 0;
        if (quantity <= 0) return;

        if (!IsNearLocalPlayer(pos, nearby ? Math.Min(4, _radius) : _radius)) return;
        foreach (var other in _capi.World.AllOnlinePlayers)
        {
            if (other.PlayerUID == _capi.World.Player.PlayerUID || other.Entity?.Pos?.XYZ is not { } p) continue;
            double dx = pos.X - p.X, dy = pos.Y - p.Y, dz = pos.Z - p.Z;
            if (CompetingPlayer(dx * dx + dy * dy + dz * dz, _radius, nearby)) return;
        }
        if (_diagnostics.Enabled)
        {
            _diagnostics.Log(
                "ItemActivity/World",
                $"world-{(nearby ? "candidate" : "picked")} id={entity.EntityId} reason={reasonData.Reason} item={key.Code} qty={quantity} pos={pos.X:0.#},{pos.Y:0.#},{pos.Z:0.#} tick={_capi.World.ElapsedMilliseconds}");
        }

        ItemPickedUp?.Invoke(entity.EntityId, key, quantity, nearby);
    }

    private bool IsNearLocalPlayer(Vintagestory.API.MathTools.Vec3d pos, double radius)
    {
        var playerPos = _capi.World.Player?.Entity?.Pos?.XYZ;
        if (playerPos == null) return false;

        double dx = pos.X - playerPos.X;
        double dy = pos.Y - playerPos.Y;
        double dz = pos.Z - playerPos.Z;
        return dx * dx + dy * dy + dz * dz <= radius * radius;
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

        if (_pendingItems.Count >= ActivityResolver.PendingLimit) return;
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

        if (recordSpawn && _diagnostics.Enabled)
        {
            _diagnostics.Log(
                "ItemActivity/World",
                $"world-spawn id={entityId} item={key.Code} qty={stack.StackSize} pos={pos.X:0.#},{pos.Y:0.#},{pos.Z:0.#} tick={_capi.World.ElapsedMilliseconds}");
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
