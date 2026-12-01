using Vintagestory.API.Client;

namespace SeraphQoL.Client;

public sealed class ItemActivityTextureCache : IDisposable
{
    private sealed class CacheEntry
    {
        public LoadedTexture Texture { get; }
        public LinkedListNode<string> Node { get; }

        public CacheEntry(LoadedTexture texture, LinkedListNode<string> node)
        {
            Texture = texture;
            Node = node;
        }
    }

    private readonly Dictionary<string, CacheEntry> _entries = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _lru = new();
    private readonly int _capacity;

    public ItemActivityTextureCache(int capacity = 128)
    {
        _capacity = Math.Max(1, capacity);
    }

    public long Hits { get; private set; }
    public long Misses { get; private set; }
    public long Evictions { get; private set; }
    public int Count => _entries.Count;

    public LoadedTexture GetOrCreate(string key, Func<LoadedTexture> factory)
    {
        if (_entries.TryGetValue(key, out CacheEntry? existing))
        {
            Hits++;
            _lru.Remove(existing.Node);
            _lru.AddFirst(existing.Node);
            return existing.Texture;
        }

        Misses++;
        LoadedTexture texture = factory();
        LinkedListNode<string> node = _lru.AddFirst(key);
        _entries[key] = new CacheEntry(texture, node);
        Trim();
        return texture;
    }

    public void Clear()
    {
        foreach (CacheEntry entry in _entries.Values)
        {
            entry.Texture.Dispose();
        }

        _entries.Clear();
        _lru.Clear();
    }

    public void Dispose()
    {
        Clear();
    }

    private void Trim()
    {
        while (_entries.Count > _capacity && _lru.Last != null)
        {
            string key = _lru.Last.Value;
            _lru.RemoveLast();

            if (_entries.Remove(key, out CacheEntry? entry))
            {
                entry.Texture.Dispose();
                Evictions++;
            }
        }
    }
}
