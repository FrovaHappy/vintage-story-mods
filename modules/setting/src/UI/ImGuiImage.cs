using System;
using System.Collections.Generic;
using System.Numerics;
using ImGuiNET;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Modules.Setting;

/// <summary>How an image is fitted into its box. The aspect ratio is always preserved.</summary>
public enum ImGuiImageFit
{
    /// <summary>Letterbox: the whole image stays visible inside the box.</summary>
    Contain,

    /// <summary>The box is fully covered; the overflowing axis is cropped via UVs.</summary>
    Cover,
}

/// <summary>
/// Display options shared by every <see cref="ImGuiImage"/> draw. This is the component
/// contract: the image is always drawn with its aspect ratio preserved, either contained
/// inside the box or covering it with a UV crop. There is intentionally no stretch mode.
/// </summary>
public readonly struct ImGuiImageOptions
{
    public ImGuiImageOptions(ImGuiImageFit fit = ImGuiImageFit.Contain, float alignX = 0.5f, float alignY = 0.5f, Vector4? tint = null)
    {
        Fit = fit;
        AlignX = alignX;
        AlignY = alignY;
        Tint = tint ?? Vector4.One;
    }

    public ImGuiImageFit Fit { get; }
    public float AlignX { get; }
    public float AlignY { get; }
    public Vector4 Tint { get; }

    public static ImGuiImageOptions Default => new();

    internal ImGuiImageOptions Normalized => new(
        Fit,
        Math.Clamp(AlignX, 0f, 1f),
        Math.Clamp(AlignY, 0f, 1f),
        Tint == default ? Vector4.One : Tint);
}

/// <summary>A resolved texture: GL id, source size in pixels (or UV span for atlas items) and UVs.</summary>
public readonly struct ImGuiTextureEntry
{
    public ImGuiTextureEntry(IntPtr textureId, float width, float height, Vector2 uv0, Vector2 uv1)
    {
        TextureId = textureId;
        Width = width;
        Height = height;
        Uv0 = uv0;
        Uv1 = uv1;
    }

    public IntPtr TextureId { get; }
    public float Width { get; }
    public float Height { get; }
    public Vector2 Uv0 { get; }
    public Vector2 Uv1 { get; }

    public bool IsValid => TextureId != IntPtr.Zero && Width > 0f && Height > 0f;
}

/// <summary>
/// Per-dialog texture cache for <see cref="ImGuiImage"/>. The host dialog owns one instance
/// for its lifetime and disposes it with the dialog; the cache clears itself on
/// <c>ReloadTextures</c>. Failures are cached as misses (and logged once), so a broken asset
/// never retries every frame.
/// </summary>
public sealed class ImGuiTextureCache : IDisposable
{
    private readonly ICoreClientAPI _api;
    private readonly Dictionary<string, ImGuiTextureEntry?> _png = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ImGuiTextureEntry?> _svg = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    public ImGuiTextureCache(ICoreClientAPI api)
    {
        _api = api ?? throw new ArgumentNullException(nameof(api));
        _api.Event.ReloadTextures += Clear;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _api.Event.ReloadTextures -= Clear;
        Clear();
    }

    private void Clear()
    {
        _png.Clear();
        _svg.Clear();
    }

    internal bool TryGetPng(AssetLocation loc, out ImGuiTextureEntry entry)
    {
        string key = loc.ToString();
        if (_png.TryGetValue(key, out ImGuiTextureEntry? cached))
        {
            entry = cached ?? default;
            return cached is { } c && c.IsValid;
        }

        entry = default;
        ImGuiTextureEntry? loaded = null;
        try
        {
            // Bitmap path: Render.GetOrLoadTexture(ref) does not reliably fill the ref
            // parameter in VS 1.22, so decode the asset and upload it ourselves.
            IAsset? asset = _api.Assets.TryGet(loc, true);
            using BitmapRef? bmp = asset?.ToBitmap(_api);
            if (bmp != null)
            {
                LoadedTexture tex = null!;
                _api.Render.LoadTexture(bmp, ref tex, true, 0, true);
                if (tex != null && tex.TextureId != 0)
                {
                    loaded = new ImGuiTextureEntry((IntPtr)tex.TextureId, tex.Width, tex.Height, Vector2.Zero, Vector2.One);
                }
            }
        }
        catch (Exception ex)
        {
            _api.Logger.Warning($"[seraphsettinglib] PNG texture '{loc}' failed to load: {ex}");
        }

        if (loaded == null)
        {
            _api.Logger.Warning($"[seraphsettinglib] PNG texture '{loc}' unavailable (missing asset or zero texture id).");
        }

        _png[key] = loaded;
        if (loaded is { } e && e.IsValid)
        {
            entry = e;
            return true;
        }

        return false;
    }

    internal bool TryGetSvg(AssetLocation loc, int rasterSize, int colorArgb, out ImGuiTextureEntry entry)
    {
        string key = $"{loc}|{rasterSize}|{colorArgb:X8}";
        if (_svg.TryGetValue(key, out ImGuiTextureEntry? cached))
        {
            entry = cached ?? default;
            return cached is { } c && c.IsValid;
        }

        entry = default;
        ImGuiTextureEntry? loaded = null;
        try
        {
            // LoadSvg(p2, p3, width, height): p2/p3 are the GL texture size (must be the
            // raster size, 0x0 would upload an empty texture); width/height are the
            // rasterize size. Pass the raster size for both.
            LoadedTexture? tex = _api.Gui.LoadSvg(loc, rasterSize, rasterSize, rasterSize, rasterSize, colorArgb);
            if (tex != null && tex.TextureId != 0)
            {
                loaded = new ImGuiTextureEntry((IntPtr)tex.TextureId, tex.Width, tex.Height, Vector2.Zero, Vector2.One);
            }
            else
            {
                _api.Logger.Warning($"[seraphsettinglib] SVG texture '{loc}' raster {rasterSize}px returned no texture (id={tex?.TextureId}, size={tex?.Width}x{tex?.Height}).");
            }
        }
        catch (Exception ex)
        {
            _api.Logger.Warning($"[seraphsettinglib] SVG texture '{loc}' failed to load: {ex}");
        }

        if (loaded == null)
        {
            _api.Logger.Warning($"[seraphsettinglib] SVG texture '{loc}' unavailable (missing asset or zero texture id).");
        }

        _svg[key] = loaded;
        if (loaded is { } e && e.IsValid)
        {
            entry = e;
            return true;
        }

        return false;
    }
}

/// <summary>
/// Immediate-mode image component for ImGui (VSImGui) windows: renders PNG textures, SVG
/// assets and game item stacks (3D-model items render through their atlas texture position,
/// exactly like vanilla inventory slots). Every draw preserves the aspect ratio: use
/// <see cref="ImGuiImageFit.Contain"/> to letterbox or <see cref="ImGuiImageFit.Cover"/> to
/// fill the box with a UV crop. Cursor variants advance the layout cursor by the box size;
/// rect variants draw into an explicit rectangle (for example over a button face).
/// </summary>
public static class ImGuiImage
{
    private static readonly int[] SvgRasterBuckets = { 24, 48, 96, 192, 384, 768 };

    /// <summary>Draws a PNG texture at the cursor into <paramref name="box"/> and advances the cursor by the box.</summary>
    public static bool DrawPng(ICoreClientAPI capi, ImGuiTextureCache cache, AssetLocation loc, Vector2 box, ImGuiImageOptions? options = null)
    {
        Vector2 min = ImGui.GetCursorScreenPos();
        bool drawn = DrawPngRect(capi, cache, loc, min, min + box, options);
        ImGui.Dummy(box);
        return drawn;
    }

    /// <summary>Draws a tinted SVG at the cursor into <paramref name="box"/> and advances the cursor by the box.</summary>
    public static bool DrawSvg(ICoreClientAPI capi, ImGuiTextureCache cache, AssetLocation loc, Vector2 box, Vector4 tint, ImGuiImageOptions? options = null)
    {
        Vector2 min = ImGui.GetCursorScreenPos();
        bool drawn = DrawSvgRect(capi, cache, loc, min, min + box, tint, options);
        ImGui.Dummy(box);
        return drawn;
    }

    /// <summary>Draws a game item stack at the cursor into <paramref name="box"/> and advances the cursor by the box.</summary>
    public static bool DrawItem(ICoreClientAPI capi, ItemStack stack, Vector2 box, ImGuiImageOptions? options = null)
    {
        Vector2 min = ImGui.GetCursorScreenPos();
        bool drawn = DrawItemRect(capi, stack, min, min + box, options);
        ImGui.Dummy(box);
        return drawn;
    }

    /// <summary>Draws a PNG texture fitted into an explicit rectangle (aspect ratio preserved).</summary>
    public static bool DrawPngRect(ICoreClientAPI capi, ImGuiTextureCache cache, AssetLocation loc, Vector2 rectMin, Vector2 rectMax, ImGuiImageOptions? options = null)
    {
        if (capi == null || cache == null || loc == null) return false;
        if (!cache.TryGetPng(loc, out ImGuiTextureEntry entry)) return false;
        return DrawEntry(entry, rectMin, rectMax, (options ?? ImGuiImageOptions.Default).Normalized);
    }

    /// <summary>
    /// Draws an SVG fitted into an explicit rectangle (aspect ratio preserved). The tint is
    /// baked into the rasterized texture (cached per tint), so the draw-list color stays white.
    /// </summary>
    public static bool DrawSvgRect(ICoreClientAPI capi, ImGuiTextureCache cache, AssetLocation loc, Vector2 rectMin, Vector2 rectMax, Vector4 tint, ImGuiImageOptions? options = null)
    {
        if (capi == null || cache == null || loc == null) return false;
        Vector2 size = rectMax - rectMin;
        int raster = RasterBucket(Math.Max(size.X, size.Y));
        if (!cache.TryGetSvg(loc, raster, ToArgb(tint), out ImGuiTextureEntry entry)) return false;
        ImGuiImageOptions opt = (options ?? ImGuiImageOptions.Default).Normalized;
        return DrawEntry(entry, rectMin, rectMax, new ImGuiImageOptions(opt.Fit, opt.AlignX, opt.AlignY, Vector4.One));
    }

    /// <summary>Draws a game item stack fitted into an explicit rectangle (aspect ratio preserved).</summary>
    public static bool DrawItemRect(ICoreClientAPI capi, ItemStack stack, Vector2 rectMin, Vector2 rectMax, ImGuiImageOptions? options = null)
    {
        if (capi == null || stack?.Collectible == null) return false;

        TextureAtlasPosition pos;
        try
        {
            pos = capi.Render.GetTextureAtlasPosition(stack);
        }
        catch
        {
            return false;
        }

        if (pos.atlasTextureId == 0) return false;

        var entry = new ImGuiTextureEntry(
            (IntPtr)pos.atlasTextureId,
            pos.x2 - pos.x1,
            pos.y2 - pos.y1,
            new Vector2(pos.x1, pos.y1),
            new Vector2(pos.x2, pos.y2));
        return DrawEntry(entry, rectMin, rectMax, (options ?? ImGuiImageOptions.Default).Normalized);
    }

    private static bool DrawEntry(ImGuiTextureEntry entry, Vector2 rectMin, Vector2 rectMax, ImGuiImageOptions options)
    {
        if (!entry.IsValid) return false;
        if (!ComputeFit(rectMin, rectMax - rectMin, entry.Width, entry.Height, entry.Uv0, entry.Uv1, options,
                out Vector2 fitMin, out Vector2 fitMax, out Vector2 fitUv0, out Vector2 fitUv1))
        {
            return false;
        }

        uint col = ImGui.ColorConvertFloat4ToU32(options.Tint);
        ImGui.GetWindowDrawList().AddImage(entry.TextureId, fitMin, fitMax, fitUv0, fitUv1, col);
        return true;
    }

    /// <summary>
    /// Pure aspect-ratio fit: given a box, a source size and source UVs, returns the fitted
    /// rectangle and UVs. Contain letterboxes inside the box; Cover fills the box and crops
    /// the UVs on the overflowing axis, aligned by <paramref name="options"/>.
    /// </summary>
    public static bool ComputeFit(
        Vector2 boxMin, Vector2 boxSize, float srcW, float srcH, Vector2 uv0, Vector2 uv1,
        ImGuiImageOptions options,
        out Vector2 rectMin, out Vector2 rectMax, out Vector2 fitUv0, out Vector2 fitUv1)
    {
        rectMin = boxMin;
        rectMax = boxMin + boxSize;
        fitUv0 = uv0;
        fitUv1 = uv1;

        if (srcW <= 0f || srcH <= 0f || boxSize.X <= 0f || boxSize.Y <= 0f) return false;

        ImGuiImageOptions opt = options.Normalized;
        if (opt.Fit == ImGuiImageFit.Cover)
        {
            float scale = Math.Max(boxSize.X / srcW, boxSize.Y / srcH);
            float dispW = srcW * scale;
            float dispH = srcH * scale;
            float fracX = boxSize.X / dispW;
            float fracY = boxSize.Y / dispH;
            float startX = (1f - fracX) * opt.AlignX;
            float startY = (1f - fracY) * opt.AlignY;
            fitUv0 = new Vector2(
                uv0.X + (uv1.X - uv0.X) * startX,
                uv0.Y + (uv1.Y - uv0.Y) * startY);
            fitUv1 = new Vector2(
                uv0.X + (uv1.X - uv0.X) * (startX + fracX),
                uv0.Y + (uv1.Y - uv0.Y) * (startY + fracY));
            return true;
        }

        float containScale = Math.Min(boxSize.X / srcW, boxSize.Y / srcH);
        float fitW = srcW * containScale;
        float fitH = srcH * containScale;
        rectMin = boxMin + new Vector2((boxSize.X - fitW) * opt.AlignX, (boxSize.Y - fitH) * opt.AlignY);
        rectMax = rectMin + new Vector2(fitW, fitH);
        return true;
    }

    private static int RasterBucket(float displaySize)
    {
        int needed = Math.Max(24, (int)Math.Ceiling(displaySize * 2f));
        foreach (int bucket in SvgRasterBuckets)
        {
            if (bucket >= needed) return bucket;
        }

        return SvgRasterBuckets[^1];
    }

    private static int ToArgb(Vector4 c)
    {
        static int Channel(float v) => (int)(Math.Clamp(v, 0f, 1f) * 255f + 0.5f);
        unchecked
        {
            return (Channel(c.W) << 24) | (Channel(c.X) << 16) | (Channel(c.Y) << 8) | Channel(c.Z);
        }
    }
}
