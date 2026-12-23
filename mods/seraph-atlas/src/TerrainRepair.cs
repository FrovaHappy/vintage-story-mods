namespace SeraphAtlas;

// Only the storage worker scans. The client resamples through its normal capture queue.
internal sealed class TerrainRepair
{
    private ChunkAddress? cursor;
    public int Checked { get; private set; }
    public int Empty { get; private set; }
    public int Damaged { get; private set; }
    public bool Complete { get; private set; }

    public void Step(AtlasStore store, Action<ChunkAddress> schedule, int limit,
        Action<ChunkAddress, ChunkImage>? verified = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        if (Complete) return;
        int count = 0;
        foreach (var record in store.Inspect(cursor, limit))
        {
            if (record.Image == null)
            {
                schedule(record.Address);
                Damaged++;
                if (record.Empty) Empty++;
            }
            else verified?.Invoke(record.Address, record.Image);
            cursor = record.Address;
            Checked++;
            count++;
        }
        Complete = count < limit;
    }
}
