using Cairo;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed class MarkerShade : IDisposable
{
    // Four samples per logical pixel on each axis, with room for a 4 px stroke.
    private const int Samples = 4, Glyph = 20 * Samples, Pad = 5 * Samples, Side = Glyph + 2 * Pad;
    private static MarkerShade? active;
    private readonly Harmony harmony = new("seraphatlas.marker-render");
    private readonly ICoreClientAPI client;
    private readonly WaypointMapLayer layer;
    private readonly AtlasClientConfig config;
    private readonly Vec4f tint = new();
    private readonly Dictionary<string, (LoadedTexture Glyph, LoadedTexture Border)?> masks = new();
    private string? pending;
    private int width, reduction;
    private bool enabled;

    private MarkerShade(ICoreClientAPI client, WaypointMapLayer layer, AtlasClientConfig config)
    {
        this.client = client;
        this.layer = layer;
        this.config = config;
    }

    internal static MarkerShade? Install(ICoreClientAPI client, WaypointMapLayer layer,
        AtlasClientConfig config, Action<string> warn)
    {
        if (active != null) return null;
        var patch = new MarkerShade(client, layer, config);
        try
        {
            patch.harmony.Patch(AccessTools.Method(typeof(WaypointMapComponent), "Render"),
                prefix: new HarmonyMethod(typeof(MarkerShade), nameof(Prefix)));
            return active = patch;
        }
        catch (Exception e)
        {
            patch.harmony.UnpatchAll(patch.harmony.Id);
            warn(e.Message);
            return null;
        }
    }

    // Only replace the draw call. Native input, editing and synchronization stay intact.
    private static bool Prefix(GuiElementMap __0, WaypointMapLayer ___wpLayer, Waypoint ___waypoint,
        bool ___mouseOver, Vec4f ___color, ref Vec2f ___viewPos)
    {
        if (active is not { enabled: true } renderer || renderer.layer != ___wpLayer ||
            ___waypoint?.Position == null || string.IsNullOrEmpty(___waypoint.Icon)) return true;
        return !renderer.Draw(__0, ___waypoint, ___mouseOver, ___color, ref ___viewPos);
    }

    private static readonly double[] Linear = Enumerable.Range(0, 256).Select(i =>
    {
        double c = i / 255d;
        return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }).ToArray();

    internal static bool WhiteBehind(int rgb)
    {
        double l = .2126 * Linear[rgb >> 16 & 255] + .7152 * Linear[rgb >> 8 & 255] + .0722 * Linear[rgb & 255];
        return (l + .05) * (l + .05) < .05 * 1.05;
    }

    internal static void SetTint(Vec4f target, int rgb, float opacity = 1)
    {
        float value = WhiteBehind(rgb) ? 1 : 0;
        target.Set(value, value, value, opacity);
    }

    internal static byte[] Outline(byte[] alpha, int side, int radius)
    {
        var edge = new byte[alpha.Length];
        if (radius <= 0) return edge;
        // Spread only boundary samples. Interior pixels cannot extend the silhouette.
        for (int i = 0; i < alpha.Length; i++)
        {
            byte a = alpha[i];
            if (a == 0) continue;
            int x = i % side, y = i / side;
            if (x > 0 && x < side - 1 && y > 0 && y < side - 1 &&
                alpha[i - 1] >= a && alpha[i + 1] >= a && alpha[i - side] >= a && alpha[i + side] >= a) continue;
            for (int dy = Math.Max(-y, -radius); dy <= Math.Min(side - 1 - y, radius); dy++)
            {
                int span = (int)Math.Sqrt(radius * radius - dy * dy);
                int row = (y + dy) * side;
                int end = row + Math.Min(side - 1, x + span);
                for (int j = row + Math.Max(0, x - span); j <= end; j++)
                    edge[j] = Math.Max(edge[j], a);
            }
        }
        for (int i = 0; i < edge.Length; i++) edge[i] = (byte)Math.Max(0, edge[i] - alpha[i]);
        return edge;
    }

    // Box-filter before upload so small map icons retain fine strokes. Use white RGB
    // even for transparent texels to avoid dark fringes when sampling between pixels.
    internal static int[] Reduce(byte[] alpha, int side, int factor)
    {
        int size = side / factor, count = factor * factor;
        var pixels = new int[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int sum = 0;
            for (int dy = 0; dy < factor; dy++)
            for (int dx = 0; dx < factor; dx++)
                sum += alpha[(y * factor + dy) * side + x * factor + dx];
            pixels[y * size + x] = ((sum + count / 2) / count << 24) | 0xffffff;
        }
        return pixels;
    }

    public void Prepare(bool enable)
    {
        enabled = enable;
        if (!enabled) return;
        int requested = Math.Clamp(config.MarkerBorderWidth, 0, 4);
        float scale = RuntimeEnv.GUIScale * config.WaypointSize / 100f;
        int factor = scale <= 1.5f ? 2 : 1;
        if (width != requested || reduction != factor)
        {
            ClearMasks();
            width = requested;
            reduction = factor;
        }
        if (pending is not { } icon) return;
        pending = null;
        try { masks[icon] = MakeMasks(client, icon, width, reduction); }
        catch (Exception e)
        {
            masks[icon] = null;
            client.Logger.Warning("[SeraphAtlas] Keeping native waypoint icon: {0}", e.Message);
        }
    }

    internal static (LoadedTexture Glyph, LoadedTexture Border)? MakeMasks(ICoreClientAPI client,
        string icon, int width, int reduction)
    {
        string key = "wp" + icon.UcFirst();
        if (!client.Gui.Icons.CustomIcons.ContainsKey(key)) return null;
        using var surface = new ImageSurface(Format.Argb32, Side, Side);
        using var ctx = new Context(surface);
        client.Gui.Icons.DrawIcon(ctx, key, Pad, Pad, Glyph, Glyph, [1, 1, 1, 1]);
        return Upload(client, surface, width, reduction);
    }

    internal static (LoadedTexture Glyph, LoadedTexture Border)? Upload(ICoreClientAPI client,
        ImageSurface surface, int width, int reduction)
    {
        surface.Flush();
        var bytes = surface.Data;
        int side = surface.Width;
        var alpha = new byte[side * side];
        for (int i = 0; i < alpha.Length; i++) alpha[i] = bytes[4 * i + 3];
        if (!alpha.Any(a => a != 0)) return null;
        int size = side / reduction;
        var glyph = new LoadedTexture(client, 0, size, size);
        var border = new LoadedTexture(client, 0, size, size);
        try
        {
            client.Render.LoadOrUpdateTextureFromRgba(Reduce(alpha, side, reduction), true, 1, ref glyph);
            if (width > 0)
                client.Render.LoadOrUpdateTextureFromRgba(Reduce(Outline(alpha, side, width * Samples), side, reduction),
                    true, 1, ref border);
            return (glyph, border);
        }
        catch
        {
            glyph.Dispose();
            border.Dispose();
            throw;
        }
    }

    internal static float Diameter(int pixels, float zoom, float scale, bool hover) =>
        Math.Max(0, pixels + (hover ? 6 : 0) - 1.5f * Math.Max(1f, 1f / zoom)) * scale;

    internal static float PaddedSize(float diameter) => diameter * Side / Glyph;

    private bool Draw(GuiElementMap map, Waypoint point, bool hover, Vec4f color, ref Vec2f screen)
    {
        map.TranslateWorldPosToViewPos(point.Position, ref screen);
        var bounds = map.Bounds;
        if (point.Pinned) map.ClampButPreserveAngle(ref screen, 2);
        else if (screen.X < -10 || screen.X > bounds.OuterWidth + 10 ||
                 screen.Y < -10 || screen.Y > bounds.OuterHeight + 10) return true;
        if (!masks.TryGetValue(point.Icon, out var cached))
        {
            if (masks.Count < 256) pending ??= point.Icon;
            return false;
        }
        if (cached is not { } pair) return false;
        float size = PaddedSize(Diameter((int)Math.Ceiling(20f * RuntimeEnv.GUIScale), map.ZoomLevel,
            WaypointMapComponent.IconScale, hover));
        if (size <= 0) return true;
        float x = (float)(bounds.renderX + screen.X) - size / 2;
        float y = (float)(bounds.renderY + screen.Y) - size / 2;
        if (point.Pinned) client.Render.PushScissor(null, false);
        try
        {
            if (width > 0 && config.MarkerShadeOpacity > 0)
            {
                SetTint(tint, point.Color, Math.Clamp(config.MarkerShadeOpacity, 0, 100) / 100f);
                client.Render.Render2DTexture(pair.Border.TextureId, x, y, size, size, 60, tint);
            }
            client.Render.Render2DTexture(pair.Glyph.TextureId, x, y, size, size, 60, color);
        }
        finally { if (point.Pinned) client.Render.PopScissor(); }
        return true;
    }

    private void ClearMasks()
    {
        pending = null;
        foreach (var entry in masks.Values)
            if (entry is { } pair)
            {
                pair.Glyph.Dispose();
                pair.Border.Dispose();
            }
        masks.Clear();
    }

    public void Dispose()
    {
        if (active != this) return;
        active = null;
        harmony.UnpatchAll(harmony.Id);
        ClearMasks();
    }
}
