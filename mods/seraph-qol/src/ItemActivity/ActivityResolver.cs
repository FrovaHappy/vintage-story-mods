namespace SeraphQoL.Inventory.ItemEvents;

/// <summary>Single client-session writer. Times are monotonic game milliseconds.</summary>
public sealed class ActivityResolver(ItemActivityJournal journal)
{
    public const int PendingLimit = 512;
    public const int LifetimeMs = 1000;
    private const int NearbyWindowMs = 350;
    private const int ReplayLimit = 4096;
    private readonly List<ItemObservation> _pending = new();
    private readonly List<ItemObservation> _lateDrops = new();
    private readonly Queue<string> _recent = new();
    private readonly HashSet<string> _seen = new();
    private bool _dirty;
    public ItemActivityJournal Journal => journal;
    public PossessionTracker Possession { get; } = new();
    public int PendingCount => _pending.Count;
    public int Expired { get; private set; }
    public int Overflow { get; private set; }
    public int Duplicates { get; private set; }
    public int PeakPending { get; private set; }

    public void ClearHistory(bool endSession = false)
    {
        _pending.Clear();
        _lateDrops.Clear();
        _dirty = false;
        if (endSession)
        {
            _recent.Clear();
            _seen.Clear();
            Possession.ResetTo(new Dictionary<ItemKey, int>());
            Expired = Overflow = Duplicates = PeakPending = 0;
        }
        journal.Clear(endSession);
    }

    internal void ForgetInventory(string inventoryId)
    {
        _lateDrops.RemoveAll(x => x.Endpoint.InventoryId == inventoryId);
        _pending.RemoveAll(x => x.Endpoint.InventoryId == inventoryId);
    }

    internal void CloseContainer(long scope) =>
        _pending.RemoveAll(x => x.ContainerScope == scope && x.Endpoint.Kind == ItemEndpointKind.Container);

    private bool First(string? id)
    {
        if (string.IsNullOrEmpty(id)) return true;
        if (!_seen.Add(id))
        {
            Duplicates++;
            return false;
        }
        _recent.Enqueue(id);
        if (_recent.Count > ReplayLimit) _seen.Remove(_recent.Dequeue());
        return true;
    }

    // The player changes belong exclusively to this synchronous call. Never let
    // an earlier pickup, another open chest or a later click supply a missing leg.
    internal void ResolveBlock(string address, IReadOnlyDictionary<ItemKey, int> delta,
        IReadOnlyList<ItemObservation> changes, bool vanillaTrough = false)
    {
        // Vanilla OnInteract accepts a feed stack and increments the existing
        // stack without copying its attributes. Keep the player's original key.
        if (vanillaTrough && changes.Count == 1 && delta.Count == 1
            && changes[0] is { Endpoint.Kind: ItemEndpointKind.Hotbar,
                Direction: ItemObservationDirection.LeavingPlayer } feed
            && !delta.ContainsKey(feed.Item))
        {
            var (stored, quantity) = delta.Single();
            if (quantity > 0 && quantity == feed.Quantity && stored.ItemClass == feed.Item.ItemClass
                && stored.ItemId == feed.Item.ItemId && stored.Code == feed.Item.Code)
                delta = new Dictionary<ItemKey, int> { [feed.Item] = quantity };
        }
        foreach (var group in changes.GroupBy(x => x.Item))
        {
            if (!group.Key.IsValid) continue;
            if (!delta.TryGetValue(group.Key, out int amount) || amount == 0)
            {
                foreach (var change in group) Observe(change);
                continue;
            }
            var last = group.Last();
            if (group.Any(x => !IsPlayer(x) || x.Endpoint.OwnerId != last.Endpoint.OwnerId
                || x.Direction == ItemObservationDirection.Internal || x.Quantity <= 0)) continue;
            long loss = group.Sum(x => x.Direction == ItemObservationDirection.LeavingPlayer
                ? (long)x.Quantity : -x.Quantity);
            if (loss != amount) continue;
            var player = last with
            {
                Quantity = Math.Abs(amount),
                Direction = amount > 0 ? ItemObservationDirection.LeavingPlayer : ItemObservationDirection.EnteringPlayer,
                Endpoint = group.All(x => x.Endpoint == last.Endpoint) ? last.Endpoint
                    : new(ItemEndpointKind.PlayerInventory, null, null, last.Endpoint.OwnerId, null)
            };
            var block = player with
            {
                Endpoint = new(ItemEndpointKind.Container, address, null, null, null),
                Direction = amount > 0 ? ItemObservationDirection.EnteringPlayer : ItemObservationDirection.LeavingPlayer,
                Origin = ItemObservationOrigin.Direct,
                PossessionAfter = null
            };
            Commit(block, player, last.PossessionAfter);
        }
    }

    public void Observe(ItemObservation signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        if (signal.Quantity <= 0 || signal.Item is not { IsValid: true }
            || signal.Endpoint.Kind is ItemEndpointKind.Unknown or ItemEndpointKind.Trade
            || signal.Origin == ItemObservationOrigin.Server) return;
        if ((signal.Endpoint.Kind == ItemEndpointKind.World || IsDrop(signal)) && !First(signal.CorrelationId)) return;
        if (IsPlayer(signal) && signal.Origin == ItemObservationOrigin.Inferred)
        {
            int index = _lateDrops.FindIndex(drop => SameSlot(drop, signal));
            if (index >= 0)
            {
                var drop = _lateDrops[index];
                _lateDrops.RemoveAt(index);
                if (MatchesLoss(drop, signal)) return;
            }
        }

        if (_pending.Count >= PendingLimit)
        {
            Flush(signal.TimestampMs);
            if (_pending.Count >= PendingLimit)
            {
                _pending.RemoveAt(0);
                Overflow++;
            }
        }
        _pending.Add(signal);
        PeakPending = Math.Max(PeakPending, _pending.Count);
        _dirty = true;
    }

    public void Flush(long now)
    {
        _lateDrops.RemoveAll(x => now - x.TimestampMs > 100);
        if (_pending.Count == 0) return;
        Expired += _pending.RemoveAll(x => now - x.TimestampMs >= (x.NearbyDespawn ? NearbyWindowMs : LifetimeMs));
        if (!_dirty) return;
        _dirty = false;

        // A successful hook owns its exact slot loss. Consume only captured
        // evidence; never leave an open-ended claim against a future exit.
        foreach (var drop in _pending.Where(IsDrop).ToArray())
        {
            _pending.Remove(drop);
            var loss = _pending.LastOrDefault(x => MatchesLoss(drop, x));
            if (loss != null) _pending.Remove(loss);
            else if (drop.Endpoint.SlotId >= 0 && _lateDrops.Count < PendingLimit) _lateDrops.Add(drop);
            Commit(drop, drop with { Endpoint = new(ItemEndpointKind.World, null, null, null, null),
                Direction = ItemObservationDirection.EnteringPlayer }, loss?.PossessionAfter);
        }

        // Resolve external transfers before cancelling residual internal moves.
        foreach (var external in _pending.Where(IsExternal).OrderByDescending(x => x.Origin == ItemObservationOrigin.Mod).ToArray())
        {
            if (!_pending.Contains(external)) continue;
            var candidates = _pending.Where(x => Compatible(external, x)).ToList();
            if (external.Origin == ItemObservationOrigin.Mod)
            {
                var target = candidates.Count == 1 && candidates[0].Quantity == external.Quantity
                    ? candidates[0] : null;
                _pending.Remove(external);
                if (target != null) _pending.Remove(target);
                Commit(external, external with {
                    Direction = ItemObservationDirection.EnteringPlayer,
                    Endpoint = target?.Endpoint ?? new(ItemEndpointKind.PlayerInventory, null, null, external.Endpoint.OwnerId, null)
                }, target?.PossessionAfter);
                continue;
            }
            if (candidates.Count == 0) continue;
            var exact = candidates.FindAll(x => x.Quantity == external.Quantity);
            if (exact.Count > 0)
            {
                var match = exact.FirstOrDefault(x => x.CorrelationId != null && x.CorrelationId == external.CorrelationId);
                if (match == null && _pending.Count(x => IsExternal(x) && x.Quantity == external.Quantity
                    && Compatible(x, exact[0])) > exact.Count) continue;
                if (match == null && exact.Count > 1 && exact.Any(x => x.Endpoint != exact[0].Endpoint))
                {
                    // Identical quantities at unrelated slots cannot be assigned
                    // to a single source unless all are accounted for.
                    if (_pending.Count(x => x.Endpoint.Kind == external.Endpoint.Kind
                        && x.Quantity == external.Quantity && Compatible(x, exact[0])) != exact.Count) continue;
                }
                Consume(external, [match ?? exact[0]]);
            }
            else if (candidates.Sum(x => (long)x.Quantity) == external.Quantity)
            {
                if (_pending.Any(x => x != external && IsExternal(x) && candidates.Any(slot =>
                    Compatible(x, slot) && (x.Quantity == slot.Quantity || x.Quantity == external.Quantity)))) continue;
                Consume(external, candidates);
            }
            else if (candidates.Count == 1)
            {
                var slot = candidates[0];
                var sources = _pending.Where(x => IsExternal(x) && Compatible(x, slot)).ToList();
                if (sources.Any(x => x.Endpoint.Kind != external.Endpoint.Kind
                    || x.Endpoint.InventoryId != external.Endpoint.InventoryId)) continue;
                if (sources.Sum(x => (long)x.Quantity) != slot.Quantity) continue;
                if (sources.Any(x => x.CorrelationId == null))
                {
                    // Only the aggregate is proven when several chest slots feed one slot.
                    foreach (var source in sources) _pending.Remove(source);
                    _pending.Remove(slot);
                    Commit(external with { Quantity = slot.Quantity, Endpoint = external.Endpoint with { SlotId = null },
                        CorrelationId = null }, slot, slot.PossessionAfter);
                    continue;
                }
                _pending.Remove(slot);
                foreach (var source in sources)
                {
                    _pending.Remove(source);
                    Commit(source, slot with { Quantity = source.Quantity }, null);
                }
            }
        }

        foreach (var loss in _pending.Where(x => IsPlayer(x) && x.Direction == ItemObservationDirection.LeavingPlayer).ToArray())
        {
            var gain = _pending.Find(x => IsPlayer(x) && x.Item == loss.Item && x.Quantity == loss.Quantity
                && x.Direction == ItemObservationDirection.EnteringPlayer && x.Endpoint.OwnerId == loss.Endpoint.OwnerId
                && x.CorrelationId == loss.CorrelationId && x.ContainerScope == loss.ContainerScope);
            if (gain == null) continue;
            _pending.Remove(loss);
            _pending.Remove(gain);
        }

        // Both game modes can report OutOfRange in a pickup burst. Only
        // use residual, exact gains after stronger sources and internal moves.
        foreach (var candidate in _pending.Where(x => x.NearbyDespawn).ToArray())
        {
            var gains = _pending.Where(x => Compatible(candidate, x)
                && x.ContainerScope == candidate.ContainerScope && x.Quantity == candidate.Quantity
                && Math.Abs(x.TimestampMs - candidate.TimestampMs) < NearbyWindowMs).ToList();
            if (gains.Count == 0 || gains.Any(x => x.Endpoint != gains[0].Endpoint)) continue;
            if (_pending.Any(x => IsExternal(x) && Compatible(x, gains[0]))) continue;
            Consume(candidate, [gains[0]]);
        }
    }

    private static bool SameSlot(ItemObservation a, ItemObservation b) =>
        a.Endpoint == b.Endpoint && a.Item == b.Item;
    private static bool MatchesLoss(ItemObservation drop, ItemObservation x) =>
        x.Origin == ItemObservationOrigin.Inferred && SameSlot(drop, x)
        && x.Direction == drop.Direction && x.Quantity == drop.Quantity
        && Math.Abs(x.TimestampMs - drop.TimestampMs) <= 100;
    private static bool IsPlayer(ItemObservation x) => ItemEventReconciler.IsPossession(x.Endpoint.Kind);
    private static bool IsExternal(ItemObservation x) =>
        !x.NearbyDespawn && x.Endpoint.Kind is ItemEndpointKind.World or ItemEndpointKind.Container;
    private static bool IsDrop(ItemObservation x) => IsPlayer(x)
        && x.Direction == ItemObservationDirection.LeavingPlayer && x.Origin == ItemObservationOrigin.Direct;

    private static bool Compatible(ItemObservation external, ItemObservation slot) =>
        IsPlayer(slot) && external.Item == slot.Item && external.Direction != slot.Direction
        && slot.Direction != ItemObservationDirection.Internal
        && (external.Endpoint.Kind != ItemEndpointKind.Container || external.ContainerScope == slot.ContainerScope)
        && (external.Endpoint.OwnerId == null || external.Endpoint.OwnerId == slot.Endpoint.OwnerId)
        && (external.CorrelationId == null || slot.CorrelationId == null || external.CorrelationId == slot.CorrelationId)
        && (external.TransactionId == null || slot.TransactionId == null || external.TransactionId == slot.TransactionId);

    private void Consume(ItemObservation external, List<ItemObservation> slots)
    {
        _pending.Remove(external);
        foreach (var slot in slots) _pending.Remove(slot);
        var combined = slots[^1] with { Quantity = external.Quantity };
        if (slots.Count > 1) combined = combined with { Endpoint = combined.Endpoint with { SlotId = null } };
        Commit(external, combined, combined.PossessionAfter);
    }

    private void Commit(ItemObservation a, ItemObservation b, int? total)
    {
        var activity = a.Direction == ItemObservationDirection.LeavingPlayer
            ? ItemEventReconciler.CreatePair(a, b) : ItemEventReconciler.CreatePair(b, a);
        if (activity is { Visible: true }) journal.Append(activity, total);
    }
}
