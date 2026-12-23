using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Xunit;

namespace SeraphAtlas.Tests;

public sealed class FormatTests
{
    [Fact]
    public void OptionalFormatTrial()
    {
        if (Environment.GetEnvironmentVariable("ATLAS_FORMAT_DIR") is not { } root) return;
        string baseline = Path.Combine(root, "baseline.db");
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = baseline, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open();
        using var sql = db.CreateCommand();
        sql.CommandText = "SELECT owner FROM atlas WHERE version=1";
        var owner = (byte[])sql.ExecuteScalar()!;
        var temp = Directory.CreateTempSubdirectory("atlas-formats-");
        try
        {
            var source = Path.Combine(temp.FullName, "copy.db");
            File.Copy(baseline, source);
            using var input = new AtlasStore(source, owner, AtlasFormat.Bitmap);
            var entries = input.Inspect(null, int.MaxValue)
                .Select(row => new ChunkWrite(row.Address, 1, row.Image ?? throw new InvalidDataException())).ToArray();
            Assert.NotEmpty(entries);
            foreach (var format in Enum.GetValues<AtlasFormat>())
            {
                string name = format.ToString().ToLowerInvariant();
                string path = Path.Combine(temp.FullName, name + ".db");
                var writes = new List<double>();
                using (var output = new AtlasStore(path, owner, format))
                {
                    foreach (var batch in entries.Chunk(16))
                    {
                        long start = Stopwatch.GetTimestamp();
                        int n = output.Commit(batch);
                        if (n == 16 || entries.Length < 16) writes.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                        Assert.Equal(batch.Length, n);
                    }
                }
                using (var compact = new SqliteConnection($"Data Source={path};Pooling=False"))
                {
                    compact.Open();
                    using var command = compact.CreateCommand();
                    command.CommandText = "VACUUM";
                    command.ExecuteNonQuery();
                    command.CommandText = "PRAGMA page_size";
                    Assert.Equal(4096L, command.ExecuteScalar());
                    command.CommandText = "SELECT sum(length(payload)) FROM chunks";
                    Console.WriteLine($"{name}: bytes={new FileInfo(path).Length}, payload={command.ExecuteScalar()}");
                }
                using (var check = new AtlasStore(path, owner, format))
                {
                    var scans = new List<double>();
                    for (int run = 0; run < 6; run++)
                    {
                        long start = Stopwatch.GetTimestamp();
                        var decoded = check.Inspect(null, int.MaxValue).ToArray();
                        if (run > 0) scans.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                        Assert.Equal(entries.Length, decoded.Length);
                        if (run != 0) continue;
                        for (int i = 0; i < entries.Length; i++)
                        {
                            Assert.Equal(entries[i].Address, decoded[i].Address);
                            var expected = entries[i].Image;
                            var actual = decoded[i].Image!;
                            Assert.Equal(expected.Coverage, actual.Coverage);
                            Assert.True(expected.Pixels.Span.SequenceEqual(actual.Pixels.Span));
                            Assert.True(expected.Deposits.Span.SequenceEqual(actual.Deposits.Span));
                        }
                    }
                    scans.Sort();
                    writes.Sort();
                    Console.WriteLine($"{name}: N={entries.Length}, scan median={scans[2]:F2} ms, insert16 median/p95={writes[writes.Count/2]:F3}/{writes[(int)Math.Ceiling(writes.Count*.95)-1]:F3} ms");
                }
                string verified = Path.Combine(root, name + "-verified.db");
                if (format != AtlasFormat.Bitmap && !File.Exists(verified)) File.Copy(path, verified);
            }
        }
        finally { temp.Delete(true); }
    }
}
