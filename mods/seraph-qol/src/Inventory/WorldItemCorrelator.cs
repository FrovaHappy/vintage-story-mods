namespace SeraphQoL.Inventory;

/// <summary>
/// Kind of world item observation used to corroborate a possession delta.
/// </summary>
public enum WorldItemObservationType
{
    /// <summary>An item entity appeared in the world (a drop).</summary>
    Spawned,

    /// <summary>An item entity was collected by a player (a pickup).</summary>
    PickedUp
}

/// <summary>
/// Immutable observation of an item entity appearing or being collected near the player.
/// </summary>
public readonly record struct WorldItemObservation(
    long EntityId,
    ItemIdentity Item,
    int Quantity,
    double X,
    double Y,
    double Z,
    long TimestampMs,
    WorldItemObservationType Type);

/// <summary>
/// Pure correlation logic between inventory possession deltas and world item entities.
/// A delta is only accepted when a compatible entity appeared (drop) or was collected
/// (pickup) close to the player within the configured time window.
/// </summary>
public sealed class WorldItemCorrelator
{
    private sealed class PendingObservation
    {
        public long EntityId;
        public ItemIdentity Item;
        public int RemainingQuantity;
        public double X;
        public double Y;
        public double Z;
        public long TimestampMs;
        public WorldItemObservationType Type;
    }

    private readonly List<PendingObservation> _pending = new();
    private readonly int _windowMs;
    private readonly double _radius;
    private readonly double _radiusSquared;

    public WorldItemCorrelator(int windowMs, double radius)
    {
        _windowMs = Math.Max(1, windowMs);
        _radius = Math.Max(0.0, radius);
        _radiusSquared = _radius * _radius;
    }

    public int PendingCount => _pending.Count;

    public int WindowMs => _windowMs;

    public double Radius => _radius;

    public void Observe(in WorldItemObservation observation)
    {
        if (observation.Quantity <= 0 || !observation.Item.IsValid) return;

        _pending.Add(new PendingObservation
        {
            EntityId = observation.EntityId,
            Item = observation.Item,
            RemainingQuantity = observation.Quantity,
            X = observation.X,
            Y = observation.Y,
            Z = observation.Z,
            TimestampMs = observation.TimestampMs,
            Type = observation.Type
        });
    }

    public void Prune(long nowMs)
    {
        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            if (nowMs - _pending[i].TimestampMs > _windowMs)
            {
                _pending.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Corroborates a possession delta with at least one compatible world observation.
    /// Possession deltas are aggregated by the monitor (e.g. five separate drops may arrive as
    /// a single -5 delta), so requiring an exact quantity match would discard real events.
    /// The correlator consumes up to the requested quantity, which prevents one observation from
    /// being reused while still accepting partial world coverage.
    /// </summary>
    public bool TryConsume(
        ItemIdentity item,
        int quantity,
        double x,
        double y,
        double z,
        long nowMs,
        WorldItemObservationType type)
    {
        if (quantity <= 0 || !item.IsValid) return false;

        Prune(nowMs);

        int available = 0;
        for (int i = 0; i < _pending.Count; i++)
        {
            PendingObservation observation = _pending[i];
            if (IsMatch(observation, item, x, y, z, nowMs, type))
            {
                available += observation.RemainingQuantity;
            }
        }

        if (available <= 0) return false;

        int remaining = Math.Min(quantity, available);
        for (int i = 0; i < _pending.Count && remaining > 0; i++)
        {
            PendingObservation observation = _pending[i];
            if (!IsMatch(observation, item, x, y, z, nowMs, type)) continue;

            int taken = Math.Min(observation.RemainingQuantity, remaining);
            observation.RemainingQuantity -= taken;
            remaining -= taken;
        }

        _pending.RemoveAll(static observation => observation.RemainingQuantity <= 0);
        return true;
    }

    /// <summary>
    /// Returns how much matching world quantity is currently available without consuming it.
    /// Used for diagnostics when a delta is suppressed.
    /// </summary>
    public int CountAvailable(
        ItemIdentity item,
        double x,
        double y,
        double z,
        long nowMs,
        WorldItemObservationType type)
    {
        if (!item.IsValid) return 0;

        Prune(nowMs);
        int available = 0;

        for (int i = 0; i < _pending.Count; i++)
        {
            PendingObservation observation = _pending[i];
            if (IsMatch(observation, item, x, y, z, nowMs, type))
            {
                available += observation.RemainingQuantity;
            }
        }

        return available;
    }

    public void Clear() => _pending.Clear();

    private bool IsMatch(
        PendingObservation observation,
        ItemIdentity item,
        double x,
        double y,
        double z,
        long nowMs,
        WorldItemObservationType type)
    {
        if (observation.Type != type) return false;
        if (!IsSameItem(observation.Item, item)) return false;
        if (nowMs - observation.TimestampMs > _windowMs) return false;

        double dx = observation.X - x;
        double dy = observation.Y - y;
        double dz = observation.Z - z;
        return dx * dx + dy * dy + dz * dz <= _radiusSquared;
    }

    private static bool IsSameItem(ItemIdentity left, ItemIdentity right)
    {
        return left.ItemId == right.ItemId &&
               string.Equals(left.ItemClass, right.ItemClass, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(left.Code, right.Code, StringComparison.OrdinalIgnoreCase);
    }
}
