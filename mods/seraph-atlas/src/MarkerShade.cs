using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Util;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed class MarkerShade(ICoreClientAPI client) : IDisposable
{
    internal const int Side = 32;
    private static readonly Vec4f White = new(1, 1, 1, 1), Black = new(0, 0, 0, 1);
    private static readonly double[] Linear = Enumerable.Range(0, 256).Select(i =>
    {
        double c = i / 255d;
        return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
    }).ToArray();

    // Compare WCAG contrast ratios against black and white in linear sRGB.
    internal static bool WhiteBehind(int rgb)
    {
        double l = .2126 * Linear[rgb >> 16 & 255] + .7152 * Linear[rgb >> 8 & 255] + .0722 * Linear[rgb & 255];
        return (l + .05) * (l + .05) < .05 * 1.05;
    }

    private static int MaskPixel(int alpha) => alpha == 0 ? 0 : (alpha << 24) | 0xffffff;
    private LoadedTexture texture = new(client, 0, Side, Side);
    private Vec2f screen = new();
    private int opacity;
    private readonly Dictionary<string, LoadedTexture> masks = new();
    private string? pending;

    internal static int[] Outline(byte[] alpha, int percent)
    {
        var rgba = new int[Side * Side];
        for (int i = 0; i < rgba.Length; i++)
        {
            int x = i % Side, y = i / Side, coverage = 0;
            for (int dy = -3; dy <= 3; dy++)
            for (int dx = -3; dx <= 3; dx++)
            {
                int d = dx * dx + dy * dy;
                if (d > 9 || (uint)(x + dx) >= Side || (uint)(y + dy) >= Side) continue;
                int a = alpha[i + dy * Side + dx];
                coverage = Math.Max(coverage, d <= 4 ? a : a / 2);
            }
            rgba[i] = MaskPixel((int)Math.Round(coverage * Math.Clamp(percent, 0, 100) / 100d));
        }
        return rgba;
    }

    private LoadedTexture Mask(string? icon)
    {
        if (string.IsNullOrEmpty(icon)) return texture;
        if (masks.TryGetValue(icon, out var cached)) return cached;
        if (masks.Count < 256) pending ??= icon;
        return texture;
    }

    // Warm one visible icon per tick. Until then the shared disc stays in use.
    public void Prepare()
    {
        if (pending is not { } icon) return;
        pending = null;
        try { masks[icon] = MakeMask(icon); }
        catch (Exception e)
        {
            masks[icon] = texture;
            client.Logger.Warning("[SeraphAtlas] Using fallback waypoint background: {0}", e.Message);
        }
    }

    private LoadedTexture MakeMask(string icon)
    {
        string key = "wp" + icon.UcFirst();
        if (!client.Gui.Icons.CustomIcons.ContainsKey(key)) return texture;
        using var surface = new ImageSurface(Format.Argb32, Side, Side);
        using var ctx = new Context(surface);
        client.Gui.Icons.DrawIcon(ctx, key, 6, 6, 20, 20, [1, 1, 1, 1]);
        surface.Flush();
        var bytes = surface.Data;
        byte[] alpha = new byte[Side * Side];
        for (int i = 0; i < alpha.Length; i++) alpha[i] = bytes[4 * i + 3];
        var result = new LoadedTexture(client, 0, Side, Side);
        try
        {
            client.Render.LoadOrUpdateTextureFromRgba(Outline(alpha, opacity), false, 1, ref result);
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    private void ClearMasks()
    {
        pending = null;
        foreach (var mask in masks.Values)
            if (mask != texture) mask.Dispose();
        masks.Clear();
    }

    internal static int[] Pixels(int percent)
    {
        var rgba = new int[Side * Side];
        for (int i = 0; i < rgba.Length; i++)
        {
            double x = i % Side - 15.5, y = i / Side - 15.5;
            double weight = Math.Clamp((16 - Math.Sqrt(x*x + y*y)) / 5, 0, 1);
            rgba[i] = MaskPixel((int)Math.Round(weight * Math.Clamp(percent, 0, 100) * 255 / 100));
        }
        return rgba;
    }

    // The native glyph occupies the middle 20 pixels of our 32-pixel mask.
    internal static float Radius(int pixels, float zoom, float scale) =>
        Math.Max(0, pixels - 1.5f * Math.Max(1f, 1f / zoom)) * .5f * scale * (Side / 20f);

    public void Draw(GuiElementMap map, WaypointMapLayer layer, int percent, MarkerShadowPatch? shadow)
    {
        if (percent <= 0 || !layer.Active || layer.ownWaypoints.Count == 0) return;
        if (opacity != percent)
        {
            ClearMasks();
            client.Render.LoadOrUpdateTextureFromRgba(Pixels(percent), false, 1, ref texture);
            opacity = percent;
        }
        float radius = Radius((int)Math.Ceiling(20f * RuntimeEnv.GUIScale), map.ZoomLevel, WaypointMapComponent.IconScale);
        if (radius <= 0) return;
        var bounds = map.Bounds;
        foreach (var point in layer.ownWaypoints)
        {
            if (point?.Position == null) continue;
            map.TranslateWorldPosToViewPos(point.Position, ref screen);
            if (point.Pinned) map.ClampButPreserveAngle(ref screen, 2);
            else if (screen.X < 0 || screen.X > bounds.InnerWidth || screen.Y < 0 || screen.Y > bounds.InnerHeight) continue;
            bool white = WhiteBehind(point.Color);
            client.Render.Render2DTexture(Mask(point.Icon).TextureId, (float)(bounds.renderX + screen.X) - radius,
                (float)(bounds.renderY + screen.Y) - radius, radius * 2, radius * 2, 55,
                white ? White : Black);
            if (white) shadow?.White.Add(point);
        }
    }

    public void Dispose()
    {
        ClearMasks();
        texture.Dispose();
    }
}
