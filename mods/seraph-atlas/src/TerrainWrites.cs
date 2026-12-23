using System.Collections.Concurrent;
using Microsoft.Data.Sqlite;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace SeraphAtlas;

// The client enqueues snapshots. Only the storage worker prepares and confirms batches.
internal sealed class TerrainWrites(AtlasStore store)
{
    private const int BatchSize = 16;
    private readonly Dictionary<ChunkAddress, ChunkWrite> live = [];
    private readonly Queue<ChunkWrite> saving = new();
    private volatile bool requested;
    private long revision;
    public ConcurrentQueue<(ChunkAddress Address, Surface Surface)> Snapshots { get; } = new();
    public int Remaining => live.Count + Snapshots.Count;

    // VS 1.22.7 sends this immediately before the server-only GameWorldSave event.
    public static bool IsSave(int group, string message, EnumChatType type) =>
        group == GlobalConstants.ServerInfoChatGroup && type == EnumChatType.Notification &&
        message == "Saving game world....";

    public void RequestSave() => requested = true;

    public ulong ReadSection(int x, int z, ulong mask, Action<ChunkAddress, ChunkImage> publish,
        Action<ChunkAddress> damaged)
    {
        for (ulong bits = mask; bits != 0 && live.Count != 0; bits &= bits - 1)
        {
            int bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
            var key = new ChunkAddress(x + bit % 8, z + bit / 8);
            if (!live.TryGetValue(key, out var current)) continue;
            publish(key, current.Image);
            mask &= ~(1UL << bit);
        }
        return mask == 0 ? 0 : store.ReadSection(x, z, mask, publish, damaged);
    }

    public bool HasLive(ChunkAddress key) => live.ContainsKey(key);

    public bool Process(Action<ChunkWrite> publish, Action<List<ChunkWrite>> commit)
    {
        bool startSave = requested && saving.Count == 0;
        int count = startSave ? Snapshots.Count : BatchSize;
        while (count-- > 0 && Snapshots.TryPeek(out var entry))
        {
            var image = entry.Surface.Draw();
            if (image.Incomplete)
                image = store.Resolve(entry.Address, image, live.GetValueOrDefault(entry.Address).Image);
            var item = new ChunkWrite(entry.Address, ++revision, image);
            live[entry.Address] = item;
            publish(item);
            Snapshots.TryDequeue(out _);
        }
        if (startSave)
        {
            requested = false;
            foreach (var item in live.Values) saving.Enqueue(item);
        }
        if (saving.Count == 0) return startSave;
        var batch = saving.Take(BatchSize).ToList();
        commit(batch);
        foreach (var item in batch)
        {
            saving.Dequeue();
            if (live[item.Address].Revision == item.Revision) live.Remove(item.Address);
        }
        return saving.Count == 0;
    }

    public void Finish(Action<List<ChunkWrite>> commit)
    {
        bool retried = false;
        while (Remaining > 0)
        {
            if (saving.Count == 0) RequestSave();
            try { Process(static _ => { }, commit); }
            catch (Exception error) when (!retried && error is IOException or SqliteException { SqliteErrorCode: 9 or 10 or 13 })
            {
                // One extra attempt per shutdown for interrupted I/O or a full volume.
                retried = true;
            }
        }
    }
}
