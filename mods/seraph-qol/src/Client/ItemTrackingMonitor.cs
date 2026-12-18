using System.Globalization;
using Modules.Utils;
using Modules.Utils.Inventory;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphQoL.Client;

/// <summary>
/// Bridges game inventories into the canonical item-event pipeline. Per-inventory
/// snapshots are diffed into observation legs; world despawns, direct drops and mod
/// pickups enqueue their legs directly. Pairing and event creation stay in
/// <see cref="ItemTrackingSystem"/>; this class only observes.
/// </summary>
public sealed class ItemTrackingMonitor : IDisposable
{
    private const int InventoryCheckIntervalMs = 200;

    internal static readonly ItemEndpoint WorldEndpoint = new(ItemEndpointKind.World, "world", null, null, null);

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLClientConfig _config;
    private readonly ItemTrackingSystem _tracking;
    private readonly WorldItemLedger _worldLedger;

    private readonly Dictionary<IInventory, Action<int>> _subscriptions = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IInventory, int> _inventorySlotCounts = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IInventory, List<ObservedSlot>> _snapshots = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IInventory, HashSet<int>> _pendingSlots = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IInventory> _currentInventories = new(ReferenceEqualityComparer.Instance);
    private readonly List<IInventory> _removedSubscriptions = new();
    private readonly List<IInventory> _staleSlotCounts = new();
    private readonly Dictionary<ItemKey, string> _displayNameCache = new();

    private IInventory? _containerInventory;
    private Action<int>? _containerHandler;

    private bool _active;
    private bool _initialized;
    private bool _inventorySetChanged;
    private long _lastInventoryCheckMs;

    public ItemTrackingMonitor(
        ICoreClientAPI capi,
        SeraphQoLClientConfig config,
        ItemTrackingSystem tracking,
        ModDebug diagnostics)
    {
        _capi = capi ?? throw new ArgumentNullException(nameof(capi));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _tracking = tracking ?? throw new ArgumentNullException(nameof(tracking));
        _worldLedger = new WorldItemLedger(capi, config, diagnostics);
    }

    public void Initialize()
    {
        if (!_config.ItemActivityNotifierEnabled || _active) return;

        _active = true;
        _worldLedger.ItemPickedUp += OnWorldItemPickedUp;
        _worldLedger.Start();
    }

    public void Reset()
    {
        _active = false;
        _worldLedger.ItemPickedUp -= OnWorldItemPickedUp;
        _worldLedger.Stop();
        UnsubscribeAll();
        _snapshots.Clear();
        _pendingSlots.Clear();
        _containerInventory = null;
        _containerHandler = null;
        _displayNameCache.Clear();
        _initialized = false;
        _inventorySetChanged = false;
        _lastInventoryCheckMs = 0;
    }

    // Observer pattern: game events only mark/enqueue; changed slots are read
    // at Tick drain time, when synchronized client state has settled, and a
    // poll runs only while unpaired legs are pending (or on world despawn).
    // Reconciliation happens in a single flush at the end of Tick, so legs
    // produced by different subsystems during the same frame share one batch.
    // Tick never scans inventories while idle.
    public void Tick()
    {
        if (!_active || !_config.ItemActivityNotifierEnabled) return;

        long nowMs = _capi.World?.ElapsedMilliseconds ?? 0;
        if (!EnsureReadyAndSubscribed(nowMs)) return;

        _worldLedger.Prune(nowMs);

        IClientPlayer? player = _capi.World?.Player;
        if (player == null) return;

        if (_inventorySetChanged)
        {
            SeedAll(player);
            _inventorySetChanged = false;
        }

        UpdateOpenContainerSubscription(player);

        DrainPendingSlots(player, nowMs);
        if (_tracking.PendingCount > 0)
        {
            PollTrackedInventories(player, nowMs);
        }

        // Single reconciliation per frame (see class comment above).
        if (_tracking.PendingCount > 0)
        {
            _tracking.Flush(CurrentTotals());
        }

        _tracking.PruneExpired(nowMs, _config.ItemActivityDisplayDurationMs);
    }

    /// <summary>Current possession totals across all tracked inventory snapshots.</summary>
    public IReadOnlyDictionary<ItemKey, int> CurrentTotals() =>
        ItemObservationSources.ComputeTotals(_snapshots.Values.SelectMany(slots => slots));

    /// <summary>Enqueues the authoritative single-leg drop from the drop hook.</summary>
    public void RecordDirectDrop(ItemKey item, int quantity, ItemEndpoint source)
    {
        if (!_config.ItemActivityNotifierEnabled || quantity <= 0 || item is not { IsValid: true }) return;

        _tracking.Enqueue(new ItemObservation(
            NowMs(), item, quantity, source,
            ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct, null, null));
    }

    /// <summary>Enqueues a complete mod pickup pair (world leg plus possession leg).</summary>
    public void RecordModPickup(ItemKey item, int quantity)
    {
        if (!_config.ItemActivityNotifierEnabled || quantity <= 0 || item is not { IsValid: true }) return;

        long nowMs = NowMs();
        string correlationId = Guid.NewGuid().ToString("N");
        IClientPlayer? player = _capi.World?.Player;
        var possessionEndpoint = new ItemEndpoint(
            ItemEndpointKind.PlayerInventory, "player-inventory", null, player?.PlayerUID, null);

        _tracking.Enqueue(new ItemObservation(
            nowMs, item, quantity, WorldEndpoint,
            ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Mod, correlationId, null));
        _tracking.Enqueue(new ItemObservation(
            nowMs, item, quantity, possessionEndpoint,
            ItemObservationDirection.EnteringPlayer, ItemObservationOrigin.Mod, correlationId, null));
    }

    /// <summary>Resolves (and caches) the display name for an item key.</summary>
    public string ResolveDisplayName(ItemKey item)
    {
        if (_displayNameCache.TryGetValue(item, out string? cached)) return cached;

        ItemIdentity identity = ItemIdentityResolver.ToItemIdentity(item);
        string name = ItemStackResolver.ResolveDisplayName(
            _capi.World, identity.ItemClass, identity.ItemId, identity.Code, identity.Code, identity.AttributesBase64);
        if (string.IsNullOrWhiteSpace(name))
        {
            name = !string.IsNullOrWhiteSpace(identity.Code) ? identity.Code : identity.ItemId.ToString(CultureInfo.InvariantCulture);
        }

        _displayNameCache[item] = name;
        return name;
    }

    public void Dispose()
    {
        _worldLedger.Dispose();
        UnsubscribeAll();
    }

    /// <summary>Maps an inventory class name to its canonical endpoint kind.</summary>
    internal static ItemEndpointKind KindForClassName(string? className)
    {
        if (string.Equals(className, GlobalConstants.hotBarInvClassName, StringComparison.OrdinalIgnoreCase))
        {
            return ItemEndpointKind.Hotbar;
        }

        if (string.Equals(className, GlobalConstants.backpackInvClassName, StringComparison.OrdinalIgnoreCase))
        {
            return ItemEndpointKind.Backpack;
        }

        if (string.Equals(className, GlobalConstants.characterInvClassName, StringComparison.OrdinalIgnoreCase))
        {
            return ItemEndpointKind.Character;
        }

        if (string.Equals(className, GlobalConstants.craftingInvClassName, StringComparison.OrdinalIgnoreCase))
        {
            return ItemEndpointKind.Crafting;
        }

        return ItemEndpointKind.PlayerInventory;
    }

    /// <summary>Builds the possession endpoint for a slot, used by the drop hook patch.</summary>
    internal static ItemEndpoint EndpointFor(string? className, string? inventoryId, int? slotId, string? ownerId) =>
        new(KindForClassName(className), inventoryId, slotId, ownerId, null);

    private long NowMs() => _capi.World?.ElapsedMilliseconds ?? 0;

    private bool EnsureReadyAndSubscribed(long nowMs)
    {
        if (!_capi.PlayerReadyFired) return false;

        IClientPlayer? player = _capi.World?.Player;
        if (player == null) return false;

        if (!_initialized)
        {
            RefreshSubscriptions(player);
            SeedAll(player);
            _initialized = true;
            _lastInventoryCheckMs = nowMs;
            return true;
        }

        if (nowMs - _lastInventoryCheckMs >= InventoryCheckIntervalMs)
        {
            _lastInventoryCheckMs = nowMs;
            if (RefreshSubscriptions(player))
            {
                _inventorySetChanged = true;
            }
        }

        return true;
    }

    private void SeedAll(IClientPlayer player)
    {
        _snapshots.Clear();
        _pendingSlots.Clear();

        if (_containerInventory != null && _containerHandler != null)
        {
            _containerInventory.SlotModified -= _containerHandler;
        }

        _containerInventory = null;
        _containerHandler = null;

        var allSlots = new List<ObservedSlot>();
        foreach (IInventory inventory in _subscriptions.Keys)
        {
            List<ObservedSlot> snapshot = SnapshotInventory(inventory, player);
            _snapshots[inventory] = snapshot;
            allSlots.AddRange(snapshot);
        }

        _tracking.ResyncBaseline(ItemObservationSources.ComputeTotals(allSlots));
    }

    private void UpdateOpenContainerSubscription(IClientPlayer player)
    {
        IInventory? openContainer = GetOpenExternalContainerInventory(player);
        if (ReferenceEquals(openContainer, _containerInventory)) return;

        if (_containerInventory != null)
        {
            if (_containerHandler != null)
            {
                _containerInventory.SlotModified -= _containerHandler;
            }

            _snapshots.Remove(_containerInventory);
            _pendingSlots.Remove(_containerInventory);
        }

        _containerInventory = openContainer;
        _containerHandler = null;

        if (openContainer == null) return;

        IInventory captured = openContainer;
        Action<int> handler = slotId => OnSlotModified(captured, slotId);
        openContainer.SlotModified += handler;
        _containerHandler = handler;

        // Freshly opened: seed silently; opening a GUI is not a transfer.
        _snapshots[openContainer] = SnapshotInventory(openContainer, player);
    }

    private bool EnqueueDiff(IReadOnlyList<ObservedSlot> previous, IReadOnlyList<ObservedSlot> current, long nowMs)
    {
        bool any = false;
        foreach (ItemObservation observation in ItemObservationSources.Diff(previous, current, nowMs))
        {
            _tracking.Enqueue(observation);
            any = true;
        }

        return any;
    }

    private bool DrainPendingSlots(IClientPlayer player, long nowMs)
    {
        if (_pendingSlots.Count == 0) return false;

        var pending = new List<(IInventory Inventory, int SlotId)>();
        foreach ((IInventory inventory, HashSet<int> slotIds) in _pendingSlots)
        {
            foreach (int slotId in slotIds)
            {
                pending.Add((inventory, slotId));
            }
        }

        _pendingSlots.Clear();

        bool any = false;
        foreach ((IInventory inventory, int slotId) in pending)
        {
            if (!_snapshots.TryGetValue(inventory, out List<ObservedSlot>? slots)
                || slotId < 0
                || slotId >= slots.Count
                || slotId >= SafeInventoryCount(inventory))
            {
                // No cached state for this slot: reseed silently instead of guessing a diff.
                _snapshots[inventory] = SnapshotInventory(inventory, player);
                continue;
            }

            ItemEndpoint endpoint = EndpointForInventory(inventory, slotId, player.PlayerUID);
            ObservedSlot current = ReadSlot(inventory, slotId, endpoint);
            any |= EnqueueDiff(new[] { slots[slotId] }, new[] { current }, nowMs);
            slots[slotId] = current;
        }

        return any;
    }

    private bool PollTrackedInventories(IClientPlayer player, long nowMs)
    {
        bool any = false;
        foreach (IInventory inventory in _subscriptions.Keys)
        {
            any |= PollInventory(inventory, player, nowMs);
        }

        if (_containerInventory != null)
        {
            any |= PollInventory(_containerInventory, player, nowMs);
        }

        return any;
    }

    private bool PollInventory(IInventory inventory, IClientPlayer player, long nowMs)
    {
        List<ObservedSlot> snapshot = SnapshotInventory(inventory, player);
        if (!_snapshots.TryGetValue(inventory, out List<ObservedSlot>? previous))
        {
            _snapshots[inventory] = snapshot;
            return false;
        }

        bool any = EnqueueDiff(previous, snapshot, nowMs);
        _snapshots[inventory] = snapshot;
        return any;
    }

    private static ObservedSlot ReadSlot(IInventory inventory, int slotId, ItemEndpoint endpoint)
    {
        ItemStack? stack = inventory[slotId]?.Itemstack;
        return stack == null || stack.StackSize <= 0
            ? new ObservedSlot(endpoint, null, 0)
            : new ObservedSlot(endpoint, ItemIdentityResolver.ToItemKey(stack), stack.StackSize);
    }

    private List<ObservedSlot> SnapshotInventory(IInventory inventory, string? ownerId)
    {
        int count = SafeInventoryCount(inventory);
        var slots = new List<ObservedSlot>(count);

        for (int slotId = 0; slotId < count; slotId++)
        {
            slots.Add(ReadSlot(inventory, slotId, EndpointForInventory(inventory, slotId, ownerId)));
        }

        return slots;
    }

    private List<ObservedSlot> SnapshotInventory(IInventory inventory, IClientPlayer player) =>
        SnapshotInventory(inventory, player.PlayerUID);

    private static ItemEndpoint EndpointForInventory(IInventory inventory, int slotId, string? ownerId)
    {
        ItemEndpointKind kind = IsExternalContainerInventory(inventory)
            ? ItemEndpointKind.Container
            : KindForClassName(inventory.ClassName);

        return new ItemEndpoint(kind, GetInventoryKey(inventory), slotId, ownerId, null);
    }

    private static string GetInventoryKey(IInventory inventory)
    {
        string? inventoryId = inventory.InventoryID;
        return !string.IsNullOrWhiteSpace(inventoryId) ? inventoryId : inventory.ClassName ?? string.Empty;
    }

    private static IInventory? GetOpenExternalContainerInventory(IClientPlayer player)
    {
        var opened = player.InventoryManager?.OpenedInventories;
        if (opened == null) return null;

        foreach (IInventory inventory in opened)
        {
            if (IsExternalContainerInventory(inventory))
            {
                return inventory;
            }
        }

        return null;
    }

    private void OnWorldItemPickedUp(ItemKey item, int quantity)
    {
        if (!item.IsValid || quantity <= 0) return;

        long nowMs = NowMs();
        _tracking.Enqueue(new ItemObservation(
            nowMs, item, quantity, WorldEndpoint,
            ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Inferred, null, null));

        // The despawn may be the first sign of a pickup whose inventory gain
        // arrived without a (readable) SlotModified: poll only now, on this
        // event, to capture gains already applied to the client state. The
        // legs pair at the single end-of-Tick flush, never right here.
        IClientPlayer? player = _capi.World?.Player;
        if (player != null && _initialized)
        {
            PollTrackedInventories(player, nowMs);
        }
    }

    private bool RefreshSubscriptions(IClientPlayer player)
    {
        _currentInventories.Clear();
        CollectTrackedInventories(player, _currentInventories);

        bool changed = false;

        _removedSubscriptions.Clear();
        foreach (IInventory inventory in _subscriptions.Keys)
        {
            if (!_currentInventories.Contains(inventory))
            {
                _removedSubscriptions.Add(inventory);
            }
        }

        foreach (IInventory inventory in _removedSubscriptions)
        {
            if (_subscriptions.Remove(inventory, out Action<int>? handler))
            {
                inventory.SlotModified -= handler;
            }

            _snapshots.Remove(inventory);
            _pendingSlots.Remove(inventory);
            changed = true;
        }

        _staleSlotCounts.Clear();
        foreach (IInventory inventory in _inventorySlotCounts.Keys)
        {
            if (!_currentInventories.Contains(inventory))
            {
                _staleSlotCounts.Add(inventory);
            }
        }

        foreach (IInventory inventory in _staleSlotCounts)
        {
            _inventorySlotCounts.Remove(inventory);
        }

        foreach (IInventory inventory in _currentInventories)
        {
            int slotCount = SafeInventoryCount(inventory);

            if (_subscriptions.ContainsKey(inventory))
            {
                if (_inventorySlotCounts.TryGetValue(inventory, out int previousCount))
                {
                    if (previousCount != slotCount)
                    {
                        _inventorySlotCounts[inventory] = slotCount;
                        changed = true;
                    }
                }
                else
                {
                    _inventorySlotCounts[inventory] = slotCount;
                    changed = true;
                }

                continue;
            }

            Action<int> handler = slotId => OnSlotModified(inventory, slotId);
            inventory.SlotModified += handler;
            _subscriptions[inventory] = handler;
            _inventorySlotCounts[inventory] = slotCount;
            changed = true;
        }

        return changed;
    }

    private void CollectTrackedInventories(IClientPlayer player, HashSet<IInventory> target)
    {
        var mgr = player.InventoryManager;
        if (mgr == null) return;

        if (mgr.Inventories != null)
        {
            foreach (IInventory inventory in mgr.Inventories.Values)
            {
                TryAddTrackedInventory(target, inventory);
            }
        }

        TryAddTrackedInventory(target, mgr.GetOwnInventory(GlobalConstants.hotBarInvClassName));
        TryAddTrackedInventory(target, mgr.GetOwnInventory(GlobalConstants.backpackInvClassName));
        TryAddTrackedInventory(target, mgr.GetOwnInventory(GlobalConstants.mousecursorInvClassName));
        TryAddTrackedInventory(target, mgr.GetOwnInventory(GlobalConstants.craftingInvClassName));
        TryAddTrackedInventory(target, mgr.GetOwnInventory(GlobalConstants.characterInvClassName));
        TryAddTrackedInventory(target, mgr.GetOwnInventory("xskillshotbar"));
        TryAddTrackedInventory(target, mgr.GetOwnInventory("hunterbaginv"));
    }

    // Vanilla player inventories that persist item possession across sessions.
    private static readonly HashSet<string> DefaultPossessionClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        GlobalConstants.hotBarInvClassName,
        GlobalConstants.backpackInvClassName,
        GlobalConstants.mousecursorInvClassName,
        GlobalConstants.craftingInvClassName,
        GlobalConstants.characterInvClassName
    };

    // InventoryBasePlayer subclasses that must never count as possession or contribute to the
    // displayed total. `creative` holds the whole catalogue, `ground` stages dropped entities,
    // and the xSkills secondary hotbars would otherwise double-count items that are also in the
    // main inventory (or move in/out when switching hotbars).
    private static readonly HashSet<string> NonPossessionClassNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "creative",
        "ground",
        "xskillshotbar",
        "hunterbaginv"
    };

    /// <summary>
    /// Classifies an inventory as persistent player possession. Modded player inventories are
    /// tracked by default, except transient system inventories such as creative and ground.
    /// External block containers are not tracked.
    /// </summary>
    internal static bool IsTrackedInventory(
        IInventory inventory,
        IReadOnlySet<string>? additionalTracked = null,
        IReadOnlySet<string>? ignored = null)
    {
        string? className = inventory.ClassName;
        if (!string.IsNullOrWhiteSpace(className))
        {
            if (ignored != null && ignored.Contains(className)) return false;
            if (additionalTracked != null && additionalTracked.Contains(className)) return true;
            if (NonPossessionClassNames.Contains(className)) return false;
            if (DefaultPossessionClassNames.Contains(className)) return true;
        }

        if (!(inventory is InventoryBasePlayer)) return false;

        string typeName = inventory.GetType().Name;
        return typeName != "InventoryPlayerCreative" && typeName != "InventoryPlayerGround";
    }

    internal static bool IsExternalContainerInventory(IInventory inventory)
    {
        if (inventory is InventoryBasePlayer) return false;

        string? className = inventory.ClassName;
        return className != GlobalConstants.hotBarInvClassName &&
               className != GlobalConstants.backpackInvClassName &&
               className != GlobalConstants.mousecursorInvClassName &&
               className != GlobalConstants.craftingInvClassName &&
               className != GlobalConstants.characterInvClassName;
    }

    private void TryAddTrackedInventory(HashSet<IInventory> target, IInventory? inventory)
    {
        if (inventory == null) return;

        if (IsTrackedInventory(
                inventory,
                _config.ItemActivityAdditionalTrackedInventories,
                _config.ItemActivityIgnoredInventories))
        {
            target.Add(inventory);
        }
    }

    // Observer entry point: the game only reports which slot changed. The
    // slot itself is read later, at Tick drain time, when synchronized client
    // state has settled; reading synchronously here can capture pre-change
    // state for server-synced changes (e.g. ground pickups in singleplayer).
    private void OnSlotModified(IInventory inventory, int slotId)
    {
        if (!_active || !_initialized || !_config.ItemActivityNotifierEnabled) return;

        if (!_pendingSlots.TryGetValue(inventory, out HashSet<int>? slotIds))
        {
            slotIds = new HashSet<int>();
            _pendingSlots[inventory] = slotIds;
        }

        slotIds.Add(slotId);
    }

    private void UnsubscribeAll()
    {
        foreach ((IInventory inventory, Action<int> handler) in _subscriptions)
        {
            inventory.SlotModified -= handler;
        }

        if (_containerInventory != null && _containerHandler != null)
        {
            _containerInventory.SlotModified -= _containerHandler;
        }

        _containerInventory = null;
        _containerHandler = null;
        _subscriptions.Clear();
        _inventorySlotCounts.Clear();
    }

    private static int SafeInventoryCount(IInventory inventory)
    {
        try
        {
            return inventory.Count;
        }
        catch (Exception)
        {
            return 0;
        }
    }
}
