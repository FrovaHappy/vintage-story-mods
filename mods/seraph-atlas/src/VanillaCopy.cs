using Microsoft.Data.Sqlite;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal static class VanillaCopy
{
    // The vanilla table has no profile ID. Require independent provenance from the backup.
    public static IEnumerable<ChunkWrite> Read(string copy, AtlasIdentity target, string recordedOwner)
    {
        if (target.Key != recordedOwner || File.Exists(copy + "-wal") || File.Exists(copy + "-journal"))
            throw new InvalidDataException("Unverified vanilla snapshot.");
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = copy, Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT count(*) FROM sqlite_schema WHERE type='table' AND name='mappiece'";
        if ((long)command.ExecuteScalar()! != 1) throw new InvalidDataException("Missing vanilla map table.");
        command.CommandText = "SELECT position, substr(data,1,16385) FROM mappiece ORDER BY position";
        using var rows = command.ExecuteReader();
        while (rows.Read())
        {
            if (rows[0] is not long index || index < 0 || index >> 54 != 0 ||
                rows[1] is not byte[] { Length: > 0 and <= 16384 } payload)
                throw new InvalidDataException("Invalid vanilla map record.");
            var address = new ChunkAddress((int)(index & 0x7ffffff), (int)(index >> 27));
            var piece = SerializerUtil.Deserialize<MapPieceDB>(payload);
            if (piece?.Pixels is not { Length: ChunkAddress.Area })
                throw new InvalidDataException("Invalid vanilla map dimensions.");
            yield return new(address, 1, ChunkImage.Import(piece.Pixels));
        }
    }
}
