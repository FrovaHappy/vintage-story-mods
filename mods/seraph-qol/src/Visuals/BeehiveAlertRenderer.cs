using Cairo;
using SeraphQoL.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Visuals;

/// <summary>
/// Aggregated, silent bottom-center HUD bee for nearby wild beehives, above the hotbar.
/// </summary>
public sealed class BeehiveAlertRenderer : IRenderer
{
    private static readonly SystemUI.UiTint PulseFill = new(0.35, 0.68, 1, 0.35);
    private static readonly SystemUI.UiTint DistanceFill = new(1, 0.84, 0.34, 1);
    private readonly Vec4f _tint = new(1, 1, 1, 1);
    private const int ScanIntervalMs = 1500;
    private const int StationaryScanIntervalMs = 3000;
    private const int MovementRefreshDistanceBlocks = 4;
    private const int DistanceRefreshIntervalMs = 150;
    private const string IconAssetPath = "textures/icons/beehive.svg";

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLModSystem _modSystem;
    private readonly BeehiveAlertState _state = new();
    private readonly BeehiveHudAnimator _animator = new();
    private readonly List<WorldPoint3> _hives = new();

    private LoadedTexture _iconTexture;
    private LoadedTexture _pulseTexture;
    private LoadedTexture _distanceTexture;
    private long _lastScanMs;
    private BlockPos? _lastScanCenter;
    private long _lastDistanceRefreshMs;
    private int _lastDistance = -1;
    private string _lastDistanceStyle = string.Empty;

    public BeehiveAlertRenderer(ICoreClientAPI capi, SeraphQoLModSystem modSystem)
    {
        _capi = capi;
        _modSystem = modSystem;
        _iconTexture = new LoadedTexture(capi);
        _pulseTexture = new LoadedTexture(capi);
        _distanceTexture = new LoadedTexture(capi);
    }

    public double RenderOrder => 0.99;
    public int RenderRange => 10;

    public void Reset()
    {
        _state.Reset();
        _animator.Reset();
        _hives.Clear();
        _lastScanMs = 0;
        _lastScanCenter = null;
        _lastDistanceRefreshMs = 0;
        _lastDistance = -1;
        _lastDistanceStyle = string.Empty;
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
#if SERAPH_INSTRUMENTATION
        using var timing = Modules.Diagnostics.Probe.For(_capi, "qol.client").Time("beehive.ms");
#endif
        if (stage != EnumRenderStage.Ortho) return;

        IClientWorldAccessor? world = _capi.World;
        EntityPlayer? player = world?.Player?.Entity;
        if (world == null || player == null) return;

        SeraphQoLClientConfig config = _modSystem.ClientConfig;
        if (!config.EnableBeehiveAlert || _modSystem.BeehiveAlertSuppressedByMod)
        {
            _animator.Reset();
            return;
        }

        long nowMs = world.ElapsedMilliseconds;
        BlockPos center = player.Pos.AsBlockPos;
        bool moved = _lastScanCenter == null
            || center.DistanceSqTo(_lastScanCenter.X, _lastScanCenter.Y, _lastScanCenter.Z)
                > MovementRefreshDistanceBlocks * MovementRefreshDistanceBlocks;
        int scanInterval = moved ? ScanIntervalMs : StationaryScanIntervalMs;
        if (nowMs - _lastScanMs >= scanInterval)
        {
            _lastScanMs = nowMs;
            _lastScanCenter = center.Copy();
            ScanHives(config, center);
        }

        double radius = Math.Max(1.0, config.BeehiveAlertRadius);
        var playerPoint = new WorldPoint3(player.Pos.X, player.Pos.Y, player.Pos.Z);
        BeehiveAlert? detected = BeehiveAlertPlanner.FindNearest(
            playerPoint,
            _hives,
            radius,
            config.BeehiveAlertVerticalRange);

        if (!_state.Update(nowMs, detected, config.BeehiveAlertCooldownMs))
        {
            _animator.Reset();
            return;
        }

        BeehiveAlert? alert = _state.Current;
        if (alert == null) return;

        EnsureIconTexture();
        EnsurePulseTexture();
        if (_iconTexture.TextureId <= 0) return;

        int frameWidth = _capi.Render.FrameWidth;
        int frameHeight = _capi.Render.FrameHeight;
        if (frameWidth <= 0 || frameHeight <= 0) return;

        BeehivePulseFrame pulse = _animator.Advance(nowMs, alert.Intensity);

        float iconSize = (float)GuiElement.scaled(Math.Clamp(
            config.BeehiveAlertIconSize,
            SeraphQoLClientConfig.MinBeehiveAlertIconSize,
            SeraphQoLClientConfig.MaxBeehiveAlertIconSize));
        float centerX = frameWidth * 0.5f;
        float iconBottom = frameHeight - (float)GuiElement.scaled(120.0);
        float centerY = iconBottom - (iconSize * 0.5f);

        if (pulse.PulseAlpha > 0.001 && _pulseTexture.TextureId > 0)
        {
            float pulseSize = iconSize * (float)pulse.PulseScale;
            _capi.Render.Render2DTexturePremultipliedAlpha(
                _pulseTexture.TextureId,
                centerX - (pulseSize * 0.5f),
                centerY - (pulseSize * 0.5f),
                pulseSize,
                pulseSize,
                50f,
                Tint((float)pulse.PulseAlpha));
        }

        if (pulse.BeeAlpha > 0.001)
        {
            _capi.Render.Render2DTexturePremultipliedAlpha(
                _iconTexture.TextureId,
                centerX - (iconSize * 0.5f),
                centerY - (iconSize * 0.5f),
                iconSize,
                iconSize,
                60f,
                Tint((float)pulse.BeeAlpha));
        }

        if (config.BeehiveAlertShowDistance)
        {
            RenderDistance(alert, config, nowMs, frameWidth, centerY - (iconSize * 0.5f));
        }
    }

    private void RenderDistance(
        BeehiveAlert alert,
        SeraphQoLClientConfig config,
        long nowMs,
        int frameWidth,
        float iconTop)
    {
        int distance = (int)Math.Round(alert.Distance, MidpointRounding.AwayFromZero);
        string style = config.BeehiveAlertFontSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!string.Equals(style, _lastDistanceStyle, StringComparison.Ordinal))
        {
            _lastDistanceStyle = style;
            _lastDistance = -1;
        }

        if (nowMs - _lastDistanceRefreshMs >= DistanceRefreshIntervalMs)
        {
            _lastDistanceRefreshMs = nowMs;
            if (distance != _lastDistance)
            {
                _lastDistance = distance;
                RebuildDistanceTexture(distance, config.BeehiveAlertFontSize);
            }
        }

        if (_distanceTexture.TextureId <= 0) return;

        float gap = (float)GuiElement.scaled(8.0);
        float labelX = (frameWidth - _distanceTexture.Width) * 0.5f;
        float labelY = iconTop - gap - _distanceTexture.Height;
        _capi.Render.Render2DTexturePremultipliedAlpha(
            _distanceTexture.TextureId,
            labelX,
            labelY,
            _distanceTexture.Width,
            _distanceTexture.Height,
            70f,
            Tint(1));
    }

    private void ScanHives(SeraphQoLClientConfig config, BlockPos center)
    {
        _hives.Clear();

        int radius = Math.Clamp(config.BeehiveAlertRadius, SeraphQoLClientConfig.MinBeehiveAlertRadius, SeraphQoLClientConfig.MaxBeehiveAlertRadius);
        int vertical = Math.Clamp(config.BeehiveAlertVerticalRange, SeraphQoLClientConfig.MinBeehiveAlertVerticalRange, SeraphQoLClientConfig.MaxBeehiveAlertVerticalRange);

        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dy = -vertical; dy <= vertical; dy++)
                {
                    var pos = new BlockPos(center.X + dx, center.Y + dy, center.Z + dz);
                    Block? block = _capi.World.BlockAccessor.GetBlock(pos);
                    string? path = block?.Code?.Path;
                    if (path == null || !path.Contains("beehive", StringComparison.OrdinalIgnoreCase)) continue;

                    _hives.Add(new WorldPoint3(pos.X + 0.5, pos.Y + 0.5, pos.Z + 0.5));
                }
            }
        }
    }

    private void EnsureIconTexture()
    {
        if (_iconTexture.TextureId > 0) return;

        var asset = new AssetLocation(SeraphQoLLang.Domain, IconAssetPath);
        if (_capi.Assets.TryGet(asset) == null) return;

        int size = Math.Max(48, (int)GuiElement.scaled(128.0));
        LoadedTexture? loaded = _capi.Gui.LoadSvg(asset, size, size, size, size, null);
        if (loaded == null) return;

        _iconTexture.Dispose();
        _iconTexture = loaded;
    }

    private void EnsurePulseTexture()
    {
        if (_pulseTexture.TextureId > 0) return;

        int size = Math.Max(48, (int)GuiElement.scaled(128.0));
        using var surface = new ImageSurface(Format.Argb32, size, size);
        using var ctx = new Context(surface);
        ctx.Operator = Operator.Clear;
        ctx.Paint();
        ctx.Operator = Operator.Over;

        double center = size * 0.5;
        double radius = size * 0.42;

        PulseFill.Apply(ctx);
        ctx.Arc(center, center, radius, 0.0, Math.PI * 2.0);
        ctx.Fill();

        _capi.Gui.LoadOrUpdateCairoTexture(surface, true, ref _pulseTexture);
    }

    private Vec4f Tint(float alpha)
    {
        _tint.A = alpha;
        return _tint;
    }

    private void RebuildDistanceTexture(int distance, int fontSize)
    {
        string text = SeraphQoLLang.Get("beehive-distance", distance);
        CairoFont font = _modSystem.ClientTheme.HudFont(
            Math.Clamp(fontSize, SeraphQoLClientConfig.MinBeehiveAlertFontSize, SeraphQoLClientConfig.MaxBeehiveAlertFontSize));

        TextExtents extents = font.GetTextExtents(text);
        int padding = Math.Max(2, (int)Math.Ceiling(GuiElement.scaled(3.0)));
        int shadow = Math.Max(1, (int)Math.Round(GuiElement.scaled(1.5)));
        int width = Math.Max(8, (int)Math.Ceiling(extents.Width + (padding * 2.0) + (shadow * 2.0)));
        int height = Math.Max(8, (int)Math.Ceiling(extents.Height + (padding * 2.0) + (shadow * 2.0)));

        using var surface = new ImageSurface(Format.Argb32, width, height);
        using var ctx = new Context(surface);
        ctx.Operator = Operator.Clear;
        ctx.Paint();
        ctx.Operator = Operator.Over;

        font.SetupContext(ctx);
        double baseline = padding + (extents.Height * 0.85);

        _modSystem.ClientTheme.HudShadow.Apply(ctx);
        ctx.MoveTo(padding + shadow, baseline + shadow);
        ctx.ShowText(text);

        _modSystem.ClientTheme.HudSoftShadow.Apply(ctx);
        ctx.MoveTo(padding + (shadow * 0.5), baseline + (shadow * 0.5));
        ctx.ShowText(text);

        DistanceFill.Apply(ctx);
        ctx.MoveTo(padding, baseline);
        ctx.ShowText(text);

        _capi.Gui.LoadOrUpdateCairoTexture(surface, true, ref _distanceTexture);
    }

    public void Dispose()
    {
        _iconTexture.Dispose();
        _pulseTexture.Dispose();
        _distanceTexture.Dispose();
    }
}
