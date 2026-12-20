using Modules.Utils;
using Modules.Utils.Inventory;
using SeraphQoL.Config;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphQoL.Client;

/// <summary>Session-bound inventory and action observer. Only topology changes seed whole inventories.</summary>
public sealed class ItemTrackingMonitor : IDisposable
{
    private sealed class Subscription(IInventory inventory, bool external)
    {
        public readonly IInventory Inventory = inventory;
        public readonly bool External = external;
        public readonly List<ObservedSlot> Slots = new();
        public readonly HashSet<int> Recheck = new();
        public Action<int> Handler = null!;
    }

    private readonly ICoreClientAPI _api;
    private SeraphQoLClientConfig _config;
    internal void ApplySettings(SeraphQoLClientConfig config)
    {
        _config = config;
        _world.SetRadius(config.ItemActivityWorldCorrelationRadius);
        _nextCheck = 0;
    }
    private readonly ActivityResolver _resolver;
    private readonly WorldObserver _world;
    private readonly ModDebug _diagnostics;
    private readonly Dictionary<IInventory, Subscription> _subscriptions = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IInventory> _owned = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ItemKey, string> _names = new();
    private readonly HashSet<IInventory> _containers = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<IInventory> _open = new(ReferenceEqualityComparer.Instance);
    private BlockTransfer? _transfer;
    private Subscription? _cursor;
    private long _scope;
    private long _nextCheck;
    private long _nextStats;
    private int _seeds;
    private bool _active;
    private string? _player;

    public ItemTrackingMonitor(ICoreClientAPI api, SeraphQoLClientConfig config, ActivityResolver resolver, ModDebug diagnostics)
    {
        _api = api;
        _config = config;
        _resolver = resolver;
        _diagnostics = diagnostics;
        _world = new WorldObserver(api, config, diagnostics);
        _world.ItemPickedUp += OnWorldPickup;
    }

    public void Initialize()
    {
        if (_active || !_config.ItemActivityNotifierEnabled) return;
        _active = true;
        _world.Start();
    }

    public void Reset()
    {
        _active = false;
        _world.Stop();
        foreach (var sub in _subscriptions.Values) sub.Inventory.SlotModified -= sub.Handler;
        _subscriptions.Clear();
        _owned.Clear();
        _names.Clear();
        _containers.Clear();
        _open.Clear();
        _transfer = null;
        _cursor = null;
        _player = null;
        _nextCheck = _nextStats = _scope = _seeds = 0;
        _resolver.ClearHistory(endSession: true);
    }

    public void Dispose()
    {
        Reset();
        _world.ItemPickedUp -= OnWorldPickup;
        _world.Dispose();
    }

    public void Tick()
    {
        if (!_active || !_api.PlayerReadyFired || _api.World?.Player is not { } player) return;
        long now = _api.World.ElapsedMilliseconds;
        _player = player.PlayerUID;
        _world.Prune(now);
        if (now >= _nextCheck)
        {
            _nextCheck = now + 200;
            RefreshOwned(player);
        }
        // Creative clicks can mutate StackSize in place without SlotModified.
        CaptureCursor(now);
        foreach (var sub in _subscriptions.Values)
        {
            if (sub.Recheck.Count == 0) continue;
            var pending = sub.Recheck.ToArray();
            sub.Recheck.Clear();
            foreach (int index in pending) Capture(sub, index, now);
        }
        _resolver.Flush(now);
        _open.Clear();
        if (player.InventoryManager?.OpenedInventories is { } inventories)
            foreach (var inv in inventories)
                if (!_owned.Contains(inv) && IsExternalContainerInventory(inv)) _open.Add(inv);
        if (!_containers.SetEquals(_open))
        {
            _resolver.CloseContainer(_scope++);
            foreach (var inv in _containers)
                if (!_open.Contains(inv)) Detach(inv);
            foreach (var inv in _open)
                if (!_containers.Contains(inv)) Attach(inv, true);
            _containers.Clear();
            _containers.UnionWith(_open);
        }
        if (_diagnostics.Enabled && now >= _nextStats)
        {
            _nextStats = now + 5000;
            _diagnostics.Log("ItemActivity", $"seeds={_seeds} pending={_resolver.PendingCount} peak={_resolver.PeakPending} expired={_resolver.Expired} overflow={_resolver.Overflow} duplicate={_resolver.Duplicates} journal={_resolver.Journal.Count} consumerErrors={_resolver.Journal.ConsumerFailures}");
        }
    }

    private void RefreshOwned(IClientPlayer player)
    {
        var manager = player.InventoryManager;
        if (manager?.Inventories == null) return;
        _owned.Clear();
        foreach (var inventory in manager.Inventories.Values)
            if (inventory != null && IsTrackedInventory(inventory, _config.ItemActivityAdditionalTrackedInventories,
                _config.ItemActivityIgnoredInventories)) _owned.Add(inventory);
        foreach (var name in PlayerClasses)
            if (manager.GetOwnInventory(name) is { } inv && !_config.ItemActivityIgnoredInventories.Contains(name))
                _owned.Add(inv);
        foreach (var sub in _subscriptions.Values.ToArray())
        {
            if (!sub.External && !_owned.Contains(sub.Inventory)) Detach(sub.Inventory);
            else if (sub.Slots.Count != sub.Inventory.Count) Seed(sub);
        }
        foreach (var inv in _owned)
            if (!_subscriptions.ContainsKey(inv)) Attach(inv, false);
    }

    private void CaptureCursor(long now)
    {
        if (_cursor is { } cursor) Capture(cursor, 0, now);
    }

    private void Attach(IInventory inventory, bool external)
    {
        var sub = new Subscription(inventory, external);
        sub.Handler = index =>
        {
            if (!_active || !_subscriptions.TryGetValue(inventory, out var current) || current != sub) return;
            long now = _api.World.ElapsedMilliseconds;
            if (sub.External) CaptureCursor(now);
            Capture(sub, index, now);
            // Some sync callbacks precede the actual write. Verify just this slot next tick.
            if (index >= 0 && index < sub.Slots.Count)
            {
                sub.Recheck.Add(index);
                if (!sub.External) _transfer?.Touched.Add((inventory, index));
            }
        };
        _subscriptions.Add(inventory, sub);
        if (!external && string.Equals(inventory.ClassName, GlobalConstants.mousecursorInvClassName,
            StringComparison.OrdinalIgnoreCase)) _cursor = sub;
        Seed(sub, "attach");
        inventory.SlotModified += sub.Handler;
    }

    private void Detach(IInventory inventory)
    {
        if (!_subscriptions.Remove(inventory, out var sub)) return;
        if (_cursor == sub) _cursor = null;
        inventory.SlotModified -= sub.Handler;
        Forget(sub);
    }

    private void Forget(Subscription sub)
    {
        if (!sub.External)
            foreach (var slot in sub.Slots)
                if (slot.Item != null) _resolver.Possession.ApplyDelta(slot.Item, -slot.Quantity);
        _resolver.ForgetInventory(Key(sub.Inventory));
        sub.Slots.Clear();
        sub.Recheck.Clear();
    }

    private void Seed(Subscription sub, string reason = "resize")
    {
        Forget(sub);
        _seeds++;
        var inv = sub.Inventory;
        if (_diagnostics.Enabled)
            _diagnostics.Log("ItemActivity", $"seed inv={Key(inv)} reason={reason} slots={inv.Count}");
        for (int i = 0; i < inv.Count; i++)
        {
            var endpoint = sub.External
                ? new ItemEndpoint(ItemEndpointKind.Container, Key(inv), i, null, null)
                : EndpointFor(inv.ClassName, Key(inv), i, _player);
            var slot = Read(inv, i, endpoint);
            sub.Slots.Add(slot);
            if (!sub.External && slot.Item != null) _resolver.Possession.ApplyDelta(slot.Item, slot.Quantity);
        }
    }

    private void Capture(Subscription sub, int index, long now)
    {
        if (sub.Slots.Count != sub.Inventory.Count)
        {
            Seed(sub);
            return;
        }
        if (index < 0 || index >= sub.Slots.Count) return;
        var before = sub.Slots[index];
        var after = Read(sub.Inventory, index, before.Endpoint);
        if (before == after) return;
        sub.Slots[index] = after;
        var changes = new List<ItemObservation>(2);
        ItemObservationSources.DiffSlot(before, after, now, ItemObservationOrigin.Inferred, changes);
        foreach (var change in changes)
        {
            int? total = null;
            if (!sub.External)
            {
                int delta = change.Direction == ItemObservationDirection.EnteringPlayer ? change.Quantity : -change.Quantity;
                _resolver.Possession.ApplyDelta(change.Item, delta);
                total = _resolver.Possession.GetTotal(change.Item);
            }
            var signal = change with { PossessionAfter = total, ContainerScope = _scope };
            if (!sub.External && _transfer != null) _transfer.Changes.Add(signal);
            else _resolver.Observe(signal);
            if (_diagnostics.Enabled)
                _diagnostics.Log("ItemActivity", $"slot t={now} inv={change.Endpoint.InventoryId} slot={index} item={change.Item.Code} dir={change.Direction} qty={change.Quantity} total={total}");
        }
    }

    internal BlockTransfer? BeginTransfer(IPlayer player, IInventory inventory, string address, bool vanillaTrough)
    {
        if (!_active || _player == null || _player != player.PlayerUID
            || _subscriptions.ContainsKey(inventory)) return null;
        for (var parent = _transfer; parent != null; parent = parent.Parent)
            if (ReferenceEquals(parent.Inventory, inventory)) return null;
        var hand = player.InventoryManager.ActiveHotbarSlot;
        CaptureHand(hand);
        return _transfer = new BlockTransfer(this, _transfer, inventory, address, hand, vanillaTrough);
    }

    private void CaptureHand(ItemSlot hand)
    {
        if (hand.Inventory is { } inv && _subscriptions.TryGetValue(inv, out var sub) && !sub.External)
            Capture(sub, inv.GetSlotId(hand), _api.World.ElapsedMilliseconds);
    }

    internal void EndTransfer(BlockTransfer transfer, bool completed)
    {
        if (_transfer != transfer) return;
        try
        {
            if (completed)
            {
                CaptureHand(transfer.Hand);
                foreach (var (inventory, index) in transfer.Touched)
                    if (_subscriptions.TryGetValue(inventory, out var sub))
                        Capture(sub, index, _api.World.ElapsedMilliseconds);
            }
        }
        finally { _transfer = transfer.Parent; }
        if (!completed) return;
        var delta = transfer.Delta();
        if (_diagnostics.Enabled)
            foreach (var (item, amount) in delta)
                _diagnostics.Log("ItemActivity", $"block={transfer.Address} item={item.Code} delta={amount} playerChanges={transfer.Changes.Count} exactKey={transfer.Changes.Any(x => x.Item == item)}");
        _resolver.ResolveBlock(transfer.Address, delta, transfer.Changes, transfer.VanillaTrough);
    }

    internal static ObservedSlot Read(IInventory inventory, int index, ItemEndpoint endpoint) =>
        inventory[index]?.Itemstack is { StackSize: > 0 } stack
            ? new(endpoint, ItemIdentityResolver.ToItemKey(stack), stack.StackSize)
            : new(endpoint, null, 0);

    private static string Key(IInventory inv) => string.IsNullOrWhiteSpace(inv.InventoryID) ? inv.ClassName : inv.InventoryID;

    private void OnWorldPickup(long id, ItemKey item, int quantity, bool nearby)
    {
        if (!_active || _player == null || (nearby && _containers.Count != 0)) return;
        _resolver.Observe(new(_api.World.ElapsedMilliseconds, item, quantity,
            new(ItemEndpointKind.World, "world", null, _player, null),
            ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Inferred, $"entity:{id}", null,
            ContainerScope: _scope, NearbyDespawn: nearby));
    }

    public void RecordDirectDrop(ItemKey item, int quantity, ItemEndpoint source)
    {
        if (!_active || _player == null) return;
        _resolver.Observe(new(_api.World.ElapsedMilliseconds, item, quantity, source with { OwnerId = _player },
            ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Direct, null, null));
    }

    public void RecordModPickup(ItemKey item, int quantity, string? id)
    {
        if (!_active || _player == null) return;
        long now = _api.World.ElapsedMilliseconds;
        _resolver.Observe(new(now, item, quantity, new(ItemEndpointKind.World, "loot", null, _player, null),
            ItemObservationDirection.LeavingPlayer, ItemObservationOrigin.Mod, id, null));
    }

    public string ResolveDisplayName(ItemKey item)
    {
        if (_names.TryGetValue(item, out string? name)) return name;
        var identity = ItemIdentityResolver.ToItemIdentity(item);
        name = ItemStackResolver.ResolveDisplayName(_api.World, identity.ItemClass, identity.ItemId,
            identity.Code, identity.Code, identity.AttributesBase64);
        if (_names.Count >= 2048) _names.Clear();
        return _names[item] = string.IsNullOrWhiteSpace(name) ? item.Code : name;
    }

    internal static ItemEndpoint EndpointFor(string? className, string? inventoryId, int? slotId, string? ownerId) =>
        new(KindForClassName(className), inventoryId, slotId, ownerId, null);

    internal static ItemEndpointKind KindForClassName(string? name)
    {
        if (string.Equals(name, GlobalConstants.hotBarInvClassName, StringComparison.OrdinalIgnoreCase)) return ItemEndpointKind.Hotbar;
        if (string.Equals(name, GlobalConstants.backpackInvClassName, StringComparison.OrdinalIgnoreCase)) return ItemEndpointKind.Backpack;
        if (string.Equals(name, GlobalConstants.characterInvClassName, StringComparison.OrdinalIgnoreCase)) return ItemEndpointKind.Character;
        if (string.Equals(name, GlobalConstants.craftingInvClassName, StringComparison.OrdinalIgnoreCase)) return ItemEndpointKind.Crafting;
        return ItemEndpointKind.PlayerInventory;
    }

    private static readonly HashSet<string> PlayerClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName, GlobalConstants.mousecursorInvClassName,
        GlobalConstants.craftingInvClassName, GlobalConstants.characterInvClassName
    };
    private static readonly HashSet<string> Excluded = new(StringComparer.OrdinalIgnoreCase)
        { "creative", "ground", "xskillshotbar", "hunterbaginv",
          "comerciantessell", "comerciantesbuy", "comerciantescart", "comercianteswanted" };

    internal static bool IsTrackedInventory(IInventory inventory, IReadOnlySet<string>? additionalTracked = null,
        IReadOnlySet<string>? ignored = null)
    {
        string name = inventory.ClassName ?? "";
        if (ignored?.Contains(name) == true) return false;
        if (additionalTracked?.Contains(name) == true) return true;
        if (Excluded.Contains(name)) return false;
        return PlayerClasses.Contains(name) || inventory is InventoryBasePlayer &&
            inventory.GetType().Name is not ("InventoryPlayerCreative" or "InventoryPlayerGround");
    }

    internal static bool IsExternalContainerInventory(IInventory inventory)
    {
        string name = inventory.ClassName ?? "";
        return inventory is not InventoryBasePlayer && !PlayerClasses.Contains(name) && !Excluded.Contains(name)
            && !string.Equals(inventory.InventoryID, "seraphqol-bloomery-preview", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("trad", StringComparison.OrdinalIgnoreCase)
            && !name.Contains("vendor", StringComparison.OrdinalIgnoreCase)
            && !inventory.GetType().Name.Contains("trader", StringComparison.OrdinalIgnoreCase);
    }
}
