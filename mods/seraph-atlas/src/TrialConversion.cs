using System.Security.Cryptography;

namespace SeraphAtlas;

// The caller publishes the directory only after conversion and source verification.
internal sealed class TrialConversion(string root, AtlasIdentity owner)
{
    public byte[]? VerifiedSource { get; private set; }

    // The parent is already scoped to the full owner key. Keep SQLite journal paths short.
    internal static string StorePath(string folder, AtlasIdentity id)
    {
        var staging = Path.Combine(folder, "staging");
        var legacy = Path.Combine(staging, id.Key + ".db");
        var current = Path.Combine(staging, "map.db");
        if (!File.Exists(legacy)) return current;
        if (File.Exists(current)) throw new InvalidDataException("Ambiguous staged terrain.");
        return legacy;
    }

    public bool Run(string closedCopy, bool consented, int budget)
    {
        VerifiedSource = null;
        if (!consented) return false;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(budget);
        string backup = Path.Combine(root, owner.Key + ".backup");
        if (!File.Exists(backup)) AtlasBackup.Create(closedCopy, root, owner);
        string restored = Path.Combine(root, "atlas-" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            AtlasBackup.Restore(backup, restored, owner);
            using var source = File.Open(closedCopy, FileMode.Open, FileAccess.Read, FileShare.None);
            if (File.Exists(closedCopy + "-wal") || File.Exists(closedCopy + "-journal"))
                throw new InvalidDataException("Source has pending changes.");
            byte[] digest = SHA256.HashData(source);
            using (var snapshot = File.OpenRead(restored))
                if (!SHA256.HashData(snapshot).AsSpan().SequenceEqual(digest))
                    throw new InvalidDataException("Source changed after backup.");

            using var store = new AtlasStore(StorePath(root, owner), Convert.FromHexString(owner.Key), null);
            var pending = new List<ChunkWrite>(64);
            foreach (var item in VanillaCopy.Read(restored, owner, owner.Key))
            {
                // Recheck committed chunks after restart, even if the last batch was interrupted.
                if (store.Read(item.Address) is { } found)
                {
                    Verify(item, found);
                    continue;
                }
                if (budget == 0) return false;
                pending.Add(item);
                budget--;
                if (pending.Count == 64 || budget == 0) Commit(store, pending);
            }
            if (pending.Count > 0) Commit(store, pending);
            VerifiedSource = digest;
            return true;
        }
        finally
        {
            File.Delete(restored);
            File.Delete(restored + "-wal");
            File.Delete(restored + "-shm");
        }

    }

    private static void Commit(AtlasStore store, List<ChunkWrite> pending)
    {
        store.Commit(pending);
        foreach (var item in pending) Verify(item, store.Read(item.Address));
        pending.Clear();
    }

    private static void Verify(ChunkWrite item, ChunkImage? image)
    {
        if (image?.Coverage != Coverage.Imported || !image.Pixels.Span.SequenceEqual(item.Image.Pixels.Span))
            throw new InvalidDataException("Staged map differs from backup.");
    }
}
