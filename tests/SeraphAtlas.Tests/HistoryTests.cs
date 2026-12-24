using Microsoft.Data.Sqlite;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;
using Xunit;

namespace SeraphAtlas.Tests;

public sealed class HistoryTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("atlas-history-").FullName;
    private readonly AtlasIdentity owner = new("local", "a", "one");

    [Fact]
    public void TranslocatorDiscoveryDoesNotStoreUnvisitedDestinations()
    {
        var path = Path.Combine(root, owner.Key + ".translocators");
        var map = TranslocatorNetwork.Load(path);
        Gate a = new(1, 20, 3), b = new(401, 40, 503);
        Assert.True(map.Observe(a, b));
        Assert.False(map.Observe(a, b));
        map.Save(path);
        Assert.Equal(21, new FileInfo(path).Length);
        map = TranslocatorNetwork.Load(path);
        Assert.Equal(a, Assert.Single(map.Sites));
        Assert.Null(map.Destination(a));
        Assert.True(map.Observe(b, a));
        map.Save(path);
        map = TranslocatorNetwork.Load(path);
        Assert.Equal(b, map.Destination(a));
        Assert.Equal(a, map.Destination(b));
        Assert.False(map.Observe(a, b));
        Assert.Empty(TranslocatorNetwork.Load(Path.Combine(root, "other.translocators")).Sites);
    }

    [Fact]
    public void TranslocatorCorrectionsRemoveStaleLinksInBothDirections()
    {
        var map = new TranslocatorNetwork();
        Gate a = new(1, 20, 3), b = new(1, 40, 3), c = new(-500, 15, -600);
        map.Observe(a, null);
        map.Observe(b, a);
        Assert.Equal(b, map.Destination(a));
        map.Observe(c, b);
        Assert.Null(map.Destination(a));
        Assert.Equal(c, map.Destination(b));
        map.Observe(b, b);
        Assert.Null(map.Destination(b));
        Assert.Null(map.Destination(c));
    }

    [Fact]
    public void TruncatedTranslocatorRecordsCannotCreatePhantomLinks()
    {
        var path = Path.Combine(root, "broken.translocators");
        File.WriteAllBytes(path, [.. "STL1"u8, 1, 0, 0, 0, 2]);
        Assert.Throws<EndOfStreamException>(() => TranslocatorNetwork.Load(path));
    }

    private string Fixture(int length)
    {
        string path = Path.Combine(root, "copy.db");
        using var db = new SqliteConnection($"Data Source={path};Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "CREATE TABLE mappiece(position INTEGER PRIMARY KEY,data BLOB); INSERT INTO mappiece VALUES($pos,$data)";
        command.Parameters.AddWithValue("$pos", (long)new FastVec2i(7, 11).ToChunkIndex());
        command.Parameters.AddWithValue("$data", SerializerUtil.Serialize(new MapPieceDB
        {
            Pixels = Enumerable.Range(0, length).ToArray()
        }));
        command.ExecuteNonQuery();
        return path;
    }

    [Fact]
    public void RestartDiscardsOnlyRecognizedInterruptedBackupFiles()
    {
        string path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        var folder = Path.Combine(root, owner.Key + ".pending");
        string part = Path.Combine(folder, owner.Key + ".backup." + Guid.NewGuid().ToString("N"));
        string copy = Path.Combine(folder, "atlas-" + Guid.NewGuid().ToString("N") + ".db");
        string[] interrupted = [part, part + ".verify", part + ".verify." + Guid.NewGuid().ToString("N"),
            copy, copy + "-wal", copy + "-shm", copy + "." + Guid.NewGuid().ToString("N")];
        foreach (var file in interrupted) File.WriteAllText(file, "partial");
        File.WriteAllText(part + ".notes", "keep");
        using var store = new AtlasMigration(root, owner, path).Open();
        Assert.NotNull(store);
        var active = Path.Combine(root, owner.Key + ".active");
        foreach (var file in interrupted) Assert.False(File.Exists(Path.Combine(active, Path.GetFileName(file))));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(active, Path.GetFileName(part) + ".notes")));
        Assert.Single(Directory.GetFiles(active, "*.backup"));
    }

    [Fact]
    public void QueuedReturnRechecksExternalChangesAndKeepsAtlasReadable()
    {
        var path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        Assert.NotNull(migration.BackupDate);
        migration.RequestReturn();
        File.AppendAllText(path, "new exploration");
        var external = File.ReadAllBytes(path);
        var restart = new AtlasMigration(root, owner, path);
        using var atlas = restart.Open();
        Assert.Equal(Coverage.Imported, atlas!.Read(new(7, 11))!.Coverage);
        Assert.IsType<InvalidDataException>(restart.ReturnError);
        Assert.True(restart.ReturnPending);
        Assert.False(restart.HasReturned);
        Assert.Equal(external, File.ReadAllBytes(path));
    }

    [Fact]
    public void QueuedReturnSurvivesInterruptedRestoreAndBlockedArchive()
    {
        string path = Fixture(1024);
        byte[] original = File.ReadAllBytes(path);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        string active = Path.Combine(root, owner.Key + ".active");
        string draft = Path.Combine(active, "return." + Guid.NewGuid().ToString("N"));
        File.WriteAllText(draft, owner.Key);
        using (var store = migration.Open()) Assert.NotNull(store);
        Assert.False(File.Exists(draft));
        migration.RequestReturn();
        Assert.False(migration.HasReturned);
        File.Delete(path);
        var partial = "atlas-" + Guid.NewGuid().ToString("N") + ".db." + Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(active, partial), "unfinished");
        string archive = Path.Combine(root, owner.Key + ".returned");
        File.WriteAllText(archive, "blocked");
        var blocked = new AtlasMigration(root, owner, path);
        using (var store = blocked.Open()) Assert.NotNull(store);
        Assert.IsAssignableFrom<IOException>(blocked.ReturnError);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.True(Directory.Exists(active));
        Assert.Equal("blocked", File.ReadAllText(archive));
        File.Delete(archive);
        var restored = File.GetLastWriteTimeUtc(path);
        Assert.Null(new AtlasMigration(root, owner, path).Open());
        Assert.True(migration.HasReturned);
        Assert.Equal(restored, File.GetLastWriteTimeUtc(path));
        Assert.False(File.Exists(Path.Combine(archive, partial)));
    }

    [Fact]
    public void InterruptedPublicationResumesWithoutReplacingTheBackup()
    {
        string path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        string active = Path.Combine(root, owner.Key + ".active");
        File.WriteAllText(active, "blocked");
        Assert.ThrowsAny<IOException>(() => migration.Open());
        var backup = Assert.Single(Directory.GetFiles(root, "*.backup", SearchOption.AllDirectories));
        var stamp = File.GetLastWriteTimeUtc(backup);
        File.Delete(active);
        using var store = new AtlasMigration(root, owner, path).Open();
        Assert.NotNull(store);
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(Path.Combine(active, Path.GetFileName(backup))));
    }

    [Fact]
    public void EmptyInterruptedConsentCanBeDeclinedOrConfirmedAgain()
    {
        var path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        Directory.CreateDirectory(Path.Combine(root, owner.Key + ".pending"));
        Assert.Null(migration.Open());
        Assert.Empty(Directory.GetFiles(root, "*.backup", SearchOption.AllDirectories));
        migration.Confirm();
        using var store = migration.Open();
        Assert.NotNull(store);
    }

    [Fact]
    public void ConflictingStatesNeverSelectOneSilently()
    {
        var migration = new AtlasMigration(root, owner, Fixture(1024));
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        var pending = Directory.CreateDirectory(Path.Combine(root, owner.Key + ".pending"));
        File.WriteAllText(Path.Combine(pending.FullName, "consent"), owner.Key);
        Assert.Throws<InvalidDataException>(() => { using var store = migration.Open(); });
    }

    [Fact]
    public void ReturnRestoresOriginalAfterInterruptedConversionAndKeepsAtlas()
    {
        string path = TwoChunks();
        var original = File.ReadAllBytes(path);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        string pending = Path.Combine(root, owner.Key + ".pending");
        Assert.False(new TrialConversion(pending, owner).Run(path, true, 1));
        File.WriteAllText(Path.Combine(pending, "verified"), "partial");
        using (var store = new AtlasMigration(root, owner, path).Open())
            Assert.Equal(Coverage.Imported, store!.Read(new(8, 11))!.Coverage);
        Assert.False(migration.ReturnToVanilla(false));
        using (var store = migration.Open()) Assert.NotNull(store);
        File.Delete(path);
        Assert.True(migration.ReturnToVanilla(true));
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Null(new AtlasMigration(root, owner, path).Open());
        Assert.Single(Directory.GetFiles(root, "map.db", SearchOption.AllDirectories));
        Assert.Single(Directory.GetFiles(root, "*.backup", SearchOption.AllDirectories));
        Assert.Equal(2, VanillaCopy.Read(path, owner, owner.Key).Count());
    }

    [Theory]
    [InlineData("source")]
    [InlineData("-wal")]
    [InlineData("-journal")]
    [InlineData("backup")]
    [InlineData("missing")]
    [InlineData("verified")]
    public void FailedReturnPreservesActiveDirectoryAndExternalFiles(string fault)
    {
        string path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        string active = Path.Combine(root, owner.Key + ".active");
        string backup = Assert.Single(Directory.GetFiles(active, "*.backup"));
        string changed = fault switch
        {
            "backup" or "missing" => backup,
            "verified" => Path.Combine(active, "verified"),
            "source" => path,
            _ => path + fault
        };
        if (fault == "missing") File.Delete(changed);
        else File.AppendAllText(changed, "external");
        var before = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => migration.ReturnToVanilla(true));
        Assert.True(Directory.Exists(active));
        Assert.Equal(before, File.ReadAllBytes(path));
        if (fault != "missing") Assert.True(File.Exists(changed));
    }

    [Fact]
    public void RepeatedReturnAfterRestorationKeepsExistingVanillaFile()
    {
        string path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        var stamp = File.GetLastWriteTimeUtc(path);
        Assert.True(migration.ReturnToVanilla(true));
        Assert.False(migration.ReturnToVanilla(true));
        Assert.True(new AtlasMigration(root, owner, path).HasReturned);
        Assert.Throws<InvalidOperationException>(() => migration.Confirm());
        Assert.Equal(stamp, File.GetLastWriteTimeUtc(path));
        Assert.Null(migration.Open());
    }

    [Fact]
    public void ChangedReceiptCannotPublishRestoredFileWhenOriginalIsMissing()
    {
        var path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        File.Delete(path);
        string receipt = Assert.Single(Directory.GetFiles(root, "verified", SearchOption.AllDirectories));
        byte[] bytes = File.ReadAllBytes(receipt);
        bytes[0] ^= 1;
        File.WriteAllBytes(receipt, bytes);
        Assert.Throws<InvalidDataException>(() => migration.ReturnToVanilla(true));
        Assert.False(File.Exists(path));
        Assert.False(migration.HasReturned);
        Assert.True(migration.HasState);
    }

    [Fact]
    public void NewWorldNeedsExplicitConsentAndNeverRestoresOverAnExternalMap()
    {
        string path = Path.Combine(root, "absent.db");
        var migration = new AtlasMigration(root, owner, path);
        Assert.Throws<InvalidOperationException>(() => migration.Confirm());
        migration.ConfirmNewWorld();
        using (var store = migration.Open()) Assert.NotNull(store);
        File.WriteAllText(path, "external");
        Assert.Throws<InvalidDataException>(() => migration.ReturnToVanilla(true));
        Assert.Equal("external", File.ReadAllText(path));
        File.Delete(path);
        using (var store = new AtlasMigration(root, owner, path).Open()) Assert.NotNull(store);
        Assert.True(migration.ReturnToVanilla(true));
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(root, "*.backup", SearchOption.AllDirectories));
        Assert.Null(migration.Open());
    }

    [Fact]
    public void DeepTrialMigrationReopensWithoutRepeatingTheOwnerInTheFileName()
    {
        string deep = Path.Combine(root, new string('t', Math.Max(1, 129-root.Length)));
        var migration = new AtlasMigration(deep, owner, Fixture(1024));
        migration.Confirm();
        using (var first = migration.Open()) Assert.NotNull(first);
        using (var again = migration.Open())
            Assert.Equal(Coverage.Imported, again!.Read(new(7,11))!.Coverage);
        var file = Assert.Single(Directory.GetFiles(deep, "map.db", SearchOption.AllDirectories));
        Assert.True((file + "-journal").Length < 260);
    }

    [Fact]
    public void ExistingOwnerNamedStoreIsReusedAndConflictsAreRejected()
    {
        var migration = new AtlasMigration(root, owner, Fixture(1024));
        migration.Confirm();
        using (var store = migration.Open()) Assert.NotNull(store);
        var file = Assert.Single(Directory.GetFiles(root, "map.db", SearchOption.AllDirectories));
        File.Move(file, Path.Combine(Path.GetDirectoryName(file)!, owner.Key + ".db"));
        using (var again = migration.Open())
            Assert.Equal(Coverage.Imported, again!.Read(new(7,11))!.Coverage);
        Assert.False(File.Exists(file));
        File.WriteAllText(file, "other");
        Assert.Throws<InvalidDataException>(() => migration.Open());
    }

    [Fact]
    public void ConsentIsScopedAndActivationRetainsOneVerifiedBackup()
    {
        var path = Fixture(1024);
        var migration = new AtlasMigration(root, owner, path);
        Assert.Null(migration.Open());
        Assert.Single(Directory.GetFiles(root));
        migration.Confirm();
        Assert.Null(new AtlasMigration(root, new("local", "a", "two"), path).Open());
        Assert.Empty(Directory.GetFiles(root, "*.backup", SearchOption.AllDirectories));
        var before = File.ReadAllBytes(path);
        using (var store = migration.Open())
            Assert.Equal(Coverage.Imported, store!.Read(new(7, 11))!.Coverage);
        var backup = Assert.Single(Directory.GetFiles(root, "*.backup", SearchOption.AllDirectories));
        var bytes = File.ReadAllBytes(backup);
        using (var again = migration.Open()) Assert.NotNull(again);
        Assert.Equal(bytes, File.ReadAllBytes(backup));
        Assert.Equal(before, File.ReadAllBytes(path));
        File.AppendAllText(path, "changed");
        Assert.Throws<InvalidDataException>(() => migration.Open());
        File.WriteAllBytes(path, before);
        File.AppendAllText(backup, "damage");
        Assert.Throws<InvalidDataException>(() => migration.Open());
    }

    [Fact]
    public void InvalidHistoryNeverPublishesOrOverwritesVanilla()
    {
        var path = Fixture(17);
        var migration = new AtlasMigration(root, owner, path);
        migration.Confirm();
        var before = File.ReadAllBytes(path);
        Assert.Throws<InvalidDataException>(() => migration.Open());
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.False(Directory.Exists(Path.Combine(root, owner.Key + ".active")));
    }

    [Fact]
    public void OptionalLocalSnapshotRoundTrip()
    {
        string path = Path.Combine(root, "copy.db");
        if (Environment.GetEnvironmentVariable("ATLAS_TEST_SNAPSHOT") is { } snapshot)
        {
            using var source = File.Open(snapshot, FileMode.Open, FileAccess.Read, FileShare.None);
            Assert.False(File.Exists(snapshot + "-wal") || File.Exists(snapshot + "-journal"));
            using var copy = File.Create(path);
            source.CopyTo(copy);
        }
        else Fixture(1024);
        var deep = Path.Combine(root, new string('t', Math.Max(1, 129-root.Length)));
        var migration = new AtlasMigration(deep, owner, path);
        migration.Confirm();
        // Reading a WAL-mode copy can create sidecars. Keep the migration source closed.
        var comparison = Path.Combine(root, "comparison.db");
        File.Copy(path, comparison);
        var addresses = new List<ChunkAddress>();
        using (var store = migration.Open())
        {
            Assert.NotNull(store);
            foreach (var item in VanillaCopy.Read(comparison, owner, owner.Key))
            {
                var image = store.Read(item.Address);
                Assert.NotNull(image);
                Assert.Equal(Coverage.Imported, image.Coverage);
                Assert.True(item.Image.Pixels.Span.SequenceEqual(image.Pixels.Span));
                addresses.Add(item.Address);
            }
        }
        int count = addresses.Count;
        Assert.True(count > 0);
        var atlas = Assert.Single(Directory.GetFiles(root, "map.db", SearchOption.AllDirectories));
        using (var again = migration.Open()) Assert.NotNull(again!.Read(addresses[0]));
        if (Environment.GetEnvironmentVariable("ATLAS_TEST_SNAPSHOT") != null)
            CompareReads(atlas, addresses);
        MeasureCopy(path, "Vanilla", "SELECT count(*),sum(length(data)) FROM mappiece", count);
        MeasureCopy(atlas, "Atlas", "SELECT count(*),sum(length(payload)+length(digest)) FROM chunks", count);
    }

    private void CompareReads(string atlas, List<ChunkAddress> addresses)
    {
        using var store = new AtlasStore(atlas, Convert.FromHexString(owner.Key), null);
        int count = addresses.Count;
        var pages = addresses.Select(a => a.Page(256)).Distinct().ToArray();
        double Run(bool batch)
        {
            int found = 0;
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            if (batch)
            {
                foreach (var page in pages)
                    store.ReadSection(page.X * 8, page.Z * 8, ulong.MaxValue, (_, _) => found++,
                        _ => Assert.Fail("Invalid migrated chunk"));
            }
            else
            {
                foreach (var address in addresses)
                    if (store.Read(address) != null) found++;
            }
            var ms = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.Equal(count, found);
            return ms;
        }
        Run(false);
        Run(true);
        var single = new double[21];
        var grouped = new double[21];
        for (int i = 0; i < single.Length; i++)
        {
            if (i % 2 == 0) single[i] = Run(false);
            grouped[i] = Run(true);
            if (i % 2 != 0) single[i] = Run(false);
        }
        Array.Sort(single);
        Array.Sort(grouped);
        Console.WriteLine($"Pages={pages.Length}, single median/p95 ms={single[10]:F2}/{single[19]:F2}, grouped={grouped[10]:F2}/{grouped[19]:F2}");
        if (pages.Length <= 16) CompareRepaint(store, addresses);
        CompareZoom(store, addresses[count / 2]);
    }

    private static void CompareRepaint(AtlasStore store, List<ChunkAddress> addresses)
    {
        var cache = new RecentTerrain(16);
        var sections = addresses.GroupBy(a => (X: a.X & ~7, Z: a.Z & ~7))
            .Select(g => (g.Key.X, g.Key.Z, Mask: g.Aggregate(0UL,
                (bits, a) => bits | 1UL << ((a.Z & 7) * 8 + (a.X & 7))))).ToArray();
        var hits = new Queue<(ChunkAddress Address, ChunkImage Image)>();
        foreach (var s in sections)
            store.ReadSection(s.X, s.Z, s.Mask, cache.Remember, _ => Assert.Fail("Invalid source"));
        var direct = new double[21];
        var cached = new double[21];
        AtlasPage[] Paint(bool reuse, out double ms)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            var result = new AtlasPage[sections.Length];
            var tint = new Tint(false, false, 0, true);
            for (int i = 0; i < sections.Length; i++)
            {
                var s = sections[i];
                var page = result[i] = new(256);
                if (!reuse)
                    store.ReadSection(s.X, s.Z, s.Mask, (a, image) => page.Apply(a, image, tint),
                        _ => Assert.Fail("Invalid source"));
                else
                {
                    Assert.Equal(0UL, cache.TakeHits(s.X, s.Z, s.Mask, hits));
                    while (hits.TryDequeue(out var hit)) page.Apply(hit.Address, hit.Image, tint);
                }
            }
            ms = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            return result;
        }
        Paint(false, out _);
        Paint(true, out _);
        for (int i = 0; i < direct.Length; i++)
        {
            bool first = i % 2 == 0;
            var a = Paint(first, out (first ? cached : direct)[i]);
            var b = Paint(!first, out (first ? direct : cached)[i]);
            for (int j = 0; j < a.Length; j++) Assert.Equal(a[j].Pixels, b[j].Pixels);
        }
        Array.Sort(direct);
        Array.Sort(cached);
        Console.WriteLine($"Sepia CPU median/p95 ms: SQL={direct[10]:F3}/{direct[19]:F3}, cached={cached[10]:F3}/{cached[19]:F3}, hits={addresses.Count}");
    }

    private static void CompareZoom(AtlasStore store, ChunkAddress center)
    {
        var cache = new ZoomCache<AtlasPage>(128, (_, _, span) => new(256, span / 256), _ => { });
        var gaps = new KnownGaps();
        int cx = center.X * 32, cz = center.Z * 32;
        var overview = TerrainView.From(cx - 2400, cz - 1600, cx + 2400, cz + 1600);
        var detail = TerrainView.From(cx - 300, cz - 200, cx + 300, cz + 200);
        Assert.NotEqual(overview.Size, detail.Size);
        int Load(TerrainView view)
        {
            cache.SetView(view);
            int reads = 0;
            foreach (var job in view.SectionsToLoad((x, z) =>
                cache.Find(new(x, z), view.Size)?.Covered(x, z) ?? 0))
            {
                ulong mask = gaps.ToRead(job.X, job.Z, job.Missing);
                if (mask == 0) continue;
                reads++;
                var missing = store.ReadSection(job.X, job.Z, mask,
                    (key, image) => cache.Get(key)!.Apply(key, image), _ => Assert.Fail("Invalid zoom chunk"));
                if (missing != 0) gaps.Remember(job.X, job.Z, missing);
            }
            return reads;
        }
        long begin = System.Diagnostics.Stopwatch.GetTimestamp();
        int cold = Load(overview);
        double coldMs = System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        Assert.True(cold > 0);
        var times = new double[21];
        for (int i = 0; i < times.Length; i++)
        {
            Load(detail);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            int reads = Load(overview);
            times[i] = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.Equal(0, reads);
        }
        Array.Sort(times);
        Console.WriteLine($"Zoom 25%: cold reads={cold}, repeat reads=0, CPU median/p95 ms={times[10]:F3}/{times[19]:F3}, pages={cache.Count}");
        cache.Clear();
        gaps = new KnownGaps();
        var scan = new OverviewScan(center);
        var repair = new TerrainRepair();
        begin = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!repair.Complete)
            repair.Step(store, _ => Assert.Fail("Unexpected damage"), 64, (key, image) =>
            {
                if (scan.Include(key)) cache.Prepare(key, 512)?.Apply(key, image, new(true, true, 40));
            });
        scan.Publish(gaps);
        double scanMs = System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        int buffers = cache.SumBuffers(p => p.BufferBytes);
        begin = System.Diagnostics.Stopwatch.GetTimestamp();
        int preparedReads = Load(overview);
        double preparedMs = System.Diagnostics.Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
        Assert.Equal(0, preparedReads);
        Assert.True(buffers > 0);
        Console.WriteLine($"First overview: cold={coldMs:F2} ms, scan+prepare={scanMs:F2} ms, after scan={preparedMs:F3} ms, reads={preparedReads}, pages={cache.Count}, buffers={buffers} B");
    }

    [Fact]
    public void OptionalLocalFootprint()
    {
        if (Environment.GetEnvironmentVariable("ATLAS_TEST_FOOTPRINT") is not { } path) return;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT x,z FROM chunks ORDER BY x,z";
        using var rows = command.ExecuteReader();
        var keys = new List<ChunkAddress>();
        while (rows.Read()) keys.Add(new(rows.GetInt32(0), rows.GetInt32(1)));
        // Only the layout is real. Generate independent records under the test identity.
        var image = new Surface().Draw();
        using var store = new AtlasStore(root, owner);
        foreach (var batch in keys.Chunk(128))
            store.Commit(batch.Select(key => new ChunkWrite(key, 1, image)));
        var center = new ChunkAddress(keys[keys.Count / 2].X, keys.Select(k => k.Z).Order().ElementAt(keys.Count / 2));
        CompareZoom(store, center);
    }

    private static void MeasureCopy(string path, string name, string query, int count)
    {
        long blobs;
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder
               { DataSource = path, Pooling = false, Mode = SqliteOpenMode.ReadWrite }.ToString()))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = "PRAGMA journal_mode=DELETE; PRAGMA page_size=4096; VACUUM;";
            command.ExecuteNonQuery();
            command.CommandText = "PRAGMA page_size";
            Assert.Equal(4096L, (long)command.ExecuteScalar()!);
            command.CommandText = query;
            using var row = command.ExecuteReader();
            Assert.True(row.Read());
            Assert.Equal(count, row.GetInt32(0));
            blobs = row.GetInt64(1);
        }
        long bytes = new FileInfo(path).Length;
        Assert.InRange(blobs, 1L, bytes);
        Console.WriteLine($"{name}: N={count}, DB={bytes}, BLOB={blobs}, DB B/chunk={(double)bytes/count:F2}, BLOB B/chunk={(double)blobs/count:F2}");
    }

    [Fact]
    public void CopyRetainsOrientationAndCoverage()
    {
        string path = Fixture(1024);
        byte[] before = File.ReadAllBytes(path);
        var item = Assert.Single(VanillaCopy.Read(path, owner, owner.Key));
        Assert.Equal(new(7,11), item.Address);
        Assert.Equal(32, item.Image.Pixels.Span[32]);
        Assert.Equal(1, item.Image.Pixels.Span[1]);
        Assert.Equal(Coverage.Imported, item.Image.Coverage);
        Assert.Empty(item.Image.Deposits.ToArray());
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    private string TwoChunks()
    {
        string path = Fixture(1024);
        using (var db = new SqliteConnection($"Data Source={path};Pooling=False"))
        {
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "INSERT INTO mappiece SELECT position+1,data FROM mappiece";
            cmd.ExecuteNonQuery();
        }
        return path;
    }

    [Fact]
    public void InterruptedConversionResumesFromFixedBackupAndCannotActivate()
    {
        string path = TwoChunks();
        var conversion = new TrialConversion(root, owner);
        Assert.False(conversion.Run(path, false, 1));
        Assert.Single(Directory.GetFiles(root));
        Assert.False(conversion.Run(path, true, 1));
        Assert.True(conversion.Run(path, true, 1));
        Assert.Single(Directory.GetFiles(root, "*.backup"));
        Assert.True(File.Exists(path));
        using (var store = new AtlasStore(TrialConversion.StorePath(root, owner), Convert.FromHexString(owner.Key), null))
        {
            Assert.Equal(AtlasFormat.Lz4, store.Format);
            Assert.Equal(Coverage.Imported, store.Read(new(8,11))!.Coverage);
            Assert.Equal(Coverage.Imported, store.Read(new(7,11))!.Coverage);
        }
        File.AppendAllText(path, "changed");
        Assert.Throws<InvalidDataException>(() => conversion.Run(path, true, 1));
    }

    [Fact]
    public void RejectsAmbiguousOrMalformedHistory()
    {
        string path = Fixture(17);
        Assert.Throws<InvalidDataException>(() => VanillaCopy.Read(path, owner, "").ToArray());
        Assert.Throws<InvalidDataException>(() => VanillaCopy.Read(path, owner, owner.Key).ToArray());
    }

    public void Dispose() => Directory.Delete(root, true);
}
