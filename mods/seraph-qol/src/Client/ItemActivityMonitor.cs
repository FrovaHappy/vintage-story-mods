using System.Diagnostics;
using Modules.Utils;
using Modules.Utils.Inventory;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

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
    private const int InventoryCheckIntervalMs = 1000;

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLClientConfig _config;
    private readonly ItemActivityTracker _tracker;
    private readonly ItemActivitySlotState _slotState = new();
    private readonly ItemActivityItemMetadataCache _metadata = new();

    private readonly Dictionary<IInventory, Action<int>> _subscriptions = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IInventory> _currentInventories = new(ReferenceEqualityComparer.Instance);
    private readonly List<IInventory> _removedSubscriptions = new();
    private readonly List<ItemActivityPendingSlot> _pendingSlots = new();
    private readonly HashSet<ItemActivityPendingSlot> _pendingSet = new();
    private readonly HashSet<ItemActivitySlotKey> _seenSlots = new();

    private bool _initialized;
    private bool _inventorySetChanged;
    private bool _hasScanned;
    private long _lastScanMs;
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
    }

    public void Initialize()
    {
        Reset();
        if (!_config.ItemActivityNotifierEnabled)
        {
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
        UnsubscribeAll();
        _slotState.Clear();
        _metadata.Clear();
        _pendingSlots.Clear();
        _pendingSet.Clear();
        _seenSlots.Clear();
        _currentInventories.Clear();
        _removedSubscriptions.Clear();
        _initialized = false;
        _inventorySetChanged = false;
        _hasScanned = false;
        _lastScanMs = 0;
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

        foreach (IInventory inventory in _currentInventories)
        {
            if (_subscriptions.ContainsKey(inventory)) continue;

            Action<int> handler = slotId => OnSlotModified(inventory, slotId);
            inventory.SlotModified += handler;
            _subscriptions[inventory] = handler;
            changed = true;
        }

        return changed;
    }

    private static void CollectTrackedInventories(IClientPlayer player, HashSet<IInventory> target)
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
    }

    private static void TryAddTrackedInventory(HashSet<IInventory> target, IInventory? inventory)
    {
        if (inventory != null && IsTrackedInventory(inventory))
        {
            target.Add(inventory);
        }
    }

    /// <summary>
    /// Any inventory that lives on the player counts as possession, including modded hotbars,
    /// pockets and reserved slots. Tracking them turns internal quick-swaps into net-zero
    /// moves instead of false pickups or drops. External block containers are not tracked.
    /// </summary>
    internal static bool IsTrackedInventory(IInventory inventory)
    {
        if (inventory is InventoryBasePlayer) return true;

        string? className = inventory.ClassName;
        return className == GlobalConstants.hotBarInvClassName ||
               className == GlobalConstants.backpackInvClassName ||
               className == GlobalConstants.mousecursorInvClassName ||
               className == GlobalConstants.craftingInvClassName ||
               className == GlobalConstants.characterInvClassName;
    }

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

        if (_pendingSlots.Count == 0) return;

        int scanIntervalMs = Math.Clamp(
            _config.ItemActivityScanIntervalMs,
            SeraphQoLClientConfig.MinActivityScanIntervalMs,
            SeraphQoLClientConfig.MaxActivityScanIntervalMs);

        if (_hasScanned && nowMs - _lastScanMs < scanIntervalMs) return;

        IClientPlayer? player = _capi.World?.Player;
        if (player == null) return;

        _lastScanMs = nowMs;
        _hasScanned = true;

        long started = Stopwatch.GetTimestamp();
        int slotCount = _slotState.SlotCount;
        int dirtySlots = _pendingSlots.Count;
        bool fullScan = slotCount == 0 || _pendingSlots.Count * 2 > slotCount;
        int scannedSlots;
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
        double elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        _lastScanDurationMs = elapsedMs;

        if (_pendingSlots.Count > 0)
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
            EmitDeltas(deltas, nowMs);
        }

        LogScan(nowMs, dirtySlots, scannedSlots, fullScan, elapsedMs, deltas.Count);
        LogPerformance(nowMs, fullScan, dirtySlots, scannedSlots, elapsedMs, deltas.Count);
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

    private int ScanInventory(IInventory inventory, HashSet<ItemActivitySlotKey> seenSlots)
    {
        string className = inventory.ClassName ?? string.Empty;
        int count = inventory.Count;

        for (int slotId = 0; slotId < count; slotId++)
        {
            ApplySlot(inventory, slotId);
            seenSlots.Add(new ItemActivitySlotKey(className, slotId));
        }

        return count;
    }

    private void ApplySlot(IInventory inventory, int slotId)
    {
        string className = inventory.ClassName ?? string.Empty;
        var key = new ItemActivitySlotKey(className, slotId);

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
            if (!_metadata.TryGetDisplayName(delta.Item, out string displayName))
            {
                displayName = ItemStackResolver.ResolveDisplayName(
                    _capi.World,
                    delta.Item.ItemClass,
                    delta.Item.ItemId,
                    delta.Item.Code,
                    delta.Item.Code,
                    delta.Item.AttributesBase64);
                _metadata.CacheDisplayName(delta.Item, displayName);
            }

            _deltasEmitted++;
            ItemActivityRecord record = _tracker.RecordActivity(
                delta.Item,
                displayName,
                delta.QuantityDelta,
                delta.ActivityType,
                nowMs,
                delta.TotalRemainingInPossession,
                out bool merged);
            if (ModDebug.Enabled)
            {
                ModDebug.Log(
                    "ItemActivity/Delta",
                    ItemActivityLogFormatter.FormatDelta(record, merged, "aggregated-inventory-slots"),
                    echoToChat: false);
            }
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
        UnsubscribeAll();
    }

    private readonly record struct ItemActivityPendingSlot(IInventory Inventory, int SlotId);
}
