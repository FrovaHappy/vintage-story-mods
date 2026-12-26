using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed class TranslocatorMap : IDisposable
{
    private readonly ICoreClientAPI client;
    private readonly string path;
    private readonly TranslocatorNetwork network;
    private readonly Vec3d world = new();
    private Vec2f screen = new();
    private readonly Vec4f dark = new(.03f, .06f, .08f, 1), linked = new(.26f, 1, .93f, 1),
        unknown = new(1, .76f, .2f, 1);
    private LoadedTexture? pixel;
    private readonly AtlasClientConfig config;
    private (LoadedTexture Glyph, LoadedTexture Border)? icon;
    private int borderWidth = -1;
    private long nextIconAttempt;
    private long nextCheck, nextSave;
    private bool dirty, readOnly;

    public TranslocatorMap(ICoreClientAPI client, string path, AtlasClientConfig config)
    {
        this.client = client;
        this.config = config;
        this.path = path;
        try { network = TranslocatorNetwork.Load(path); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            readOnly = true;
            network = new();
            client.Logger.Warning("[SeraphAtlas] Cannot load translocators ({0}); preserving file.", e.GetType().Name);
        }
    }

    public void Observe()
    {
        long now = Environment.TickCount64;
        if (now < nextCheck) return;
        nextCheck = now + 250;
        var player = client.World.Player;
        if (player?.Entity == null) return;
        var position = player.Entity.Pos;
        var feet = position.AsBlockPos;
        if (feet.dimension != 0) return;
        if (player.CurrentBlockSelection?.Position is { dimension: 0 } selected) Inspect(selected);
        Inspect(feet);
        Inspect(feet.DownCopy());
        // A static translocator places the player at (X - .3, Y + 1, Z - .3).
        if (Math.Abs(position.X - feet.X - .7) < .02 && Math.Abs(position.Z - feet.Z - .7) < .02)
            Inspect(feet.AddCopy(1, -1, 1));
        if (dirty && now >= nextSave) Save();
    }

    private void Inspect(BlockPos pos)
    {
        if (client.World.BlockAccessor.GetBlockEntity(pos) is not BlockEntityStaticTranslocator gate) return;
        Gate? target = !gate.tpLocationIsOffset && gate.TargetLocation is { dimension: 0 } dest
            ? new(dest.X, dest.Y, dest.Z) : null;
        dirty |= network.Observe(new(gate.Pos.X, gate.Pos.Y, gate.Pos.Z), target);
    }

    private void Save()
    {
        if (!dirty || readOnly) return;
        nextSave = Environment.TickCount64 + 5000;
        try
        {
            network.Save(path);
            dirty = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            client.Logger.Warning("[SeraphAtlas] Cannot save translocators ({0}).", e.GetType().Name);
        }
    }

    private (float X, float Y) Project(GuiElementMap map, Gate site)
    {
        world.Set(site.X + .5, site.Y, site.Z + .5);
        map.TranslateWorldPosToViewPos(world, ref screen);
        return (screen.X, screen.Y);
    }

    private float Radius(GuiElementMap map) => MarkerShade.Diameter(
        (int)Math.Ceiling(20 * RuntimeEnv.GUIScale), map.ZoomLevel, WaypointMapComponent.IconScale, false) / 2;

    private void PrepareIcon()
    {
        int width = Math.Clamp(config.MarkerBorderWidth, 0, 4);
        if (icon != null && width == borderWidth || Environment.TickCount64 < nextIconAttempt) return;
        nextIconAttempt = Environment.TickCount64 + 1000;
        try
        {
            var next = MarkerShade.MakeMasks(client, "spiral", width, 1);
            if (next == null) return;
            icon?.Glyph.Dispose();
            icon?.Border.Dispose();
            icon = next;
            borderWidth = width;
            nextIconAttempt = 0;
        }
        catch (Exception e)
        {
            nextIconAttempt = long.MaxValue;
            client.Logger.Warning("[SeraphAtlas] Cannot draw translocator icon: {0}", e.Message);
        }
    }

    public void Draw(GuiElementMap map)
    {
        if (network.Sites.Count == 0) return;
        PrepareIcon();
        var render = client.Render;
        if (pixel == null)
        {
            pixel = new(client, 0, 1, 1);
            render.LoadOrUpdateTextureFromRgba([-1], false, 1, ref pixel);
        }
        var bounds = map.Bounds;
        float scale = RuntimeEnv.GUIScale, left = (float)bounds.renderX, top = (float)bounds.renderY;
        foreach (var site in network.Sites)
        {
            if (network.Destination(site) is not { } end ||
                site.X > end.X || site.X == end.X && site.Z >= end.Z) continue;
            var (x, y) = Project(map, site);
            var (u, v) = Project(map, end);
            if (Math.Max(x, u) < 0 || Math.Max(y, v) < 0 ||
                Math.Min(x, u) > bounds.InnerWidth || Math.Min(y, v) > bounds.InnerHeight) continue;
            float dx = u - x, dy = v - y, length = MathF.Sqrt(dx * dx + dy * dy);
            render.GlPushMatrix();
            try
            {
                render.GlTranslate(left + x, top + y, 0);
                render.GlRotate(MathF.Atan2(dy, dx) * 180 / MathF.PI, 0, 0, 1);
                render.Render2DTexture(pixel.TextureId, 0, -1.5f * scale, length, 3 * scale, 53, dark);
                render.Render2DTexture(pixel.TextureId, 0, -.5f * scale, length, scale, 54, linked);
            }
            finally { render.GlPopMatrix(); }
        }
        if (icon is not { } pair) return;
        float r = MarkerShade.PaddedSize(Radius(map));
        if (r <= 0) return;
        dark.W = Math.Clamp(config.MarkerShadeOpacity, 0, 100) / 100f;
        foreach (var site in network.Sites)
        {
            var (x, y) = Project(map, site);
            if (x < -r || y < -r || x > bounds.InnerWidth + r || y > bounds.InnerHeight + r) continue;
            x += left;
            y += top;
            var tint = network.Destination(site) == null ? unknown : linked;
            if (borderWidth > 0 && dark.W > 0)
                render.Render2DTexture(pair.Border.TextureId, x - r, y - r, 2 * r, 2 * r, 55, dark);
            render.Render2DTexture(pair.Glyph.TextureId, x - r, y - r, 2 * r, 2 * r, 56, tint);
        }
        dark.W = 1;
    }

    public void Hover(GuiElementMap map, MouseEvent args, StringBuilder text)
    {
        var bounds = map.Bounds;
        if (!bounds.PointInside(args.X, args.Y) || client.World.DefaultSpawnPosition is not { } spawn) return;
        float radius = Radius(map);
        if (icon == null || radius <= 0) return;
        foreach (var site in network.Sites)
        {
            var (x, y) = Project(map, site);
            if (Math.Abs(args.X - bounds.renderX - x) > radius ||
                Math.Abs(args.Y - bounds.renderY - y) > radius) continue;
            text.AppendLine(Lang.Get("seraphatlas:translocator", site.Y));
            text.AppendLine(network.Destination(site) is { } end
                ? $"-> {end.X - (int)spawn.X}, {end.Y}, {end.Z - (int)spawn.Z}"
                : Lang.Get("seraphatlas:translocator-unknown"));
        }
    }

    public void Dispose()
    {
        Save();
        pixel?.Dispose();
        icon?.Glyph.Dispose();
        icon?.Border.Dispose();
    }
}
