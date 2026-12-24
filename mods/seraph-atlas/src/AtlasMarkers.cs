using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed class AtlasMarkers(ICoreClientAPI client, WorldMapManager maps, AtlasClientConfig config) : IDisposable
{
    private readonly MarkerPolicy policy = MarkerPolicy.Detect(id => client.ModLoader.IsModEnabled(id));
    private readonly MarkerCooldown cooldown = new();
    private MarkerShade? shade;
    private PlayerIndicator? player;
    private WaypointPickerPatch? picker;
    private readonly List<string> hotkeys = [];
    private (MarkerRule Rule, string Name, BlockPos Position)? mounted;
    private GuiDialog? editor;
    private ExtraMarker[] extras = [];
    private (MarkerTarget Point, long Until)? pendingEdit;
    private WaypointMapLayer? layer;
    private float originalScale, appliedScale;
    private int size = 100;
    public bool MoveDialog => policy.MoveDialog && config.MoveMarkerDialog;

    public void Start()
    {
        layer = maps.MapLayers.OfType<WaypointMapLayer>().FirstOrDefault();
        if (policy.Style && maps.MapLayers.OfType<PlayerMapLayer>().FirstOrDefault() is { } players)
            player = PlayerIndicator.Install(client, players, config, message =>
                client.Logger.Warning("[SeraphAtlas] Keeping native player indicator: {0}", message));
        if (policy.Style && layer != null)
            shade = MarkerShade.Install(client, layer, config, message =>
                client.Logger.Warning("[SeraphAtlas] Keeping native waypoint rendering: {0}", message));
        if (policy.MoveDialog && layer != null)
            picker = WaypointPickerPatch.Install(message =>
                client.Logger.Warning("[SeraphAtlas] Keeping native icon list: {0}", message));
        if (policy.Auto && layer != null)
        {
            try
            {
                extras = client.LoadModConfig<ExtraMarker[]>(ExtraMarker.FileName) ?? [];
                for (int i = 0; i < extras.Length; i++)
                    if (extras[i]?.Valid != true)
                        client.Logger.Warning("[SeraphAtlas] Invalid entry {0} in {1}.", i + 1, ExtraMarker.FileName);
            }
            catch (Exception error)
            {
                client.Logger.Warning("[SeraphAtlas] Ignoring {0}: {1}", ExtraMarker.FileName, error.Message);
            }
            client.Input.InWorldAction += OnAction;
            Bind("target", () => Mark(edit: true), GlKeys.B);
            Bind("nearest", Nearest);
        }
        client.Logger.Notification("[SeraphAtlas] Marker controls available: automatic={0}, scale={1}, position={2}.",
            policy.Auto && layer != null, policy.Style, policy.MoveDialog);
    }

    private void Bind(string key, Action action, GlKeys defaultKey = GlKeys.Unknown)
    {
        string id = "seraphatlas." + key;
        hotkeys.Add(id);
        client.Input.RegisterHotKey(id, Lang.Get("seraphatlas:key-" + key), defaultKey, HotkeyType.GUIOrOtherControls);
        client.Input.SetHotKeyHandler(id, _ =>
        {
            if (layer == null || !client.Input.MouseGrabbed || !AtlasSystem.Allowed(client, maps)) return false;
            action();
            return true;
        });
    }

    public void UpdateScale(bool enabled)
    {
        if (pendingEdit is { } request)
        {
            if (!enabled || !client.Input.MouseGrabbed || Environment.TickCount64 >= request.Until)
                pendingEdit = null;
            else if (Find(request.Point, 0) is int index) Edit(index);
        }
        if (enabled && policy.Auto && config.AutoMarkers && config.MarkOnDismount && config.MarkBoats && layer != null)
            TrackBoat();
        else mounted = null;
        if (!policy.Style) return;
        shade?.Prepare(enabled);
        player?.Prepare(enabled);
        int requested = enabled ? config.WaypointSize : 100;
        if (size == requested) return;
        if (size == 100) originalScale = WaypointMapComponent.IconScale;
        else if (WaypointMapComponent.IconScale != appliedScale) return;
        size = requested;
        appliedScale = size == 100 ? originalScale : originalScale * (size / 100f);
        WaypointMapComponent.IconScale = appliedScale;
    }

    private void TrackBoat()
    {
        var boat = client.World.Player.Entity?.MountedOn?.Entity;
        if (boat?.Code?.Domain == "game" && boat.Code.Path.StartsWith("boat-", StringComparison.Ordinal))
        {
            if (mounted == null && MarkerRule.Match(boat.Code.Path, config) is { } rule)
                mounted = (rule, Lang.Get("seraphatlas:config-" + rule.Profile), boat.Pos.AsBlockPos);
            else if (mounted is { } last) last.Position.Set(boat.Pos.AsBlockPos);
        }
        else if (mounted is { } trip)
        {
            mounted = null;
            if (boat == null && AtlasSystem.Allowed(client, maps)) Add(trip.Rule, trip.Name, trip.Position);
        }
    }

    private void Nearest()
    {
        if (layer == null || editor?.IsOpened() == true) return;
        var player = client.World.Player;
        double limit = config.MarkerRadius * config.MarkerRadius;
        int nearest = -1;
        for (int index = 0; index < layer.ownWaypoints.Count; index++)
        {
            var point = layer.ownWaypoints[index];
            if (point.OwningPlayerUid != player.PlayerUID) continue;
            if (point.Position == null) continue;
            double distance = point.Position.SquareDistanceTo(player.Entity.Pos.XYZ);
            if (distance > limit) continue;
            nearest = index;
            limit = distance;
        }
        if (nearest >= 0) Edit(nearest);
    }

    private int? Find(MarkerTarget target, int radius)
    {
        if (layer == null) return null;
        var uid = client.World.Player.PlayerUID;
        for (int i = 0; i < layer.ownWaypoints.Count; i++)
        {
            var existing = layer.ownWaypoints[i];
            if (existing.OwningPlayerUid == uid && existing.Position is { } p &&
                target.Covered(existing.Title, p.X, p.Y, p.Z, radius)) return i;
        }
        return null;
    }

    private void Edit(int index)
    {
        pendingEdit = null;
        if (layer == null || editor?.IsOpened() == true) return;
        editor?.Dispose();
        editor = new GuiDialogEditWayPoint(client, layer, layer.ownWaypoints[index], index);
        editor.TryOpen();
    }

    private void OnAction(EnumEntityAction action, bool on, ref EnumHandling handled)
    {
        if (!on || !config.AutoMarkers || handled != EnumHandling.PassThrough ||
            !(action == EnumEntityAction.Sneak && config.MarkOnSneak ||
              action == EnumEntityAction.RightMouseDown && config.MarkOnInteract)) return;
        if (layer == null || !client.Input.MouseGrabbed || !AtlasSystem.Allowed(client, maps)) return;
        Mark(edit: false);
    }

    private void Mark(bool edit)
    {
        try
        {
            var player = client.World.Player;
            if (layer == null || player.Entity.Pos.AsBlockPos.dimension != 0) return;
            var entity = player.CurrentEntitySelection?.Entity;
            var pos = entity?.Pos.AsBlockPos ?? player.CurrentBlockSelection?.Position;
            if (pos is { dimension: 0 } && Target(pos, entity?.Code) is { } style)
                Add(style, pos, edit);
            else if (edit && editor?.IsOpened() != true)
            {
                pendingEdit = null;
                editor?.Dispose();
                editor = new GuiDialogAddWayPoint(client, layer) { WorldPos = player.Entity.Pos.XYZ.Clone() };
                editor.TryOpen();
            }
        }
        catch (Exception error)
        {
            client.Logger.Warning("[SeraphAtlas] Skipping automatic waypoint: {0}", error.Message);
        }
    }

    private MarkerStyle? Target(BlockPos pos, AssetLocation? entity)
    {
        var blocks = client.World.BlockAccessor;
        var code = entity ?? blocks.GetBlock(pos)?.Code;
        if (code == null || layer == null) return null;
        if (config.ExtraMarkers && extras.Length > 0 &&
            ExtraMarker.Match(extras, code.ToString(), entity != null, config.MarkerRadius,
                layer.WaypointIcons.ContainsKey) is { } extra) return extra;
        if (code.Domain != "game") return null;
        bool farmland = entity == null && config.IgnoreFarmland && pos.Y > 0 &&
            blocks.GetBlock(pos.DownCopy()).Code?.Path.StartsWith("farmland-", StringComparison.Ordinal) == true;
        string? fruit = code.Path.StartsWith("fruittree-", StringComparison.Ordinal)
            ? (blocks.GetBlockEntity(pos) as BlockEntityFruitTreePart)?.TreeType : null;
        if (MarkerRule.Match(code.Path, config, farmland, fruit) is not { } rule) return null;
        return rule.Resolve(config, rule.Family(code.Path, key => Lang.GetMatchingIfExists(key)),
            layer.WaypointIcons.ContainsKey);
    }

    private void Add(MarkerRule rule, string label, BlockPos pos)
    {
        if (layer != null && pos.dimension == 0 &&
            rule.Resolve(config, label, layer.WaypointIcons.ContainsKey) is { } style) Add(style, pos, false);
    }

    private void Add(MarkerStyle style, BlockPos pos, bool edit)
    {
        var player = client.World.Player;
        string name = style.Name;
        var point = new MarkerTarget(name, pos.X, pos.Y, pos.Z);
        if (Find(point, style.Radius) is int index)
        {
            if (edit) Edit(index);
            return;
        }
        if (!cooldown.Accept(point, style.Radius, Environment.TickCount64)) return;
        if (config.LabelCoordinates && client.World.DefaultSpawnPosition is { } origin)
            name += $" [{point.X - origin.AsBlockPos.X}, {point.Y}, {point.Z - origin.AsBlockPos.Z}]";
        // Use the same server operation as the game's add dialog; never mutate the local list.
        client.SendChatMessage(FormattableString.Invariant(
            $"/waypoint addati {style.Icon} ={point.X} ={point.Y} ={point.Z} {style.Pin || config.PinMarkers} {style.Color} {name}"));
        if (edit) pendingEdit = (point with { Name = name }, Environment.TickCount64 + 15000);
    }

    public void Dispose()
    {
        if (policy.Auto && layer != null) client.Input.InWorldAction -= OnAction;
        foreach (string id in hotkeys) client.Input.SetHotKeyHandler(id, _ => false);
        hotkeys.Clear();
        UpdateScale(false);
        editor?.Dispose();
        picker?.Dispose();
        shade?.Dispose();
        player?.Dispose();
        layer = null;
    }
}
