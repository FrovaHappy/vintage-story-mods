using SeraphQoL.Client;
using SeraphQoL.Config;
using SeraphQoL.Network;
using SeraphQoL.Policy;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace SeraphQoL.Exploration;

/// <summary>
/// Rastrea proyectiles lanzados por jugadores en servidor y sincroniza waypoints temporales al aterrizar/desaparecer.
/// </summary>
public sealed class ProjectileTrackerServer
{
    private readonly ICoreServerAPI _sapi;
    private readonly IServerNetworkChannel _channel;
    private readonly Func<InventoryPolicy> _policyProvider;
    private readonly ProjectileTrackerState _state = new();

    private long _tickListenerId;
    private bool _started;

    public ProjectileTrackerServer(
        ICoreServerAPI sapi,
        IServerNetworkChannel channel,
        Func<InventoryPolicy> policyProvider)
    {
        _sapi = sapi;
        _channel = channel;
        _policyProvider = policyProvider;
    }

    public void Start()
    {
        if (_started) return;

        _started = true;
        _sapi.Event.OnEntitySpawn += OnEntitySpawn;
        _sapi.Event.OnEntityLoaded += OnEntityLoaded;
        _sapi.Event.OnEntityDespawn += OnEntityDespawn;
        _tickListenerId = _sapi.Event.RegisterGameTickListener(OnServerTick, 250);
    }

    public void Dispose()
    {
        if (_started)
        {
            _started = false;
            _sapi.Event.OnEntitySpawn -= OnEntitySpawn;
            _sapi.Event.OnEntityLoaded -= OnEntityLoaded;
            _sapi.Event.OnEntityDespawn -= OnEntityDespawn;
        }

        if (_tickListenerId != 0)
        {
            _sapi.Event.UnregisterGameTickListener(_tickListenerId);
            _tickListenerId = 0;
        }
        _state.Clear();
    }

    private void OnEntitySpawn(Entity entity)
    {
        if (!_policyProvider().AllowProjectileTracker) return;
        if (entity is not EntityProjectile projectile) return;
        if (projectile.FiredBy is not EntityPlayer playerEntity) return;

        string? uid = playerEntity.PlayerUID;
        if (string.IsNullOrWhiteSpace(uid)) return;

        string? itemName = projectile.ProjectileStack?.GetName() ?? projectile.GetName();
        _state.Register(entity.EntityId, uid, itemName, _sapi.World.ElapsedMilliseconds);
    }

    private void OnEntityLoaded(Entity entity)
    {
        _state.TryMarkChunkLoaded(entity.EntityId);
    }

    private void OnEntityDespawn(Entity entity, EntityDespawnData despawnReason)
    {
        if (despawnReason?.Reason == EnumDespawnReason.Unload)
        {
            _state.TryMarkChunkUnloaded(entity.EntityId);
            return;
        }

        if (_state.TryRemove(entity.EntityId, out TrackedProjectileRecord? removed) && removed != null && removed.HasLanded)
        {
            SendRemoveToOwner(removed);
        }
    }

    private void OnServerTick(float dt)
    {
        if (_state.Count == 0) return;

        foreach (TrackedProjectileRecord expired in _state.CollectExpired(_sapi.World.ElapsedMilliseconds, 3600))
        {
            if (expired.HasLanded)
            {
                SendRemoveToOwner(expired);
            }
        }

        bool allowed = _policyProvider().AllowProjectileTracker;
        IReadOnlyList<long> ids = _state.GetTrackedEntityIds();

        foreach (long id in ids)
        {
            if (!_state.TryGet(id, out TrackedProjectileRecord? rec) || rec == null) continue;
            if (rec.IsChunkUnloaded) continue;

            Entity? entity = _sapi.World.GetEntityById(id);
            if (entity == null || !entity.Alive)
            {
                if (_state.TryRemove(id, out TrackedProjectileRecord? gone) && gone != null && gone.HasLanded)
                {
                    SendRemoveToOwner(gone);
                }
                continue;
            }

            if (!allowed || entity is not EntityProjectile projectile) continue;

            if (projectile.Stuck || projectile.Collided || projectile.OnGround)
            {
                if (_state.TryMarkLanded(id, out TrackedProjectileRecord? landed) && landed != null)
                {
                    SendAddToOwner(landed, projectile.Pos.XYZ);
                }
            }
        }
    }

    private void SendAddToOwner(TrackedProjectileRecord record, Vec3d pos)
    {
        if (_sapi.World.PlayerByUid(record.OwnerPlayerUid) is not IServerPlayer owner) return;

        _channel.SendPacket(new ProjectileWaypointPacket
        {
            Remove = false,
            WaypointKey = record.WaypointKey,
            X = pos.X,
            Y = pos.Y,
            Z = pos.Z,
            Title = record.ItemName
        }, owner);
    }

    private void SendRemoveToOwner(TrackedProjectileRecord record)
    {
        if (_sapi.World.PlayerByUid(record.OwnerPlayerUid) is not IServerPlayer owner) return;

        _channel.SendPacket(new ProjectileWaypointPacket
        {
            Remove = true,
            WaypointKey = record.WaypointKey
        }, owner);
    }
}

/// <summary>
/// Administra waypoints temporales de proyectiles en el mapa del cliente con icono de flecha,
/// persistencia al abrir/cerrar el mapa y eliminacion al recoger o expirar.
/// </summary>
public sealed class ProjectileTrackerClient
{
    public const string CustomArrowIconCode = "seraphqol-arrow";

    private const int MinimumIconSize = 24;
    private const double ArrowIconSize = 28;
    private static readonly int ArrowColor = ColorUtil.ColorFromRgba(235, 185, 110, 255);

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLModSystem _modSystem;
    private readonly Dictionary<string, ProjectileMapMarker> _activeWaypoints = new(StringComparer.Ordinal);
    private readonly List<string> _expired = new();

    public ProjectileTrackerClient(ICoreClientAPI capi, SeraphQoLModSystem modSystem)
    {
        _capi = capi;
        _modSystem = modSystem;
    }

    public void HandlePacket(ProjectileWaypointPacket packet)
    {
        if (string.IsNullOrWhiteSpace(packet.WaypointKey)) return;

        if (packet.Remove)
        {
            RemoveWaypoint(packet.WaypointKey);
            return;
        }

        if (!_modSystem.ClientConfig.EnableProjectileTracker || !_modSystem.SharedState.Policy.Inventory.AllowProjectileTracker)
        {
            return;
        }

        WaypointMapLayer? layer = ResolveWaypointLayer();
        if (layer == null) return;
        EnsureCustomArrowIconRegistered(layer);
        RemoveWaypoint(packet.WaypointKey);

        var waypoint = new Waypoint
        {
            Guid = packet.WaypointKey,
            Position = new Vec3d(packet.X, packet.Y, packet.Z),
            Title = ProjectileWaypointFormatter.FormatTitle(packet.Title),
            Text = SeraphQoLLang.Get("waypoint-projectile-desc"),
            Color = ArrowColor,
            Icon = CustomArrowIconCode,
            ShowInWorld = true,
            Temporary = true,
            Pinned = false
        };

        long nowMs = _capi.World?.ElapsedMilliseconds ?? 0;
        var marker = new ProjectileMapMarker(waypoint, nowMs);
        _activeWaypoints[packet.WaypointKey] = marker;
        marker.Attach(layer, _capi);
    }

    public void SyncWithLayer(WaypointMapLayer layer)
    {
        if (_activeWaypoints.Count == 0) return;

        EnsureCustomArrowIconRegistered(layer);
        foreach (ProjectileMapMarker marker in _activeWaypoints.Values)
        {
            marker.Attach(layer, _capi);
        }
    }

    public void TickPruneExpired()
    {
        if (_activeWaypoints.Count == 0 || _capi.World == null) return;

        int timeoutSec = _modSystem.ClientConfig.ProjectileWaypointTimeoutSeconds;
        if (timeoutSec <= 0) return;

        long nowMs = _capi.World.ElapsedMilliseconds;
        long timeoutMs = timeoutSec * 1000L;

        foreach ((string key, ProjectileMapMarker marker) in _activeWaypoints)
        {
            if (nowMs - marker.CreatedAtMs >= timeoutMs) _expired.Add(key);
        }
        foreach (string key in _expired) RemoveWaypoint(key);
        _expired.Clear();
    }

    public void ClearAll()
    {
        foreach (ProjectileMapMarker marker in _activeWaypoints.Values) marker.Detach();
        _activeWaypoints.Clear();
    }

    private void EnsureCustomArrowIconRegistered(WaypointMapLayer layer)
    {
        if (!layer.WaypointIcons.ContainsKey(CustomArrowIconCode))
        {
            layer.WaypointIcons[CustomArrowIconCode] = CreateArrowIconTexture;
        }

        if (layer.texturesByIcon is { } texDict && !texDict.ContainsKey(CustomArrowIconCode))
        {
            texDict[CustomArrowIconCode] = CreateArrowIconTexture();
        }
    }

    private LoadedTexture CreateArrowIconTexture()
    {
        var tex = new LoadedTexture(_capi);
        int size = Math.Max(MinimumIconSize, (int)GuiElement.scaled(ArrowIconSize));
        SvgTextureHelper.LoadOrReplace(
            _capi,
            new AssetLocation(SeraphQoLLang.Domain, "textures/icons/waypoint-arrow.svg"),
            size,
            ColorUtil.WhiteArgb,
            ref tex);
        return tex;
    }

    private WaypointMapLayer? ResolveWaypointLayer()
    {
        WorldMapManager? mapManager = _capi.ModLoader.GetModSystem<WorldMapManager>();
        return mapManager?.MapLayers.OfType<WaypointMapLayer>().FirstOrDefault();
    }

    private void RemoveWaypoint(string key)
    {
        if (_activeWaypoints.Remove(key, out ProjectileMapMarker? marker)) marker.Detach();
    }
}
