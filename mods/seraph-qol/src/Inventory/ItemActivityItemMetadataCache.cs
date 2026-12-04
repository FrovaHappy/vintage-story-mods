using Vintagestory.API.Common;

namespace SeraphQoL.Inventory;

public readonly record struct ItemActivityItemKey(
    int ItemId,
    string ItemClass,
    AssetLocation? Code,
    string? AttributesBase64 = null);

/// <summary>
/// Bounded cache of item identities and display names used by the activity monitor.
/// Names are resolved only when a delta is emitted, never during slot scanning.
/// </summary>
public sealed class ItemActivityItemMetadataCache
{
    private readonly LruCache<ItemActivityItemKey, ItemIdentity> _identities;
    private readonly LruCache<ItemIdentity, string> _displayNames;

    public ItemActivityItemMetadataCache(int capacity = 2048)
    {
        int safeCapacity = Math.Max(1, capacity);
        _identities = new LruCache<ItemActivityItemKey, ItemIdentity>(safeCapacity);
        _displayNames = new LruCache<ItemIdentity, string>(safeCapacity);
    }

    public int IdentityCount => _identities.Count;
    public int DisplayNameCount => _displayNames.Count;

    public bool TryGetIdentity(
        int itemId,
        string itemClass,
        AssetLocation? code,
        out ItemIdentity identity,
        string? attributesBase64 = null)
    {
        return _identities.TryGet(
            new ItemActivityItemKey(itemId, itemClass ?? string.Empty, code, attributesBase64),
            out identity);
    }

    public void CacheIdentity(ItemIdentity identity, AssetLocation? code)
    {
        if (!identity.IsValid) return;
        _identities.Set(
            new ItemActivityItemKey(identity.ItemId, identity.ItemClass, code, identity.AttributesBase64),
            identity);
    }

    public bool TryGetDisplayName(ItemIdentity item, out string displayName)
    {
        return _displayNames.TryGet(item, out displayName!);
    }

    public void CacheDisplayName(ItemIdentity item, string displayName)
    {
        if (!item.IsValid || string.IsNullOrWhiteSpace(displayName)) return;
        _displayNames.Set(item, displayName);
    }

    public void Clear()
    {
        _identities.Clear();
        _displayNames.Clear();
    }

    private sealed class LruCache<TKey, TValue> where TKey : notnull
    {
        private readonly int _capacity;
        private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> _entries;
        private readonly LinkedList<KeyValuePair<TKey, TValue>> _order = new();

        public LruCache(int capacity)
        {
            _capacity = capacity;
            _entries = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>();
        }

        public int Count => _entries.Count;

        public bool TryGet(TKey key, out TValue value)
        {
            if (!_entries.TryGetValue(key, out LinkedListNode<KeyValuePair<TKey, TValue>>? node))
            {
                value = default!;
                return false;
            }

            _order.Remove(node);
            _order.AddFirst(node);
            value = node.Value.Value;
            return true;
        }

        public void Set(TKey key, TValue value)
        {
            if (_entries.TryGetValue(key, out LinkedListNode<KeyValuePair<TKey, TValue>>? node))
            {
                node.Value = new KeyValuePair<TKey, TValue>(key, value);
                _order.Remove(node);
                _order.AddFirst(node);
                return;
            }

            var newNode = new LinkedListNode<KeyValuePair<TKey, TValue>>(
                new KeyValuePair<TKey, TValue>(key, value));
            _order.AddFirst(newNode);
            _entries[key] = newNode;

            while (_entries.Count > _capacity && _order.Last is { } last)
            {
                _order.RemoveLast();
                _entries.Remove(last.Value.Key);
            }
        }

        public void Clear()
        {
            _entries.Clear();
            _order.Clear();
        }
    }
}
