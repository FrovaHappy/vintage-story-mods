using Microsoft.Data.Sqlite;
using ProtoBuf;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphDiagnostics;

[ProtoContract]
public sealed class DiscoveryPacket
{
    public const string Channel = "seraphdiagnostics-discovery";
    [ProtoMember(1)] public int Sequence;
    [ProtoMember(2)] public int[] X = [];
    [ProtoMember(3)] public int[] Z = [];
}

public sealed class DiscoveryClient : ModSystem
{
    private ICoreClientAPI api = null!;
    private IClientNetworkChannel channel = null!;
    private ChunkMapLayer? layer;
    private readonly List<FastVec2i> points = new(128);
    private long listener, nextRender;
    private int sequence, loaded;
    private bool queued;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client &&
        Environment.GetEnvironmentVariable("SERAPH_DIAGNOSTICS") == "vanilla-diag" &&
        Environment.GetEnvironmentVariable("SERAPH_TRIAL") == null;

    public override void StartClientSide(ICoreClientAPI client)
    {
        if (new DirectoryInfo(GamePaths.DataPath).Name != "vanilla-sp") return;
        api = client;
        channel = client.Network.RegisterChannel(DiscoveryPacket.Channel)
            .RegisterMessageType<DiscoveryPacket>().SetMessageHandler<DiscoveryPacket>(Receive);
    }

    private void Receive(DiscoveryPacket packet)
    {
        if (!api.IsSinglePlayer) return;
        if (layer != null && packet.Sequence == sequence && packet.X.Length == 0)
            api.Logger.Warning("[SeraphDiagnostics] Map group {0}: loaded {1}/{2}, queued={3}, map open={4}",
                sequence, loaded, points.Count, queued, api.ModLoader.GetModSystem<WorldMapManager>().IsOpened);
        Stop();
        if (packet.X.Length is < 101 or > 144 || packet.X.Length != packet.Z.Length) return;
        var maps = api.ModLoader.GetModSystem<WorldMapManager>();
        if (!maps.mapAllowedClient()) return;
        layer = maps.MapLayers.OfType<ChunkMapLayer>().FirstOrDefault();
        if (layer == null) return;
        sequence = packet.Sequence;
        loaded = 0;
        for (int i = 0; i < packet.X.Length; i++) points.Add(new FastVec2i(packet.X[i], packet.Z[i]));
        nextRender = 0;
        listener = api.Event.RegisterGameTickListener(Tick, 250);
    }

    private void Tick(float dt)
    {
        if (layer == null) return;
        try
        {
            if (Persisted(layer.getMapDbFilePath()))
            {
                Stop();
                channel.SendPacket(new DiscoveryPacket { Sequence = sequence });
                return;
            }
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 5 or 6) { return; }
        catch (SqliteException e)
        {
            api.Logger.Warning("[SeraphDiagnostics] Map verification failed: SQLite {0}", e.SqliteErrorCode);
            Stop();
            return;
        }
        if (api.World.ElapsedMilliseconds < nextRender) return;
        var blocks = api.World.BlockAccessor;
        loaded = 0;
        foreach (var p in points)
        {
            if (blocks.GetMapChunk(p.X, p.Y) == null) continue;
            int y = 0;
            while (y < blocks.MapSizeY / 32 &&
                blocks.GetChunk(p.X, y, p.Y) is IClientChunk { LoadedFromServer: true }) y++;
            if (y == blocks.MapSizeY / 32) loaded++;
        }
        if (loaded != points.Count) return;
        // Requeue the entire group together so even a partial last write can reach vanilla's flush threshold.
        layer.OnMapOpenedClient();
        layer.OnViewChangedClient([], points);
        layer.OnViewChangedClient(points, []);
        queued = true;
        nextRender = api.World.ElapsedMilliseconds + 2000;
    }

    private bool Persisted(string path)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false, DefaultTimeout = 1
        }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        var names = new string[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            names[i] = "$p" + i;
            cmd.Parameters.AddWithValue(names[i], ((long)p.Y << 27) | (uint)p.X);
        }
        cmd.CommandText = $"SELECT count(*) FROM mappiece WHERE position IN ({string.Join(',', names)}) AND length(data)>0";
        return (long)cmd.ExecuteScalar()! == points.Count;
    }

    private void Stop()
    {
        if (layer == null) return;
        api.Event.UnregisterGameTickListener(listener);
        if (queued)
        {
            var dialog = api.ModLoader.GetModSystem<WorldMapManager>().worldMapDlg;
            if (dialog?.IsOpened() == true && dialog.SingleComposer?.GetElement("mapElem") is GuiElementMap map)
            {
                var bounds = map.chunkViewBoundsBefore;
                points.RemoveAll(p => p.X >= bounds.X1 && p.X <= bounds.X2 && p.Y >= bounds.Z1 && p.Y <= bounds.Z2);
            }
            layer.OnViewChangedClient([], points);
        }
        queued = false;
        points.Clear();
        layer = null;
    }

    public override void Dispose()
    {
        Stop();
        base.Dispose();
    }
}
