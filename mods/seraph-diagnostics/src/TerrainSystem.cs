using Modules.Diagnostics;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace SeraphDiagnostics;

public sealed class TerrainSystem : ModSystem
{
    private ICoreServerAPI api = null!;
    private IServerPlayer? owner;
    private TerrainPlan? plan;
    private long listener, deadline, started;
    private int requested, nextProgress;
    private IServerNetworkChannel channel = null!;
    private DiscoveryPacket? group;
    private int groupEnd, verified, sequence;
    private bool discover, waiting;
    private const string Origin = "seraphdiagnostics-tour-origin";
    private List<TourStop>? tour;
    private int stop;
    private bool moving;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Server &&
        Environment.GetEnvironmentVariable("SERAPH_DIAGNOSTICS") == "vanilla-diag" &&
        Environment.GetEnvironmentVariable("SERAPH_TRIAL") == null;

    public override void StartServerSide(ICoreServerAPI server)
    {
        if (server.Server.IsDedicated || new DirectoryInfo(GamePaths.DataPath).Name != "vanilla-sp") return;
        api = server;
        channel = server.Network.RegisterChannel(DiscoveryPacket.Channel)
            .RegisterMessageType<DiscoveryPacket>()
            .SetMessageHandler<DiscoveryPacket>((player, packet) =>
            {
                if (player != owner || !waiting || packet.Sequence != sequence) return;
                verified = groupEnd;
                if (tour != null) stop++;
                waiting = false;
                group = null;
            });
        server.ChatCommands.Create("diagterrain")
            .RequiresPlayer().RequiresPrivilege(Privilege.controlserver)
            .WithDescription(Lang.Get("seraphdiagnostics:terrain-help"))
            .HandleWith(args => Reply(args, plan == null ? "help" : "progress"))
            .BeginSubCommand("start").RequiresPlayer().RequiresPrivilege(Privilege.controlserver)
            .HandleWith(args => StartTerrain(args, false)).EndSubCommand()
            .BeginSubCommand("discover").RequiresPlayer().RequiresPrivilege(Privilege.controlserver)
            .HandleWith(args => StartTerrain(args, true)).EndSubCommand()
            .BeginSubCommand("tour").RequiresPlayer().RequiresPrivilege(Privilege.controlserver)
            .HandleWith(args => StartTerrain(args, true, true)).EndSubCommand()
            .BeginSubCommand("return").RequiresPlayer().RequiresPrivilege(Privilege.controlserver)
            .HandleWith(args =>
            {
                if (plan != null) return Reply(args, "progress");
                return Reply(args, Return((IServerPlayer)args.Caller.Player) ? "returning" : "recover");
            }).EndSubCommand()
            .BeginSubCommand("cancel").RequiresPlayer().RequiresPrivilege(Privilege.controlserver).HandleWith(args =>
            {
                if (plan == null) return Reply(args, "help");
                Stop();
                return Reply(args, "stopped");
            });
    }

    private TextCommandResult Reply(TextCommandCallingArgs args, string key)
    {
        var player = (IServerPlayer)args.Caller.Player;
        player.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "seraphdiagnostics:terrain-" + key,
            tour != null ? verified : plan?.Completed ?? 0, plan?.Count ?? 0);
        return TextCommandResult.Success();
    }

    private TextCommandResult StartTerrain(TextCommandCallingArgs args, bool discovery, bool travel = false)
    {
        if (plan != null) return Reply(args, "progress");
        var player = (IServerPlayer)args.Caller.Player;
        var pos = player.Entity.Pos.AsBlockPos;
        var world = api.WorldManager;
        int size = world.ChunkSize;
        if (pos.dimension != 0 || api.World.AllOnlinePlayers.Length != 1) return Reply(args, "failed");
        if (travel && player.GetModdata(Origin) != null) return Reply(args, "recover");
        if (travel)
        {
            if (player.WorldData.CurrentGameMode != EnumGameMode.Spectator) return Reply(args, "spectator");
            if (player.Entity.MountedOn != null) return Reply(args, "mounted");
            if (player.Entity.Teleporting) return Reply(args, "moving");
            int distance = player.WorldData.LastApprovedViewDistance;
            if (distance < 320)
            {
                player.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "seraphdiagnostics:terrain-distance", distance, 320);
                return TextCommandResult.Success();
            }
        }
        try
        {
            plan = new TerrainPlan(pos.X / size, pos.Z / size, world.MapSizeX / size, world.MapSizeZ / size);
        }
        catch (ArgumentOutOfRangeException) { return Reply(args, "edge"); }
        owner = player;
        if (travel)
        {
            tour = plan.Tour();
            var p = player.Entity.Pos;
            player.SetModData(Origin, new[] { p.X, p.Y, p.Z });
            stop = 0;
        }
        discover = discovery;
        verified = 0;
        requested = -1;
        started = api.World.ElapsedMilliseconds;
        nextProgress = 200;
        listener = api.Event.RegisterGameTickListener(Tick, 50);
        return Reply(args, "progress");
    }

    private void Tick(float dt)
    {
        if (plan is not { } job || owner == null) return;
        var players = api.World.AllOnlinePlayers;
        if (players.Length != 1 || players[0] != owner || owner.Entity.Pos.AsBlockPos.dimension != 0)
        {
            Stop();
            return;
        }
        if (tour != null && !SafeToMove(owner)) { Finish("recover"); return; }
        if (waiting || moving)
        {
            if (api.World.ElapsedMilliseconds >= deadline) Finish("incomplete");
            return;
        }
        if (tour != null)
        {
            if (stop == tour.Count) { Finish("discovered"); return; }
            var target = tour[stop];
            var player = owner;
            groupEnd = verified + target.NewColumns;
            moving = true;
            deadline = api.World.ElapsedMilliseconds + 60000;
            player.Entity.TeleportToDouble(target.X * 32 + 16, player.Entity.Pos.Y, target.Z * 32 + 16, () =>
            {
                if (plan != job)
                {
                    if (api.World.AllOnlinePlayers.Contains(player)) Return(player);
                    return;
                }
                moving = false;
                waiting = true;
                deadline = api.World.ElapsedMilliseconds + 60000;
                player.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "seraphdiagnostics:terrain-progress", verified, job.Count);
                channel.SendPacket(Packet(target.Points), player);
            });
            return;
        }
        if (discover && group != null && job.Completed == groupEnd)
        {
            waiting = true;
            deadline = api.World.ElapsedMilliseconds + 30000;
            channel.SendPacket(group, owner);
            return;
        }
        if (job.Done) { Finish(discover ? "discovered" : "done"); return; }
        if (discover && group == null)
        {
            var points = job.DiscoveryGroup();
            groupEnd = job.Completed + points.Count;
            group = Packet(points);
        }
        int index = job.BatchIndex;
        if (requested == index)
        {
            if (api.World.ElapsedMilliseconds >= deadline) Finish("failed");
            return;
        }
        if (job.Completed >= nextProgress)
        {
            nextProgress += 200;
            owner.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "seraphdiagnostics:terrain-progress", job.Completed, job.Count);
        }
        requested = index;
        deadline = api.World.ElapsedMilliseconds + 30000;
        var (left,right,z) = job.Current;
        try
        {
            api.WorldManager.LoadChunkColumnPriority(left, z, right, z, new ChunkLoadOptions {
                KeepLoaded = false, OnLoaded = () =>
                {
                    if (plan != job || job.BatchIndex != index || owner == null) return;
                    if (discover)
                    {
                        for (int x = left; x <= right; x++)
                            for (int y = 0; y < api.WorldManager.MapSizeY / api.WorldManager.ChunkSize; y++)
                                api.WorldManager.SendChunk(x, y, z, owner, false);
                    }
                    job.Complete(index);
                }
            });
        }
        catch (Exception error)
        {
            api.Logger.Warning("[SeraphDiagnostics] Terrain loading failed: {0}", error.GetType().Name);
            Finish("failed");
        }
    }

    private DiscoveryPacket Packet(List<(int X, int Z)> points) => new() {
        Sequence = ++sequence, X = points.Select(p => p.X).ToArray(), Z = points.Select(p => p.Z).ToArray()
    };

    private static bool SafeToMove(IServerPlayer player) =>
        player.WorldData.CurrentGameMode == EnumGameMode.Spectator && player.Entity.MountedOn == null &&
        player.Entity.Pos.AsBlockPos.dimension == 0;

    private static bool Return(IServerPlayer player)
    {
        if (!SafeToMove(player) || player.GetModData<double[]>(Origin) is not { Length: 3 } p) return false;
        player.Entity.TeleportToDouble(p[0], p[1], p[2], () =>
        {
            player.RemoveModdata(Origin);
            player.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "seraphdiagnostics:terrain-returned");
        });
        return true;
    }

    private void Finish(string key)
    {
        var player = owner;
        Stop();
        player?.SendLocalisedMessage(GlobalConstants.GeneralChatGroup, "seraphdiagnostics:terrain-" + key);
    }

    private void Stop()
    {
        if (plan != null)
        {
            if (discover)
            {
                api.Logger.Notification("[SeraphDiagnostics] Map verified: {0}/{1}", verified, plan.Count);
                if (waiting && owner != null && api.World.AllOnlinePlayers.Contains(owner))
                    channel.SendPacket(new DiscoveryPacket { Sequence = sequence }, owner);
            }
            api.Event.UnregisterGameTickListener(listener);
            if (tour != null)
            {
                api.Logger.Notification("[SeraphDiagnostics] Tour: {0}/{1} stops, {2} ms",
                    stop, tour.Count, api.World.ElapsedMilliseconds - started);
                if (!moving && owner != null && api.World.AllOnlinePlayers.Contains(owner)) Return(owner);
            }
            else api.Logger.Notification("[SeraphDiagnostics] Terrain: {0}/{1} columns, {2} batches, {3} ms",
                    plan.Completed, plan.Count, plan.BatchIndex, api.World.ElapsedMilliseconds - started);
        }
        plan = null;
        tour = null;
        moving = false;
        group = null;
        waiting = false;
        owner = null;
    }

    public override void Dispose()
    {
        Stop();
        base.Dispose();
    }
}
