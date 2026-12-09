using System.Diagnostics;
using Modules.Utils;
using Modules.Utils.Inventory;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Client;

public readonly record struct ItemActivityMonitorPerfSnapshot(
    long Scans,
    long FullScans,
    long DirtySlotsProcessed,
    long DeltasEmitted,
    long DeferredScans,
    long ZeroDeltaScans,
    double LastScanMs);

/// <summary>
/// Monitors player inventory slots incrementally and emits net possession deltas.
/// Internal moves, splits, swaps and cursor transfers are neutralized by per-item totals.
/// </summary>
public sealed class ItemActivityMonitor
{
    private const double ScanBudgetMs = 2.0;
    private const int InventoryCheckIntervalMs = 200;
    internal const int ActivitySettleDelayMs = 100;
    private const long PickupDedupWindowMs = 2000;
    private const long DroppedPickupWindowMs = 600_000;

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLClientConfig _config;
    private readonly ItemActivityTracker _tracker;
    private readonly ItemActivitySlotState _slotState = new();
    private readonly ItemActivityItemMetadataCache _metadata = new();
    private readonly WorldItemLedger _worldLedger;
    private readonly List<PendingCorrelatedDelta> _pendingCorrelation = new();

    private readonly Dictionary<IInventory, Action<int>> _subscriptions = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IInventory, int> _inventorySlotCounts = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IInventory> _currentInventories = new(ReferenceEqualityComparer.Instance);
    private readonly List<IInventory> _removedSubscriptions = new();
    private readonly List<IInventory> _staleSlotCounts = new();
    private readonly List<ItemActivityPendingSlot> _pendingSlots = new();
    private readonly HashSet<ItemActivityPendingSlot> _pendingSet = new();
    private readonly HashSet<ItemActivitySlotKey> _seenSlots = new();
    private readonly List<RecentPickup> _recentDirectPickups = new();
    private readonly List<RecentPickup> _recentDeltaPickups = new();
    private readonly List<RecentPickup> _recentDrops = new();

    private bool _ledgerActive;
    private bool _initialized;
    private bool _inventorySetChanged;
    private bool _hasScanned;
    private long _lastScanMs;
    private long _lastActivityChangeMs;
    private long _lastInventoryCheckMs;
    private long _lastPerfLogMs;
    private long _lastWarningLogMs;
    private string? _lastOpenContainer;
    private long _scans;
    private long _fullScans;
    private long _dirtySlotsProcessed;
    private long _deltasEmitted;
    private long _deferredScans;
    private long _zeroDeltaScans;
    private double _lastScanDurationMs;

    public ItemActivityMonitor(
        ICoreClientAPI capi,
        SeraphQoLClientConfig config,
        ItemActivityTracker tracker)
    {
        _capi = capi;
        _config = config;
        _tracker = tracker;
        _worldLedger = new WorldItemLedger(capi, config);
    }

    public void Initialize()
    {
        switch (ItemActivityActivationGate.Decide(_config.ItemActivityNotifierEnabled, _ledgerActive))
        {
            case ItemActivityActivation.AlreadyActive:
            case ItemActivityActivation.StayInactive:
                return;

            case ItemActivityActivation.Deactivate:
                Reset();
                return;

            case ItemActivityActivation.Activate:
                Reset();
                _ledgerActive = true;
                _worldLedger.ItemPickedUp += OnWorldItemPickedUp;
                _worldLedger.Start();
                return;
        }
    }

    public ItemActivityMonitorPerfSnapshot GetPerfSnapshot()
    {
        return new ItemActivityMonitorPerfSnapshot(
            _scans,
            _fullScans,
            _dirtySlotsProcessed,
            _deltasEmitted,
            _deferredScans,
            _zeroDeltaScans,
            _lastScanDurationMs);
    }

    public void Reset()
    {
        _ledgerActive = false;
        _worldLedger.ItemPickedUp -= OnWorldItemPickedUp;
        _worldLedger.Stop();
        _recentDirectPickups.Clear();
        _recentDeltaPickups.Clear();
        _recentDrops.Clear();
        UnsubscribeAll();
        _pendingCorrelation.Clear();
        _slotState.Clear();
        _metadata.Clear();
        _pendingSlots.Clear();
        _pendingSet.Clear();
        _seenSlots.Clear();
        _currentInventories.Clear();
        _removedSubscriptions.Clear();
        _inventorySlotCounts.Clear();
        _staleSlotCounts.Clear();
        _initialized = false;
        _inventorySetChanged = false;
        _hasScanned = false;
        _lastScanMs = 0;
        _lastActivityChangeMs = 0;
        _lastInventoryCheckMs = 0;
        _lastPerfLogMs = 0;
        _lastWarningLogMs = 0;
        _lastOpenContainer = null;
        _lastScanDurationMs = 0;
        _scans = 0;
        _fullScans = 0;
        _dirtySlotsProcessed = 0;
        _deltasEmitted = 0;
        _deferredScans = 0;
        _zeroDeltaScans = 0;
    }

    private bool EnsureReadyAndSubscribed(long nowMs)
    {
        if (!_capi.PlayerReadyFired) return false;

        IClientPlayer? player = _capi.World?.Player;
        if (player == null) return false;

        if (!_initialized)
        {
            RefreshSubscriptions(player);
            int seededSlots = SeedFromTrackedInventories();
            _initialized = true;
            _lastInventoryCheckMs = nowMs;

            ModDebug.Log(
                "ItemActivity/Monitor",
                $"initialized inventories={_subscriptions.Count} totalSlots={seededSlots} trackedItems={_slotState.TrackedItemCount}",
                echoToChat: false);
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
            changed = true;
        }

        // Drop slot-count bookkeeping for inventories that are no longer tracked.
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
                // A mod may resize a player inventory at runtime (e.g. xSkills Strong Back).
                // Treat it like a set change so deltas from the resize are silently discarded.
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

    // Known modded persistent storages. Listed explicitly for documentation/future extensions.
    internal static readonly HashSet<string> KnownModdedPossessionClassNames = new(StringComparer.OrdinalIgnoreCase);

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
            if (KnownModdedPossessionClassNames.Contains(className)) return true;
        }

        if (!(inventory is InventoryBasePlayer)) return false;

        string typeName = inventory.GetType().Name;
        return typeName != "InventoryPlayerCreative" && typeName != "InventoryPlayerGround";
    }

    internal static bool HasSettled(long nowMs, long lastActivityChangeMs) =>
        nowMs - lastActivityChangeMs >= ActivitySettleDelayMs;

    private void UnsubscribeAll()
    {
        foreach ((IInventory inventory, Action<int> handler) in _subscriptions)
        {
            inventory.SlotModified -= handler;
        }
        _subscriptions.Clear();
    }

    private void OnSlotModified(IInventory inventory, int slotId)
    {
        if (slotId < 0) return;

        _lastActivityChangeMs = _capi.World?.ElapsedMilliseconds ?? 0;
        var pending = new ItemActivityPendingSlot(inventory, slotId);
        if (_pendingSet.Add(pending))
        {
            _pendingSlots.Add(pending);
        }
    }

    /// <summary>
    /// Called every 50ms tick from client tick listener.
    /// </summary>
    public void Tick()
    {
        if (!_config.ItemActivityNotifierEnabled) return;

        long nowMs = _capi.World?.ElapsedMilliseconds ?? 0;
        if (!EnsureReadyAndSubscribed(nowMs)) return;

        _worldLedger.Prune(nowMs);
        PruneRecent(_recentDirectPickups, nowMs, PickupDedupWindowMs);
        PruneRecent(_recentDeltaPickups, nowMs, PickupDedupWindowMs);
        PruneRecent(_recentDrops, nowMs, DroppedPickupWindowMs);

        IClientPlayer? player = _capi.World?.Player;
        if (player == null) return;

        Vec3d? playerPos = player.Entity?.Pos?.XYZ;

        // Resolve deltas that were waiting for a world entity to appear/disappear.
        if (_pendingCorrelation.Count > 0)
        {
            ResolvePendingCorrelations(playerPos, nowMs);
        }

        if (_inventorySetChanged)
        {
            int seededSlots = SeedFromTrackedInventories();
            _inventorySetChanged = false;
            _lastScanMs = nowMs;
            _hasScanned = true;
            _fullScans++;
            ModDebug.Log(
                "ItemActivity/Monitor",
                $"inventory-set-changed inventories={_subscriptions.Count} totalSlots={seededSlots}",
                echoToChat: false);
            return;
        }

        bool hasPendingSlots = _pendingSlots.Count > 0;
        if (!hasPendingSlots && !_slotState.HasPendingDeltas) return;

        int dirtySlots = 0;
        int scannedSlots = 0;
        bool fullScan = false;
        double elapsedMs = 0;

        if (hasPendingSlots)
        {
            int scanIntervalMs = Math.Clamp(
                _config.ItemActivityScanIntervalMs,
                SeraphQoLClientConfig.MinActivityScanIntervalMs,
                SeraphQoLClientConfig.MaxActivityScanIntervalMs);

            if (_hasScanned && nowMs - _lastScanMs < scanIntervalMs) return;

            _lastScanMs = nowMs;
            _hasScanned = true;

            long started = Stopwatch.GetTimestamp();
            int slotCount = _slotState.SlotCount;
            dirtySlots = _pendingSlots.Count;
            fullScan = slotCount == 0 || _pendingSlots.Count * 2 > slotCount;
            if (fullScan)
            {
                scannedSlots = FullScanTrackedInventories();
                _fullScans++;
            }
            else
            {
                scannedSlots = ProcessPendingSlots(started);
            }

            _scans++;
            elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            _lastScanDurationMs = elapsedMs;

            if (_pendingSlots.Count > 0)
            {
                _deferredScans++;
                LogScan(nowMs, dirtySlots, scannedSlots, fullScan, elapsedMs, deltaCount: 0);
                LogPerformance(nowMs, fullScan, dirtySlots, scannedSlots, elapsedMs, deltaCount: 0);
                return;
            }
        }

        // Let other inventory mods finish multi-step quick-swaps before turning
        // intermediate slot changes into pickup/drop history entries.
        if (_slotState.HasPendingDeltas && !HasSettled(nowMs, _lastActivityChangeMs))
        {
            _deferredScans++;
            LogScan(nowMs, dirtySlots, scannedSlots, fullScan, elapsedMs, deltaCount: 0);
            LogPerformance(nowMs, fullScan, dirtySlots, scannedSlots, elapsedMs, deltaCount: 0);
            return;
        }

        string? openContainer = GetOpenExternalContainer(player);
        if (!string.Equals(openContainer, _lastOpenContainer, StringComparison.Ordinal))
        {
            string transition = openContainer == null ? "closed" : "opened";
            string containerName = openContainer ?? _lastOpenContainer ?? "none";
            ModDebug.Log(
                "ItemActivity/Container",
                $"action={transition} container={containerName} tick={nowMs}",
                echoToChat: false);
            _lastOpenContainer = openContainer;
        }

        IReadOnlyList<ItemActivityDelta> deltas = _slotState.ConsumeDeltas(openContainer != null);

        if (deltas.Count == 0)
        {
            _zeroDeltaScans++;
            if (ModDebug.Enabled)
            {
                ModDebug.LogThrottled(
                    "ItemActivity/Scan",
                    "net-zero",
                    5000,
                    "tick={0} dirty={1} scanned={2} totalSlots={3} reason=net-zero",
                    nowMs,
                    dirtySlots,
                    scannedSlots,
                    CountTotalInventorySlots());
            }
        }
        else
        {
            EmitPossessionDeltas(deltas, openContainer != null, playerPos, nowMs);
        }

        LogScan(nowMs, dirtySlots, scannedSlots, fullScan, elapsedMs, deltas.Count);
        LogPerformance(nowMs, fullScan, dirtySlots, scannedSlots, elapsedMs, deltas.Count);
    }

    /// <summary>
    /// World drops and pickups are recorded from direct events (the DropItem hook and the
    /// WorldItemLedger pickup event), so net possession deltas are only used to classify
    /// container transfers. Internal inventory moves produce no history at all.
    /// </summary>
    private void EmitPossessionDeltas(
        IReadOnlyList<ItemActivityDelta> deltas,
        bool containerOpen,
        Vec3d? playerPos,
        long nowMs)
    {
        if (!containerOpen)
        {
            // Fallback for pickups whose entity was unloaded before the player collected it:
            // a positive possession delta still represents a real gain. Drops are handled by
            // the DropItem hook, so negative deltas are not emitted here.
            foreach (ItemActivityDelta delta in deltas)
            {
                if (delta.ActivityType != ItemActivityType.PickedUp) continue;

                // Only re-pickups of items the player actually dropped are accepted. This
                // filters out gains caused by secondary hotbars/modded inventories (xSkills)
                // moving items around, which are not real world pickups.
                int droppedQuantity = ConsumeRecent(
                    _recentDrops,
                    delta.Item,
                    delta.QuantityDelta,
                    nowMs,
                    DroppedPickupWindowMs);

                if (droppedQuantity <= 0) continue;

                var adjusted = new ItemActivityDelta(
                    delta.Item,
                    droppedQuantity,
                    ItemActivityType.PickedUp,
                    delta.TotalRemainingInPossession);

                EmitGainDelta(adjusted, nowMs, "inventory-delta");
            }

            return;
        }

        foreach (ItemActivityDelta delta in deltas)
        {
            if (delta.ActivityType is ItemActivityType.PickedUp or ItemActivityType.RetrievedFromContainer)
            {
                EmitGainDelta(delta, nowMs, "aggregated-inventory-slots");
            }
            else
            {
                EmitSingleDelta(
                    delta.Item,
                    delta.QuantityDelta,
                    delta.ActivityType,
                    delta.TotalRemainingInPossession,
                    nowMs,
                    "aggregated-inventory-slots");
            }
        }
    }

    /// <summary>
    /// Emits a gain, subtracting pickups already recorded directly from world events so a
    /// single pickup is not reported twice (once from the entity and once from the delta).
    /// </summary>
    private void EmitGainDelta(ItemActivityDelta delta, long nowMs, string source)
    {
        int alreadyRecorded = ConsumeRecent(
            _recentDirectPickups,
            delta.Item,
            delta.QuantityDelta,
            nowMs,
            PickupDedupWindowMs);
        int remaining = delta.QuantityDelta - alreadyRecorded;
        if (remaining <= 0) return;

        EmitSingleDelta(
            delta.Item,
            remaining,
            delta.ActivityType,
            delta.TotalRemainingInPossession,
            nowMs,
            source);

        AddRecent(_recentDeltaPickups, delta.Item, remaining, nowMs);
    }

    private static int ConsumeRecent(
        List<RecentPickup> recent,
        ItemIdentity item,
        int quantity,
        long nowMs,
        long windowMs)
    {
        int consumed = 0;

        for (int i = recent.Count - 1; i >= 0 && consumed < quantity; i--)
        {
            RecentPickup entry = recent[i];
            if (nowMs - entry.TimestampMs > windowMs)
            {
                recent.RemoveAt(i);
                continue;
            }

            if (!IsSameItem(entry.Item, item)) continue;

            int take = Math.Min(entry.Remaining, quantity - consumed);
            entry.Remaining -= take;
            consumed += take;

            if (entry.Remaining <= 0)
            {
                recent.RemoveAt(i);
            }
        }

        return consumed;
    }

    private static void AddRecent(
        List<RecentPickup> recent,
        ItemIdentity item,
        int quantity,
        long nowMs)
    {
        recent.Add(new RecentPickup
        {
            Item = item,
            Remaining = quantity,
            TimestampMs = nowMs
        });
    }

    private static void PruneRecent(List<RecentPickup> recent, long nowMs, long windowMs)
    {
        for (int i = recent.Count - 1; i >= 0; i--)
        {
            if (nowMs - recent[i].TimestampMs > windowMs)
            {
                recent.RemoveAt(i);
            }
        }
    }

    private static bool IsSameItem(ItemIdentity left, ItemIdentity right)
    {
        return left.ItemId == right.ItemId &&
               string.Equals(left.ItemClass, right.ItemClass, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(left.Code, right.Code, StringComparison.OrdinalIgnoreCase);
    }

    private void ResolvePendingCorrelations(Vec3d? playerPos, long nowMs)
    {
        List<ItemActivityDelta>? resolved = null;

        for (int i = _pendingCorrelation.Count - 1; i >= 0; i--)
        {
            PendingCorrelatedDelta pending = _pendingCorrelation[i];

            if (TryCorrelate(pending.Delta, playerPos, nowMs))
            {
                _pendingCorrelation.RemoveAt(i);
                (resolved ??= new List<ItemActivityDelta>()).Add(pending.Delta);
            }
            else if (nowMs >= pending.DeadlineMs)
            {
                _pendingCorrelation.RemoveAt(i);

                if (ShouldEmitUncorroborated(pending.Delta))
                {
                    (resolved ??= new List<ItemActivityDelta>()).Add(pending.Delta);
                }
                else if (ModDebug.Enabled)
                {
                    string position = playerPos == null
                        ? "none"
                        : string.Format(
                            System.Globalization.CultureInfo.InvariantCulture,
                            "{0:0.#},{1:0.#},{2:0.#}",
                            playerPos.X,
                            playerPos.Y,
                            playerPos.Z);

                    int available = 0;
                    if (playerPos != null)
                    {
                        WorldItemObservationType type = pending.Delta.QuantityDelta > 0
                            ? WorldItemObservationType.PickedUp
                            : WorldItemObservationType.Spawned;
                        available = _worldLedger.CountAvailable(
                            pending.Delta.Item,
                            playerPos.X,
                            playerPos.Y,
                            playerPos.Z,
                            nowMs,
                            type);
                    }

                    ModDebug.Log(
                        "ItemActivity/World",
                        $"suppressed type={pending.Delta.ActivityType} item={pending.Delta.Item.Code ?? pending.Delta.Item.ItemId.ToString()} qty={pending.Delta.QuantityDelta} available={available} tick={nowMs} pos={position}",
                        echoToChat: false);
                }
            }
        }

        if (resolved != null)
        {
            EmitDeltas(resolved, nowMs);
        }
    }

    private bool TryCorrelate(ItemActivityDelta delta, Vec3d? playerPos, long nowMs)
    {
        if (playerPos == null || !_worldLedger.IsStarted) return false;

        WorldItemObservationType type = delta.QuantityDelta > 0
            ? WorldItemObservationType.PickedUp
            : WorldItemObservationType.Spawned;

        int quantity = Math.Abs(delta.QuantityDelta);
        return _worldLedger.TryConsume(
            delta.Item,
            quantity,
            playerPos.X,
            playerPos.Y,
            playerPos.Z,
            nowMs,
            type);
    }

    private bool ShouldEmitUncorroborated(ItemActivityDelta delta)
    {
        return delta.QuantityDelta > 0
            ? _config.ItemActivityUncorroboratedPickups
            : _config.ItemActivityUncorroboratedDrops;
    }

    private int SeedFromTrackedInventories()
    {
        _pendingSlots.Clear();
        _pendingSet.Clear();
        _seenSlots.Clear();

        int scannedSlots = 0;
        foreach (IInventory inventory in _subscriptions.Keys)
        {
            scannedSlots += ScanInventory(inventory, _seenSlots);
        }

        _slotState.RemoveMissing(_seenSlots);
        _slotState.DiscardPendingDeltas();
        return scannedSlots;
    }

    private int FullScanTrackedInventories()
    {
        _pendingSlots.Clear();
        _pendingSet.Clear();
        _seenSlots.Clear();

        int scannedSlots = 0;
        foreach (IInventory inventory in _subscriptions.Keys)
        {
            scannedSlots += ScanInventory(inventory, _seenSlots);
        }

        _slotState.RemoveMissing(_seenSlots);
        _dirtySlotsProcessed += scannedSlots;
        return scannedSlots;
    }

    private int ProcessPendingSlots(long started)
    {
        int processed = 0;

        while (processed < _pendingSlots.Count)
        {
            ItemActivityPendingSlot pending = _pendingSlots[processed];
            ApplySlot(pending.Inventory, pending.SlotId);
            processed++;

            if (Stopwatch.GetElapsedTime(started).TotalMilliseconds >= ScanBudgetMs)
            {
                break;
            }
        }

        if (processed == 0) return 0;

        for (int i = 0; i < processed; i++)
        {
            _pendingSet.Remove(_pendingSlots[i]);
        }
        _pendingSlots.RemoveRange(0, processed);
        _dirtySlotsProcessed += processed;
        return processed;
    }

    /// <summary>
    /// Stable identity for slot keys. InventoryID is unique per inventory instance, unlike
    /// ClassName which can be shared by multiple bags or modded storages.
    /// </summary>
    private static string GetInventoryKey(IInventory inventory)
    {
        string? inventoryId = inventory.InventoryID;
        if (!string.IsNullOrWhiteSpace(inventoryId)) return inventoryId;

        return inventory.ClassName ?? string.Empty;
    }

    private int ScanInventory(IInventory inventory, HashSet<ItemActivitySlotKey> seenSlots)
    {
        string inventoryId = GetInventoryKey(inventory);
        int count = inventory.Count;

        for (int slotId = 0; slotId < count; slotId++)
        {
            ApplySlot(inventory, slotId);
            seenSlots.Add(new ItemActivitySlotKey(inventoryId, slotId));
        }

        return count;
    }

    private void ApplySlot(IInventory inventory, int slotId)
    {
        string inventoryId = GetInventoryKey(inventory);
        var key = new ItemActivitySlotKey(inventoryId, slotId);

        if (slotId < 0 || slotId >= inventory.Count)
        {
            _slotState.RemoveSlot(key);
            return;
        }

        ItemSlot? slot = inventory[slotId];
        ItemStack? stack = slot?.Itemstack;

        if (stack == null || stack.StackSize <= 0)
        {
            _slotState.SetSlot(key, default, 0);
            return;
        }

        _slotState.SetSlot(key, ResolveIdentity(stack), stack.StackSize);
    }

    private ItemIdentity ResolveIdentity(ItemStack stack)
    {
        string itemClass = stack.Class == EnumItemClass.Item ? "item" : "block";
        AssetLocation? code = stack.Collectible?.Code;
        string? attributesBase64 = ItemStackResolver.SerializeIdentityAttributes(stack.Attributes);
        if (_metadata.TryGetIdentity(stack.Id, itemClass, code, out ItemIdentity identity, attributesBase64))
        {
            return identity;
        }

        identity = new ItemIdentity(
            stack.Id,
            itemClass,
            code?.ToShortString(),
            AttributesBase64: attributesBase64);
        _metadata.CacheIdentity(identity, code);
        return identity;
    }

    private void EmitDeltas(IReadOnlyList<ItemActivityDelta> deltas, long nowMs)
    {
        foreach (ItemActivityDelta delta in deltas)
        {
            EmitSingleDelta(
                delta.Item,
                delta.QuantityDelta,
                delta.ActivityType,
                delta.TotalRemainingInPossession,
                nowMs,
                "aggregated-inventory-slots");
        }
    }

    /// <summary>
    /// Records activity coming from a real world event (a ground pickup or a player drop)
    /// instead of inferring it from net inventory deltas.
    /// </summary>
    public void RecordDirectActivity(
        ItemIdentity item,
        int quantity,
        ItemActivityType type,
        string source = "world-event")
    {
        if (!_config.ItemActivityNotifierEnabled || quantity <= 0 || !item.IsValid) return;

        long nowMs = _capi.World?.ElapsedMilliseconds ?? 0;
        int remaining = quantity;

        if (type == ItemActivityType.PickedUp)
        {
            int alreadyRecorded = ConsumeRecent(
                _recentDeltaPickups,
                item,
                quantity,
                nowMs,
                PickupDedupWindowMs);

            remaining -= alreadyRecorded;
            if (remaining <= 0) return;
        }

        int total = _slotState.GetTotal(item);
        EmitSingleDelta(item, remaining, type, total, nowMs, source);

        if (type == ItemActivityType.PickedUp)
        {
            AddRecent(_recentDirectPickups, item, remaining, nowMs);
        }
        else if (type == ItemActivityType.Dropped)
        {
            AddRecent(_recentDrops, item, remaining, nowMs);
        }
    }

    private void OnWorldItemPickedUp(ItemIdentity item, int quantity)
    {
        RecordDirectActivity(item, quantity, ItemActivityType.PickedUp);
    }

    private void EmitSingleDelta(
        ItemIdentity item,
        int quantity,
        ItemActivityType type,
        int totalInPossession,
        long nowMs,
        string source)
    {
        if (quantity <= 0 || !item.IsValid) return;

        if (!_metadata.TryGetDisplayName(item, out string displayName))
        {
            displayName = ItemStackResolver.ResolveDisplayName(
                _capi.World,
                item.ItemClass,
                item.ItemId,
                item.Code,
                item.Code,
                item.AttributesBase64);
            _metadata.CacheDisplayName(item, displayName);
        }

        _deltasEmitted++;
        ItemActivityRecord record = _tracker.RecordActivity(
            item,
            displayName,
            quantity,
            type,
            nowMs,
            totalInPossession,
            out bool merged);

        if (ModDebug.Enabled)
        {
            ModDebug.Log(
                "ItemActivity/Delta",
                ItemActivityLogFormatter.FormatDelta(record, merged, source),
                echoToChat: false);
        }
    }

    private void LogScan(
        long nowMs,
        int dirtySlots,
        int scannedSlots,
        bool fullScan,
        double elapsedMs,
        int deltaCount)
    {
        if (!ModDebug.Enabled) return;

        string? container = _lastOpenContainer;
        string summary = ItemActivityLogFormatter.FormatScan(
            nowMs,
            dirtySlots,
            scannedSlots,
            CountTotalInventorySlots(),
            container,
            elapsedMs,
            deltaCount,
            fullScan);
        ModDebug.LogThrottled("ItemActivity/Scan", "summary", 1000, "{0}", summary);
    }

    private void LogPerformance(
        long nowMs,
        bool fullScan,
        int dirtySlots,
        int scannedSlots,
        double elapsedMs,
        int deltaCount)
    {
        if (!ModDebug.Enabled) return;

        if (elapsedMs >= 4.0 && nowMs - _lastWarningLogMs >= 1000)
        {
            _lastWarningLogMs = nowMs;
            ModDebug.LogWarning(
                "ItemActivity/Perf",
                "inventory scan exceeded 4ms: {0:0.00}ms (dirty={1}, scanned={2}, full={3})",
                elapsedMs,
                dirtySlots,
                scannedSlots,
                fullScan);
        }

        bool periodic = nowMs - _lastPerfLogMs >= 5000;
        bool slow = elapsedMs >= 2.0 && nowMs - _lastPerfLogMs >= 1000;
        if (!periodic && !slow) return;

        _lastPerfLogMs = nowMs;
        string details = string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "full={0} dirty={1} scanned={2} pending={3} totalSlots={4} deltas={5} scans={6} fullScans={7} deferred={8}",
            fullScan,
            dirtySlots,
            scannedSlots,
            _pendingSlots.Count,
            CountTotalInventorySlots(),
            deltaCount,
            _scans,
            _fullScans,
            _deferredScans);
        ModDebug.LogPerf("ItemActivity/Perf", "scan", elapsedMs, details);
    }

    private int CountTotalInventorySlots()
    {
        int count = 0;
        foreach (IInventory inventory in _subscriptions.Keys)
        {
            count += inventory.Count;
        }

        return count;
    }

    private static string? GetOpenExternalContainer(IClientPlayer player)
    {
        var opened = player.InventoryManager?.OpenedInventories;
        if (opened == null) return null;

        foreach (IInventory inventory in opened)
        {
            if (IsExternalContainerInventory(inventory))
            {
                return $"{inventory.ClassName}:{inventory.InventoryID}";
            }
        }

        return null;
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

    public void Dispose()
    {
        _worldLedger.Dispose();
        UnsubscribeAll();
    }

    private readonly record struct ItemActivityPendingSlot(IInventory Inventory, int SlotId);

    private readonly record struct PendingCorrelatedDelta(ItemActivityDelta Delta, long DeadlineMs);

    private sealed class RecentPickup
    {
        public ItemIdentity Item;
        public int Remaining;
        public long TimestampMs;
    }
}
