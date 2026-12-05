using Cairo;
using SeraphQoL.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphQoL.Compass;

/// <summary>
/// Borderless compass strip: gold line with outward arrowheads, SVG diamond bearings,
/// projected waypoint icons and the distance of the centered waypoint.
/// </summary>
public sealed class CompassHudRenderer : IRenderer
{
    private const string DiamondAssetPath = "textures/compass/direction-marker.svg";
    private const int WaypointRefreshIntervalMs = 1000;

    private static readonly double[] Gold = [0.949, 0.863, 0.627, 1.0];
    private static readonly double[] DistanceFill = [0.949, 0.949, 0.949, 1.0];
    private static readonly double[] DarkOutline = [0.169, 0.122, 0.071, 0.95];

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLModSystem _modSystem;
    private readonly List<CompassWaypointCandidate> _waypoints = [];
    private readonly Dictionary<CompassDirection, LoadedTexture> _labelTextures = [];

    private LoadedTexture _lineTexture;
    private LoadedTexture _distanceTexture;
    private LoadedTexture _diamondTexture;
    private LoadedTexture _fallbackIconTexture;

    private WaypointMapLayer? _waypointLayer;
    private Dictionary<string, LoadedTexture>? _iconTextures;
    private bool _waypointsDirty = true;
    private bool _fallbackIconAttempted;
    private long _lastWaypointRefreshMs;

    private int _lineTextureWidth = -1;
    private double _lineTextureScale = -1.0;
    private double _diamondGuiScale = -1.0;
    private double _labelScale = -1.0;
    private string _labelLanguage = string.Empty;
    private int _distanceMeters = -1;
    private double _distanceScale = -1.0;

    public CompassHudRenderer(ICoreClientAPI capi, SeraphQoLModSystem modSystem)
    {
        _capi = capi;
        _modSystem = modSystem;
        _lineTexture = new LoadedTexture(capi);
        _distanceTexture = new LoadedTexture(capi);
        _diamondTexture = new LoadedTexture(capi);
        _fallbackIconTexture = new LoadedTexture(capi);
    }

    public double RenderOrder => 0.5;
    public int RenderRange => 10;

    public void InvalidateWaypoints()
    {
        _waypointsDirty = true;
        _iconTextures = null;
    }

    public void Reset()
    {
        _waypoints.Clear();
        _waypointsDirty = true;
        _waypointLayer = null;
        _iconTextures = null;
        _lastWaypointRefreshMs = 0;
        _lineTextureWidth = -1;
        _lineTextureScale = -1.0;
        _diamondGuiScale = -1.0;
        _labelScale = -1.0;
        _labelLanguage = string.Empty;
        _distanceMeters = -1;
        _distanceScale = -1.0;
        _fallbackIconAttempted = false;

        ClearLabelTextures();
        _lineTexture.Dispose();
        _distanceTexture.Dispose();
        _diamondTexture.Dispose();
        _fallbackIconTexture.Dispose();
        _lineTexture = new LoadedTexture(_capi);
        _distanceTexture = new LoadedTexture(_capi);
        _diamondTexture = new LoadedTexture(_capi);
        _fallbackIconTexture = new LoadedTexture(_capi);
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
        if (stage != EnumRenderStage.Ortho) return;

        try
        {
            RenderFrame();
        }
        catch (Exception ex)
        {
            _capi.Logger.Error("[SeraphQoL:Compass] Render failed: {0}", ex);
        }
    }

    private void RenderFrame()
    {
        SeraphQoLClientConfig config = _modSystem.ClientConfig;
        if (!config.EnableCompass)
        {
            return;
        }

        if (_capi.HideGuis)
        {
            return;
        }

        IClientWorldAccessor? world = _capi.World;
        IClientPlayer? clientPlayer = world?.Player;
        EntityPlayer? player = clientPlayer?.Entity;
        if (world == null || clientPlayer == null || player == null)
        {
            return;
        }

        int frameWidth = _capi.Render.FrameWidth;
        int frameHeight = _capi.Render.FrameHeight;
        if (frameWidth <= 0 || frameHeight <= 0)
        {
            return;
        }

        double guiScale = GuiElement.scaled(1.0);
        if (guiScale <= 0.0)
        {
            return;
        }

        double scale = CompassGeometry.NormalizeScale(config.CompassScale);
        double frameWidthGui = frameWidth / guiScale;
        double marginGui = frameWidthGui * (config.CompassHorizontalMargin / 100.0);
        (float stripLeftGui, _, float stripWidthGui) = CompassGeometry.ComputeHorizontalStrip(
            (float)frameWidthGui,
            marginGui,
            scale);

        if (stripWidthGui < CompassGeometry.MinimumStripWidth * scale)
        {
            return;
        }

        float stripLeft = (float)(stripLeftGui * guiScale);
        float stripWidth = (float)(stripWidthGui * guiScale);
        float lineMargin = (float)(marginGui * guiScale);
        float lineY = (float)(CompassGeometry.ComputeLineY(config.CompassVerticalOffset, scale) * guiScale);

        int fov = _capi.Settings.Int["fieldOfView"];
        if (fov <= 0)
        {
            fov = (int)CompassPlanner.DefaultFieldOfViewDegrees;
        }

        CompassPlan plan;
        try
        {
            plan = CompassPlanner.BuildPlan(
                GetWaypointSnapshot(world.ElapsedMilliseconds),
                player.Pos.X,
                player.Pos.Y,
                player.Pos.Z,
                clientPlayer.CameraYaw,
                fov,
                stripLeft,
                stripWidth,
                config.CompassShowUnpinned,
                config.CompassMaxWaypointDistance);
        }
        catch (Exception ex)
        {
            _capi.Logger.Error("[SeraphQoL:Compass] Waypoint projection failed: {0}", ex);
            plan = new CompassPlan
            {
                HeadingDegrees = CompassPlanner.BearingFromCameraYaw(clientPlayer.CameraYaw),
                SpanDegrees = CompassPlanner.VisibleSpanDegrees(fov),
                StripLeft = stripLeft,
                StripWidth = stripWidth
            };
        }

        float opacity = (float)Math.Clamp(config.CompassOpacity, SeraphQoLClientConfig.MinCompassOpacity, SeraphQoLClientConfig.MaxCompassOpacity);
        var opacityColor = new Vec4f(1f, 1f, 1f, opacity);

        DrawLine(frameWidth, lineMargin, lineY, scale, opacityColor);
        DrawDirections(plan, config, lineY, scale, opacity);

        if (config.CompassShowWaypoints)
        {
            DrawWaypoints(plan, lineY, scale, opacity);
        }
    }

    private IReadOnlyList<CompassWaypointCandidate> GetWaypointSnapshot(long nowMs)
    {
        if (!_waypointsDirty && nowMs - _lastWaypointRefreshMs < WaypointRefreshIntervalMs)
        {
            return _waypoints;
        }

        _lastWaypointRefreshMs = nowMs;
        _waypointsDirty = false;
        _waypoints.Clear();
        _waypointLayer = null;
        _iconTextures = null;

        WorldMapManager? map = _capi.ModLoader.GetModSystem<WorldMapManager>();
        WaypointMapLayer? layer = map?.MapLayers?.OfType<WaypointMapLayer>().FirstOrDefault();
        if (layer == null)
        {
            return _waypoints;
        }

        if (layer.texturesByIcon == null)
        {
            layer.reloadIconTextures();
        }

        _waypointLayer = layer;
        _iconTextures = layer.texturesByIcon;

        List<Waypoint>? ownWaypoints = layer.ownWaypoints;
        if (ownWaypoints == null)
        {
            return _waypoints;
        }

        // Stable copy: the layer list can be rebuilt while we are rendering.
        Waypoint[] snapshot = ownWaypoints.ToArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            Waypoint waypoint = snapshot[i];
            _waypoints.Add(new CompassWaypointCandidate(
                waypoint.Position.X,
                waypoint.Position.Y,
                waypoint.Position.Z,
                waypoint.Icon ?? string.Empty,
                waypoint.Color,
                waypoint.Pinned));
        }

        return _waypoints;
    }

    private void DrawLine(int frameWidth, float margin, float lineY, double scale, Vec4f color)
    {
        float width = frameWidth - (margin * 2f);
        if (width < 1f) return;

        int textureWidth = Math.Max(1, (int)Math.Ceiling(width));
        int textureHeight = Math.Max(1, (int)Math.Ceiling(GuiElement.scaled(18.0 * scale)));
        if (_lineTexture.TextureId > 0
            && _lineTextureWidth == textureWidth
            && Math.Abs(_lineTextureScale - scale) < 0.000001)
        {
            _capi.Render.Render2DTexturePremultipliedAlpha(
                _lineTexture.TextureId,
                margin,
                lineY - (textureHeight * 0.5f),
                textureWidth,
                textureHeight,
                40f,
                color);
            return;
        }

        using var surface = new ImageSurface(Format.Argb32, textureWidth, textureHeight);
        using var ctx = new Context(surface);
        ctx.Operator = Operator.Clear;
        ctx.Paint();
        ctx.Operator = Operator.Over;

        double centerY = textureHeight * 0.5;
        double inset = GuiElement.scaled(CompassGeometry.HorizontalInset * scale);
        double lineWidth = Math.Max(1.0, GuiElement.scaled(2.0 * scale));
        double outlineWidth = Math.Max(1.0, GuiElement.scaled(1.0 * scale));
        double arrowWidth = Math.Max(1.0, GuiElement.scaled(12.0 * scale));
        double arrowHeight = Math.Max(1.0, GuiElement.scaled(9.0 * scale));
        double lineLeft = Math.Min(inset, textureWidth * 0.5);
        double lineRight = Math.Max(textureWidth - inset, textureWidth * 0.5);

        // Dark outline under the gold line.
        ctx.LineWidth = lineWidth + (outlineWidth * 2.0);
        ctx.SetSourceRGBA(0.169, 0.122, 0.071, 0.95);
        ctx.MoveTo(lineLeft, centerY);
        ctx.LineTo(lineRight, centerY);
        ctx.Stroke();

        ctx.LineWidth = lineWidth;
        ctx.SetSourceRGBA(0.949, 0.863, 0.627, 1.0);
        ctx.MoveTo(lineLeft, centerY);
        ctx.LineTo(lineRight, centerY);
        ctx.Stroke();

        DrawArrowhead(ctx, lineLeft, centerY, arrowWidth, arrowHeight, pointingLeft: true);
        DrawArrowhead(ctx, lineRight, centerY, arrowWidth, arrowHeight, pointingLeft: false);

        _capi.Gui.LoadOrUpdateCairoTexture(surface, linearMag: true, ref _lineTexture);
        _lineTextureWidth = textureWidth;
        _lineTextureScale = scale;

        _capi.Render.Render2DTexturePremultipliedAlpha(
            _lineTexture.TextureId,
            margin,
            lineY - (textureHeight * 0.5f),
            textureWidth,
            textureHeight,
            40f,
            color);
    }

    private static void DrawArrowhead(
        Context ctx,
        double baseX,
        double centerY,
        double width,
        double height,
        bool pointingLeft)
    {
        double direction = pointingLeft ? -1.0 : 1.0;
        double tipX = baseX + (direction * width);

        // Dark silhouette first, then a slightly smaller gold triangle on top.
        ctx.MoveTo(tipX, centerY);
        ctx.LineTo(baseX, centerY - (height * 0.5));
        ctx.LineTo(baseX, centerY + (height * 0.5));
        ctx.ClosePath();
        ctx.SetSourceRGBA(0.169, 0.122, 0.071, 0.95);
        ctx.Fill();

        double outline = Math.Max(0.5, GuiElement.scaled(0.75));
        double innerTipX = tipX - (direction * outline);
        double innerBaseX = baseX + (direction * outline);
        double innerHalfHeight = Math.Max(0.5, (height * 0.5) - outline);

        ctx.MoveTo(innerTipX, centerY);
        ctx.LineTo(innerBaseX, centerY - innerHalfHeight);
        ctx.LineTo(innerBaseX, centerY + innerHalfHeight);
        ctx.ClosePath();
        ctx.SetSourceRGBA(0.949, 0.863, 0.627, 1.0);
        ctx.Fill();
    }

    private void DrawDirections(
        CompassPlan plan,
        SeraphQoLClientConfig config,
        float lineY,
        double scale,
        float opacity)
    {
        EnsureDiamondTexture();
        EnsureLabelTextures(scale);

        if (_diamondTexture.TextureId <= 0) return;

        float diamondWidth = (float)GuiElement.scaled(12.0 * scale);
        float diamondHeight = (float)GuiElement.scaled(17.0 * scale);
        float labelY = lineY - (float)GuiElement.scaled(CompassGeometry.LabelOffset * scale);
        var diamondColor = new Vec4f(0.949f, 0.863f, 0.627f, opacity);
        var labelColor = new Vec4f(1f, 1f, 1f, opacity);

        for (int i = 0; i < CompassDirections.All.Length; i++)
        {
            CompassDirection direction = CompassDirections.All[i];
            if (!config.CompassShowOrdinals && direction.IsOrdinal())
            {
                continue;
            }

            double delta = CompassPlanner.SignedDeltaDegrees(direction.BearingDegrees(), plan.HeadingDegrees);
            if (Math.Abs(delta) > plan.SpanDegrees * 0.5)
            {
                continue;
            }

            float x = CompassPlanner.ProjectX(plan.StripLeft, plan.StripWidth, delta, plan.SpanDegrees);

            _capi.Render.Render2DTexturePremultipliedAlpha(
                _diamondTexture.TextureId,
                x - (diamondWidth * 0.5f),
                lineY - (diamondHeight * 0.5f),
                diamondWidth,
                diamondHeight,
                45f,
                diamondColor);

            if (_labelTextures.TryGetValue(direction, out LoadedTexture? label) && label.TextureId > 0)
            {
                _capi.Render.Render2DTexturePremultipliedAlpha(
                    label.TextureId,
                    x - (label.Width * 0.5f),
                    labelY - (label.Height * 0.5f),
                    label.Width,
                    label.Height,
                    46f,
                    labelColor);
            }
        }
    }

    private void DrawWaypoints(
        CompassPlan plan,
        float lineY,
        double scale,
        float opacity)
    {
        if (plan.Waypoints.Count == 0) return;

        EnsureFallbackIconTexture();
        float iconSize = (float)GuiElement.scaled(20.0 * scale);
        float iconY = lineY + (float)GuiElement.scaled(CompassGeometry.WaypointOffset * scale);
        float shadowOffset = (float)GuiElement.scaled(1.5 * scale);

        for (int i = 0; i < plan.Waypoints.Count; i++)
        {
            CompassWaypointPlacement placement = plan.Waypoints[i];
            LoadedTexture? icon = ResolveIcon(placement.Waypoint.Icon);
            if (icon == null || icon.TextureId <= 0)
            {
                icon = _fallbackIconTexture;
            }
            if (icon.TextureId <= 0)
            {
                continue;
            }

            float x = placement.X;
            Vec4f tint = ResolveWaypointColor(placement.Waypoint.Color, opacity);

            _capi.Render.Render2DTexturePremultipliedAlpha(
                icon.TextureId,
                x - (iconSize * 0.5f) + shadowOffset,
                iconY - (iconSize * 0.5f) + shadowOffset,
                iconSize,
                iconSize,
                50f,
                new Vec4f(0f, 0f, 0f, 0.55f * opacity));

            _capi.Render.Render2DTexturePremultipliedAlpha(
                icon.TextureId,
                x - (iconSize * 0.5f),
                iconY - (iconSize * 0.5f),
                iconSize,
                iconSize,
                51f,
                tint);
        }

        SeraphQoLClientConfig config = _modSystem.ClientConfig;
        if (!config.CompassShowDistance || plan.CenterWaypoint == null)
        {
            return;
        }

        CompassWaypointPlacement center = plan.CenterWaypoint.Value;
        EnsureDistanceTexture(center.DistanceMeters, scale);
        if (_distanceTexture.TextureId <= 0) return;

        float distanceY = lineY + (float)GuiElement.scaled(CompassGeometry.DistanceOffset * scale);
        float labelX = center.X - (_distanceTexture.Width * 0.5f);
        float maxX = _capi.Render.FrameWidth - _distanceTexture.Width - (float)GuiElement.scaled(4.0);
        labelX = Math.Clamp(labelX, (float)GuiElement.scaled(4.0), Math.Max((float)GuiElement.scaled(4.0), maxX));

        _capi.Render.Render2DTexturePremultipliedAlpha(
            _distanceTexture.TextureId,
            labelX,
            distanceY - (_distanceTexture.Height * 0.5f),
            _distanceTexture.Width,
            _distanceTexture.Height,
            55f,
            new Vec4f(1f, 1f, 1f, opacity));
    }

    private LoadedTexture? ResolveIcon(string iconCode)
    {
        if (string.IsNullOrEmpty(iconCode) || _iconTextures == null)
        {
            return null;
        }

        if (_iconTextures.TryGetValue(iconCode, out LoadedTexture? texture) && texture != null && texture.TextureId > 0)
        {
            return texture;
        }

        if (_waypointLayer?.WaypointIcons?.InternalDictionary != null
            && _waypointLayer.WaypointIcons.InternalDictionary.TryGetValue(iconCode, out CreateIconTextureDelegate? factory)
            && factory != null)
        {
            LoadedTexture? created = factory();
            if (created != null && created.TextureId > 0)
            {
                _iconTextures[iconCode] = created;
                return created;
            }
        }

        return null;
    }

    private static Vec4f ResolveWaypointColor(int argb, float opacity)
    {
        Vec4f color = ColorUtil.ToRGBAVec4f(argb);
        if (color.A <= 0.001f)
        {
            color = new Vec4f(0.949f, 0.863f, 0.627f, 1f);
        }

        color.A *= opacity;
        return color;
    }

    private void EnsureLabelTextures(double scale)
    {
        string language = _capi.Settings.String["language"] ?? string.Empty;
        bool rebuild = Math.Abs(_labelScale - scale) > 0.000001
            || !string.Equals(_labelLanguage, language, StringComparison.Ordinal);
        if (!rebuild && _labelTextures.Count > 0)
        {
            return;
        }

        ClearLabelTextures();
        _labelScale = scale;
        _labelLanguage = language;

        float fontSize = (float)Math.Max(6.0, 16.0 * scale);
        for (int i = 0; i < CompassDirections.All.Length; i++)
        {
            CompassDirection direction = CompassDirections.All[i];
            string text = SeraphQoLLang.Get(direction.LabelKey());
            _labelTextures[direction] = CreateOutlinedTextTexture(text, fontSize, Gold, DarkOutline);
        }
    }

    private void EnsureDistanceTexture(int meters, double scale)
    {
        if (_distanceTexture.TextureId > 0
            && _distanceMeters == meters
            && Math.Abs(_distanceScale - scale) < 0.000001)
        {
            return;
        }

        _distanceMeters = meters;
        _distanceScale = scale;
        string text = SeraphQoLLang.Get("compass-distance", meters);
        _distanceTexture.Dispose();
        _distanceTexture = CreateOutlinedTextTexture(
            text,
            (float)Math.Max(6.0, 16.0 * scale),
            DistanceFill,
            [0.0, 0.0, 0.0, 0.9]);
    }

    private void EnsureDiamondTexture()
    {
        double guiScale = GuiElement.scaled(1.0);
        if (_diamondTexture.TextureId > 0 && Math.Abs(_diamondGuiScale - guiScale) < 0.000001)
        {
            return;
        }

        var asset = new AssetLocation(SeraphQoLLang.Domain, DiamondAssetPath);
        if (_capi.Assets.TryGet(asset) == null)
        {
            return;
        }

        int width = Math.Max(32, (int)GuiElement.scaled(64.0));
        int height = Math.Max(45, (int)GuiElement.scaled(90.0));
        LoadedTexture? loaded = _capi.Gui.LoadSvg(asset, width, height, width, height, null);
        if (loaded == null)
        {
            return;
        }

        _diamondTexture.Dispose();
        _diamondTexture = loaded;
        _diamondGuiScale = guiScale;
    }

    private void EnsureFallbackIconTexture()
    {
        if (_fallbackIconTexture.TextureId > 0 || _fallbackIconAttempted) return;
        _fallbackIconAttempted = true;

        const int size = 48;
        using var surface = new ImageSurface(Format.Argb32, size, size);
        using var ctx = new Context(surface);
        ctx.Operator = Operator.Clear;
        ctx.Paint();
        ctx.Operator = Operator.Over;

        double center = size * 0.5;
        double radius = (size * 0.5) - 2.0;

        ctx.Arc(center, center, radius, 0.0, Math.PI * 2.0);
        ctx.SetSourceRGBA(0.169, 0.122, 0.071, 0.95);
        ctx.FillPreserve();
        ctx.LineWidth = 2.0;
        ctx.StrokePreserve();
        ctx.SetSourceRGBA(0.949, 0.863, 0.627, 1.0);
        ctx.Fill();

        _capi.Gui.LoadOrUpdateCairoTexture(surface, linearMag: true, ref _fallbackIconTexture);
    }

    private LoadedTexture CreateOutlinedTextTexture(
        string text,
        float fontSize,
        double[] fill,
        double[] outline)
    {
        CairoFont font = CairoFont.WhiteSmallText()
            .WithFontSize(fontSize)
            .WithWeight(FontWeight.Bold);
        TextExtents extents = font.GetTextExtents(text);
        double outlineWidth = Math.Max(1.0, GuiElement.scaled(1.0));
        int padding = Math.Max(1, (int)Math.Ceiling(GuiElement.scaled(2.0) + outlineWidth));
        int width = Math.Max(1, (int)Math.Ceiling(extents.Width + (padding * 2.0)));
        int height = Math.Max(1, (int)Math.Ceiling(extents.Height + (padding * 2.0)));

        using var surface = new ImageSurface(Format.Argb32, width, height);
        using var ctx = new Context(surface);
        ctx.Operator = Operator.Clear;
        ctx.Paint();
        ctx.Operator = Operator.Over;
        font.SetupContext(ctx);

        double baseline = padding + (extents.Height * 0.85);
        for (int ox = -1; ox <= 1; ox++)
        {
            for (int oy = -1; oy <= 1; oy++)
            {
                if (ox == 0 && oy == 0) continue;
                ctx.SetSourceRGBA(outline[0], outline[1], outline[2], outline[3]);
                ctx.MoveTo(padding + (ox * outlineWidth), baseline + (oy * outlineWidth));
                ctx.ShowText(text);
            }
        }

        ctx.SetSourceRGBA(fill[0], fill[1], fill[2], fill[3]);
        ctx.MoveTo(padding, baseline);
        ctx.ShowText(text);

        var texture = new LoadedTexture(_capi);
        _capi.Gui.LoadOrUpdateCairoTexture(surface, linearMag: true, ref texture);
        return texture;
    }

    private void ClearLabelTextures()
    {
        foreach (LoadedTexture texture in _labelTextures.Values)
        {
            texture.Dispose();
        }
        _labelTextures.Clear();
    }

    public void Dispose()
    {
        ClearLabelTextures();
        _lineTexture.Dispose();
        _distanceTexture.Dispose();
        _diamondTexture.Dispose();
        _fallbackIconTexture.Dispose();
    }
}
