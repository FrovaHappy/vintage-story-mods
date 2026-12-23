using Microsoft.Data.Sqlite;
using Xunit;

namespace SeraphAtlas.Tests;

public sealed class StoreTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-tests-").FullName;
    private readonly AtlasIdentity id = new("local", "one", "first");
    private readonly ChunkAddress edge = new(-1, 8);
    private readonly ChunkAddress other = new(0, 8);

    [Fact]
    public void OnlyServerSaveNotificationRequestsPersistence()
    {
        int group = Vintagestory.API.Config.GlobalConstants.ServerInfoChatGroup;
        const string message = "Saving game world....";
        const Vintagestory.API.Common.EnumChatType notification = Vintagestory.API.Common.EnumChatType.Notification;
        Assert.True(TerrainWrites.IsSave(group, message, notification));
        Assert.False(TerrainWrites.IsSave(group + 1, message, notification));
        Assert.False(TerrainWrites.IsSave(group, message + "!", notification));
        Assert.False(TerrainWrites.IsSave(group, message, (Vintagestory.API.Common.EnumChatType)999));
    }

    [Fact]
    public void LiveTerrainSurvivesSectionReloadAndOnlySavesOnRequest()
    {
        using var store = new AtlasStore(root, id);
        store.Commit([new(edge, 1, Sample(1))]);
        using var session = new AtlasStore(root, id);
        var writes = new TerrainWrites(session);
        var first = new Surface();
        first.Colors[0] = 75;
        int expected = first.Draw().Pixels.Span[0];
        writes.Snapshots.Enqueue((edge, first));
        var next = new Surface();
        next.Skip(0);
        writes.Snapshots.Enqueue((edge, next));
        var drawn = new List<ChunkWrite>();
        writes.Process(drawn.Add, _ => Assert.Fail("No save requested"));
        Assert.Equal(expected, drawn.Last().Image.Pixels.Span[0]);
        Assert.Equal(1, writes.Remaining);
        Assert.Equal(1, session.Read(edge)!.Pixels.Span[0]);
        Assert.Equal(0UL, writes.ReadSection(-8, 8, 128, (_, image) =>
            Assert.Equal(expected, image.Pixels.Span[0]), _ => Assert.Fail()));
        writes.Snapshots.Enqueue((other, new Surface()));
        writes.RequestSave();
        Assert.Throws<IOException>(() => writes.Process(drawn.Add, _ => throw new IOException()));
        Assert.Equal(2, writes.Remaining);
        writes.Process(drawn.Add, batch => session.Commit(batch));
        Assert.Equal(0, writes.Remaining);
        Assert.Equal(expected, session.Read(edge)!.Pixels.Span[0]);
        Assert.NotNull(session.Read(other));
        writes.Snapshots.Enqueue((edge, new Surface()));
        writes.Process(drawn.Add, _ => Assert.Fail("Save already completed"));
        writes.Finish(batch => session.Commit(batch));
        Assert.Equal(new Surface().Draw().Pixels.Span[0], session.Read(edge)!.Pixels.Span[0]);
    }

    [Fact]
    public void LaterObservationSurvivesConfirmationOfEarlierSave()
    {
        using var store = new AtlasStore(root, id);
        var writes = new TerrainWrites(store);
        for (int i = 0; i < 17; i++) writes.Snapshots.Enqueue((new(i, 8), new Surface()));
        writes.RequestSave();
        writes.Process(_ => { }, batch => store.Commit(batch));
        var last = new ChunkAddress(16, 8);
        var changed = new Surface();
        changed.Colors[0] = 42;
        writes.Snapshots.Enqueue((last, changed));
        writes.Process(_ => { }, batch => store.Commit(batch));
        Assert.True(writes.HasLive(last));
        Assert.NotEqual(changed.Draw().Pixels.Span[0], store.Read(last)!.Pixels.Span[0]);
        writes.RequestSave();
        writes.Process(_ => { }, batch => store.Commit(batch));
        Assert.False(writes.HasLive(last));
        Assert.Equal(changed.Draw().Pixels.Span[0], store.Read(last)!.Pixels.Span[0]);
    }

    private static ChunkImage Sample(int color)
    {
        var deposits = new Deposit[1024];
        deposits[31] = Deposit.Peat;
        return ChunkImage.Observe(Enumerable.Repeat(color, 1024).ToArray(), deposits);
    }

    [Fact]
    public void DefaultCreatesLz4AndReopensLegacyBitmap()
    {
        using (var fresh = new AtlasStore(root, id)) fresh.Commit([new(edge, 1, Sample(-1))]);
        using (var check = new AtlasStore(root, id, AtlasFormat.Lz4))
            Assert.Equal(Deposit.Peat, check.Read(edge)!.Deposits.Span[31]);
        var legacy = Path.Combine(root, "legacy");
        using (var old = new AtlasStore(legacy, id, AtlasFormat.Bitmap)) old.Commit([new(edge, 1, Sample(-1))]);
        using var reopened = new AtlasStore(legacy, id);
        Assert.Equal(Deposit.Peat, reopened.Read(edge)!.Deposits.Span[31]);
    }

    [Theory]
    [InlineData("Png")]
    [InlineData("Lz4")]
    public void CompressedRoundTripPreservesCoverageAlphaAndDeposits(string name)
    {
        var format = Enum.Parse<AtlasFormat>(name);
        var data = Enumerable.Range(0, 1024).Select(i => unchecked(i * 15749123)).ToArray();
        using (var store = new AtlasStore(root, id, format))
            store.Commit([new(edge, 1, ChunkImage.Import(data)), new(other, 1, Sample(-1))]);
        Assert.Throws<InvalidDataException>(() => new AtlasStore(root, id, AtlasFormat.Bitmap));
        using var reopened = new AtlasStore(root, id, format);
        Assert.Equal(data, reopened.Read(edge)!.Pixels.ToArray());
        Assert.Equal(Coverage.Imported, reopened.Read(edge)!.Coverage);
        Assert.Equal(Deposit.Peat, reopened.Read(other)!.Deposits.Span[31]);
        Assert.Equal(0, reopened.Commit([new(other, 2, Sample(-1))]));
    }

    [Fact]
    public void CorruptCompressionBlocksAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => AtlasLz4.Decode([0]));
        Assert.Throws<InvalidDataException>(() => AtlasLz4.Decode(AtlasLz4.Encode(new byte[5122])));
        var encoded = AtlasPng.Encode(new byte[4097]);
        encoded[45] ^= 1;
        Assert.Throws<InvalidDataException>(() => AtlasPng.Decode(encoded));
    }

    [Fact]
    public void ScanPreparesOverviewWithoutEvictingDetailOrReopeningStorage()
    {
        using var store = new AtlasStore(root, id);
        store.Commit([new(edge, 1, Sample(-1)), new(other, 1, Sample(-1))]);
        var cache = new ZoomCache<AtlasPage>(2, (_, _, span) => new(256, span / 256), _ => { });
        cache.SetView(new(edge, edge, 256));
        var detail = cache.Get(edge);
        var scan = new TerrainRepair();
        scan.Step(store, _ => Assert.Fail("Unexpected damage"), 32, (address, image) =>
            cache.Prepare(address, 512)?.Apply(address, image));
        Assert.True(scan.Complete);
        Assert.Same(detail, cache.Get(edge));
        Assert.Equal(2, cache.Count);
        Assert.Null(cache.Find(other, 512));
        cache.SetView(new(edge, edge, 512));
        var page = Assert.Single(cache.Visible());
        Assert.Equal(Coverage.Observed, page.At(240, 128));
        Assert.Equal(256 * 256 * 4 + 256 + 32, page.BufferBytes);
        Assert.Equal(page.BufferBytes + detail!.BufferBytes, cache.SumBuffers(p => p.BufferBytes));
    }

    [Fact]
    public void PageLookupOnlyReturnsStoredChunksWithinItsEdges()
    {
        using var store = new AtlasStore(root, id);
        store.Commit([new(edge, 1, Sample(4)), new(other, 1, Sample(5))]);
        var found = new List<ChunkAddress>();
        ulong Read(int x, int z) => store.ReadSection(x, z, ulong.MaxValue,
            (address, image) => {
                found.Add(address);
                Assert.Equal(address == edge ? 4 : 5, image.Pixels.Span[0]);
            }, _ => Assert.Fail("Unexpected corruption"));
        Assert.Equal(~128UL, Read(-8, 8));
        Assert.Equal(~1UL, Read(0, 8));
        Assert.Equal(ulong.MaxValue, Read(-8, 0));
        Assert.Equal(new[] { edge, other }, found);
    }

    [Fact]
    public void ReopenPreservesCoverageAndRejectsStaleOrUnchangedWrites()
    {
        using (var store = new AtlasStore(root, id))
        {
            Assert.Equal(1, store.Commit([new(edge, 2, Sample(4)), new(edge, 1, Sample(2))]));
            Assert.Equal(0, store.Commit([new(edge, 3, Sample(4))]));
            Assert.Equal(0, store.Commit([new(edge, 2, Sample(6))]));
        }
        using var reopened = new AtlasStore(root, id);
        var image = Assert.IsType<ChunkImage>(reopened.Read(edge));
        Assert.Equal(4, image.Pixels.Span[0]);
        Assert.Equal(Deposit.Peat, image.Deposits.Span[31]);
        Assert.Null(reopened.Read(other));
        foreach (var identity in new[] { new AtlasIdentity("local", "two", "first"), new AtlasIdentity("local", "one", "second") })
        {
            using var isolated = new AtlasStore(root, identity);
            Assert.Null(isolated.Read(edge));
        }
    }

    [Fact]
    public void ForeignDatabaseIsRejectedWithoutSchemaChanges()
    {
        using (var store = new AtlasStore(root, id)) { }
        Execute("DROP TABLE atlas; DROP TABLE chunks; CREATE TABLE foreign_data(v)");
        string path = Directory.GetFiles(root, "*.db").Single();
        var bytes = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => new AtlasStore(root, id));
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void PartialObservationSurvivesReloadAndKeepsPreviousDeposits()
    {
        using var store = new AtlasStore(root, id);
        var first = new Surface();
        first.Skip(1);
        first.Materials[0] = Deposit.Clay;
        store.Commit([new(edge, 1, first.Draw())]);
        var second = new Surface();
        second.Skip(0);
        var merged = store.Resolve(edge, second.Draw());
        Assert.False(merged.Incomplete);
        Assert.Equal(Deposit.Clay, merged.Deposits.Span[0]);
        store.Commit([new(edge, 2, merged)]);
        Assert.False(store.Read(edge)!.Incomplete);
    }

    [Fact]
    public void IncrementalScanFindsEmptyAndDamagedRowsAndRepairPreservesNeighbours()
    {
        using var store = new AtlasStore(root, id);
        var good = new ChunkAddress(1, 8);
        store.Commit([new(edge, 1, Sample(2)), new(other, 1, Sample(3)), new(good, 1, Sample(4))]);
        Execute("UPDATE chunks SET payload=zeroblob(0) WHERE x=-1; UPDATE chunks SET digest=zeroblob(32) WHERE x=0");
        var scan = new TerrainRepair();
        var damaged = new List<ChunkAddress>();
        while (!scan.Complete) scan.Step(store, damaged.Add, 1);
        Assert.Equal(3, scan.Checked);
        Assert.Equal(new[] { edge, other }, damaged);
        Assert.Equal(1, scan.Empty);
        Assert.Equal(4, store.Read(good)!.Pixels.Span[0]);
        Assert.Throws<InvalidDataException>(() => store.Read(edge));
        store.Commit(damaged.Select(a => new ChunkWrite(a, 2, Sample(7))));
        scan = new TerrainRepair();
        scan.Step(store, _ => Assert.Fail("Repair failed"), 64);
        Assert.True(scan.Complete);
        Assert.Equal(7, store.Read(edge)!.Pixels.Span[0]);
        Assert.Equal(4, store.Read(good)!.Pixels.Span[0]);
    }

    [Fact]
    public void SectionSkipsCachedAndSeparatesDamageFromMissing()
    {
        using var store = new AtlasStore(root, id);
        store.Commit([new(other, 1, Sample(3)), new(new(1,8), 1, Sample(4)), new(new(2,8), 1, Sample(5))]);
        Execute("UPDATE chunks SET payload=zeroblob(0) WHERE x=1");
        var images = new List<ChunkAddress>();
        var damaged = new List<ChunkAddress>();
        var absent = store.ReadSection(0, 8, 0b1110, (a, _) => images.Add(a), damaged.Add);
        Assert.Equal(8UL, absent);
        Assert.Equal(new(1,8), Assert.Single(damaged));
        Assert.Equal(new(2,8), Assert.Single(images));
    }

    [Fact]
    public void DamagedRecordIsIsolatedAndRepairable()
    {
        using var store = new AtlasStore(root, id);
        store.Commit([new(edge, 1, Sample(2)), new(other, 1, ChunkImage.Import(new int[1024]))]);
        Execute("UPDATE chunks SET payload=zeroblob(length(payload)) WHERE x=-1");
        Assert.Throws<InvalidDataException>(() => store.Read(edge));
        Assert.Equal(Coverage.Imported, store.Read(other)!.Coverage);
        Assert.Equal(1, store.Commit([new(edge, 2, Sample(2))]));
        Assert.Equal(Coverage.Observed, store.Read(edge)!.Coverage);
    }

    [Fact]
    public void FullDatabaseRollsBackWholeBatchAndRetainsItUntilConfirmed()
    {
        using (var seed = new AtlasStore(root, id, AtlasFormat.Bitmap))
            seed.Commit([new(edge, 1, Sample(1))]);
        var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(root, id.Key + ".db"), Pooling = false
        }.ToString());
        using var store = new AtlasStore(db, Convert.FromHexString(id.Key), AtlasFormat.Bitmap);
        using var limit = db.CreateCommand();
        limit.CommandText = "PRAGMA max_page_count=1";
        limit.ExecuteScalar();
        var writes = new TerrainWrites(store);
        writes.Snapshots.Enqueue((edge, new Surface()));
        writes.Snapshots.Enqueue((other, new Surface()));
        void Save(List<ChunkWrite> batch) => store.Commit(batch);
        writes.RequestSave();
        var failure = Assert.Throws<SqliteException>(() => writes.Process(_ => { }, Save));
        Assert.Equal(13, failure.SqliteErrorCode);
        Assert.Equal(1, store.Read(edge)!.Pixels.Span[0]);
        Assert.Null(store.Read(other));
        Assert.Equal(2, writes.Remaining);
        int attempts = 0;
        writes.Finish(batch =>
        {
            if (++attempts == 2)
            {
                limit.CommandText = "PRAGMA max_page_count=1000";
                limit.ExecuteScalar();
            }
            Save(batch);
        });
        Assert.Equal(2, attempts);
        Assert.Equal(0, writes.Remaining);
        Assert.Equal(new Surface().Draw().Pixels.Span[0], store.Read(edge)!.Pixels.Span[0]);
        Assert.NotNull(store.Read(other));
    }

    [Fact]
    public void UnchangedExitLeavesDatabaseBytesAndWriteTimeIntact()
    {
        using (var seed = new AtlasStore(root, id))
            seed.Commit([new(edge, 1, Sample(7))]);
        var file = Path.Combine(root, id.Key + ".db");
        var before = File.ReadAllBytes(file);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-1));
        var stamp = File.GetLastWriteTimeUtc(file);
        using (var store = new AtlasStore(root, id))
        {
            Assert.Equal(0, store.Commit([new(edge, 2, Sample(7))]));
            Assert.Equal(0, store.Commit([new(edge, 1, Sample(8))]));
            new TerrainWrites(store).Finish(_ => Assert.Fail("Unexpected final write"));
        }
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(file));
        Assert.Equal(before, File.ReadAllBytes(file));
    }

    [Fact]
    public void InterruptedTransactionLeavesOnlyConfirmedDataOnReopen()
    {
        using (var store = new AtlasStore(root, id))
        {
            store.Commit([new(edge, 1, Sample(1))]);
            Execute("CREATE TRIGGER stop BEFORE INSERT ON chunks WHEN NEW.x=0 BEGIN SELECT RAISE(ROLLBACK,'interrupt'); END");
            Assert.Throws<SqliteException>(() => store.Commit([new(edge, 2, Sample(2)), new(other, 1, Sample(3))]));
        }
        using var reopened = new AtlasStore(root, id);
        Assert.Equal(1, reopened.Read(edge)!.Pixels.Span[0]);
        Assert.Null(reopened.Read(other));
    }

    [Fact]
    public void ShutdownRetriesInterruptedBatchOnceThenDrainsAndSkipsEmptyExit()
    {
        using var store = new AtlasStore(root, id);
        var writes = new TerrainWrites(store);
        for (int i = 0; i < 17; i++) writes.Snapshots.Enqueue((new(i, 8), new Surface()));
        int attempts = 0;
        writes.Finish(batch =>
        {
            if (++attempts == 1) throw new IOException();
            Assert.Equal(attempts == 2 ? 16 : 1, store.Commit(batch));
        });
        Assert.Equal(3, attempts);
        Assert.Equal(0, writes.Remaining);
        writes.Finish(_ => Assert.Fail("Nothing to save"));
        Assert.Equal(17, store.Inspect(null, 20).Count());
    }

    [Fact]
    public void PersistentFailureStopsRetryingAndLeavesUnconfirmedWritesPending()
    {
        using var store = new AtlasStore(root, id);
        var writes = new TerrainWrites(store);
        writes.Snapshots.Enqueue((edge, new Surface()));
        int attempts = 0;
        Assert.Throws<IOException>(() => writes.Finish(_ => { attempts++; throw new IOException(); }));
        Assert.Equal(2, attempts);
        Assert.Equal(1, writes.Remaining);
        Assert.Null(store.Read(edge));
    }

    [Fact]
    public void FailedBatchLeavesLastCommittedStateAndCanRetry()
    {
        using var store = new AtlasStore(root, id);
        store.Commit([new(edge, 1, Sample(1))]);
        Execute("CREATE TRIGGER stop BEFORE INSERT ON chunks WHEN NEW.x=0 BEGIN SELECT RAISE(ABORT,'disk full'); END");
        ChunkWrite[] batch = [new(edge, 2, Sample(2)), new(other, 1, Sample(3))];
        Assert.Throws<SqliteException>(() => store.Commit(batch));
        Assert.Equal(1, store.Read(edge)!.Pixels.Span[0]);
        Assert.Null(store.Read(other));
        Execute("DROP TRIGGER stop");
        Assert.Equal(2, store.Commit(batch));
    }

    private void Execute(string sql)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Directory.GetFiles(root, "*.db").Single(), Pooling = false
        }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose() => Directory.Delete(root, true);
}
