using System.Diagnostics;
using Cairo;
using SeraphQoL.Config;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Exploration;

/// <summary>
/// Resalta items en el suelo (EntityItem) con marcadores 2D proyectados y etiquetas opcionales al agacharse.
/// </summary>
public sealed class GroundItemHighlightRenderer : IRenderer
{
    private static readonly SystemUI.UiTint MarkerFill = new(0.82, 0.60, 0.38, 0.55);
    private static readonly SystemUI.UiTint MarkerStroke = new(0.94, 0.74, 0.50, 0.98);
    private readonly TextBackground _labelBackground = new()
    {
        FillColor = [0.10, 0.07, 0.05, 0.82],
        BorderWidth = 1.2,
        BorderColor = [0.90, 0.70, 0.46, 0.95],
        Radius = 3,
        Padding = 4
    };
    private const int MarkerTexSize = 32;
    private const int MaxLabelCacheEntries = 64;
    private const int ScanIntervalMs = 200;

    private static readonly ActionConsumable<Entity> ItemEntityFilter = static entity => entity is EntityItem;

    private readonly ICoreClientAPI _capi;
    private readonly SeraphQoLModSystem _modSystem;
    private LoadedTexture _markerTexture;
    private readonly Dictionary<string, LoadedTexture> _labelTextures = new(StringComparer.Ordinal);
    private readonly LinkedList<string> _labelLru = new();
    private readonly List<GroundItemIndicator> _cachedIndicators = new();
    private readonly List<GroundItemCandidate> _candidates = new();
    private readonly GroundHighlightVisibilityState _visibilityState = new();
    private readonly Vec3d _projectionPoint = new(0, 0, 0);
    private readonly Vec4f _markerTint = new(0, 0, 0, 0);
    private readonly Vec4f _labelTint = new(0, 0, 0, 0);

    private long _lastScanMs;
    private long _lastScanPerfLogMs;
    private long _renderWindowStartedMs;
    private int _renderWindowFrameCount;
    private int _renderWindowMaxIndicators;
    private int _renderWindowProjected;
    private int _renderWindowDrawn;
    private int _renderWindowLabels;
    private long _renderWindowAllocatedBytes;
    private long _renderWindowMaxAllocatedBytes;
    private double _renderWindowTotalMs;
    private double _renderWindowMaxMs;

    public GroundItemHighlightRenderer(ICoreClientAPI capi, SeraphQoLModSystem modSystem)
    {
        _capi = capi;
        _modSystem = modSystem;
        _markerTexture = new LoadedTexture(capi);
    }

    public double RenderOrder => 0.98;
    public int RenderRange => 10;

    public void Reset()
    {
        _visibilityState.Reset();
        _cachedIndicators.Clear();
        ClearLabelCache();
        _renderWindowStartedMs = 0;
        _renderWindowFrameCount = 0;
        _renderWindowMaxIndicators = 0;
        _renderWindowProjected = 0;
        _renderWindowDrawn = 0;
        _renderWindowLabels = 0;
        _renderWindowAllocatedBytes = 0;
        _renderWindowMaxAllocatedBytes = 0;
        _renderWindowTotalMs = 0.0;
        _renderWindowMaxMs = 0.0;
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
#if SERAPH_INSTRUMENTATION
        using var timing = Modules.Diagnostics.Probe.For(_capi, "qol.client").Time("ground.ms");
#endif
        if (stage != EnumRenderStage.Ortho || _capi.World?.Player?.Entity == null) return;

        SeraphQoLClientConfig cfg = _modSystem.ClientConfig;
        if (!cfg.EnableGroundItemHighlight) return;

        EntityPlayer playerEntity = _capi.World.Player.Entity;
        long nowMs = _capi.World.ElapsedMilliseconds;
        bool active = _visibilityState.IsVisible(
            cfg.EnableGroundItemHighlight,
            cfg.AlwaysHighlightGroundItems,
            playerEntity.Controls.Sneak,
            nowMs,
            cfg.GroundItemHighlightDurationSeconds);

        if (!active) return;

        if (nowMs - _lastScanMs >= ScanIntervalMs)
        {
            _lastScanMs = nowMs;
            RefreshCandidates(cfg, nowMs);
        }

        if (_cachedIndicators.Count == 0) return;

        EnsureMarkerTexture();
        if (_markerTexture.TextureId <= 0) return;

        double[]? projMat = _capi.Render.PerspectiveProjectionMat;
        double[]? viewMat = _capi.Render.PerspectiveViewMat;
        int fw = _capi.Render.FrameWidth;
        int fh = _capi.Render.FrameHeight;
        if (projMat == null || viewMat == null || fw <= 0 || fh <= 0) return;

        float markerSize = (float)GuiElement.scaled(18.0);
        long renderStarted = Stopwatch.GetTimestamp();
        long allocatedBefore = _modSystem.Diagnostics.Enabled ? GC.GetAllocatedBytesForCurrentThread() : 0;
        int projectedCount = 0;
        int drawnCount = 0;
        int drawnLabels = 0;
        foreach (GroundItemIndicator ind in _cachedIndicators)
        {
            projectedCount++;
            _projectionPoint.Set(ind.WorldX, ind.WorldY, ind.WorldZ);
            Vec3d projected = MatrixToolsd.Project(
                _projectionPoint,
                projMat,
                viewMat,
                fw,
                fh);

            if (projected.Z <= 0.0) continue;

            float screenX = (float)projected.X - (markerSize * 0.5f);
            float screenY = (float)(fh - projected.Y) - (markerSize * 0.5f);

            if (screenX < -40 || screenX > fw + 40 || screenY < -40 || screenY > fh + 40) continue;

            _markerTint.Set(0.92f, 0.72f, 0.48f, ind.Alpha);
            _capi.Render.Render2DTexturePremultipliedAlpha(
                _markerTexture.TextureId,
                screenX,
                screenY,
                markerSize,
                markerSize,
                50f,
                _markerTint);
            drawnCount++;

            if (ind.ShowLabel)
            {
                LoadedTexture labelTex = GetOrCreateLabelTexture(ind.Label);
                if (labelTex.TextureId > 0)
                {
                    float lx = (float)projected.X - (labelTex.Width * 0.5f);
                    float ly = screenY - labelTex.Height - 2f;
                    _labelTint.Set(1f, 1f, 1f, ind.Alpha);
                    _capi.Render.Render2DTexturePremultipliedAlpha(
                        labelTex.TextureId,
                        lx,
                        ly,
                        labelTex.Width,
                        labelTex.Height,
                        51f,
                        _labelTint);
                    drawnLabels++;
                }
            }
        }

        long allocatedBytes = _modSystem.Diagnostics.Enabled
            ? GC.GetAllocatedBytesForCurrentThread() - allocatedBefore
            : 0;
        LogRenderPerformance(nowMs, renderStarted, projectedCount, drawnCount, drawnLabels, allocatedBytes);
    }

    private void RefreshCandidates(SeraphQoLClientConfig cfg, long nowMs)
    {
        long started = Stopwatch.GetTimestamp();
        long allocatedBefore = _modSystem.Diagnostics.Enabled ? GC.GetAllocatedBytesForCurrentThread() : 0;
        _cachedIndicators.Clear();

        EntityPlayer? playerEntity = _capi.World?.Player?.Entity;
        if (playerEntity == null || _capi.World == null) return;

        int radius = Math.Clamp(cfg.GroundItemHighlightRadius, SeraphQoLClientConfig.MinGroundHighlightRadius, SeraphQoLClientConfig.MaxGroundHighlightRadius);
        Vec3d origin = playerEntity.Pos.XYZ;
        long queryStarted = Stopwatch.GetTimestamp();
        Entity[] nearby = _capi.World.GetEntitiesAround(origin, radius, radius, ItemEntityFilter);
        double queryMs = Stopwatch.GetElapsedTime(queryStarted).TotalMilliseconds;
        if (nearby == null || nearby.Length == 0)
        {
            long allocatedBytes = _modSystem.Diagnostics.Enabled
                ? GC.GetAllocatedBytesForCurrentThread() - allocatedBefore
                : 0;
            LogScanPerformance(nowMs, started, queryMs, 0.0, 0.0, 0, 0, false, allocatedBytes);
            return;
        }

        bool showLabels = cfg.ShowGroundItemNamesOnSneak && (playerEntity.Controls.Sneak || _visibilityState.IsVisible(cfg.EnableGroundItemHighlight, false, false, _capi.World.ElapsedMilliseconds, cfg.GroundItemHighlightDurationSeconds));
        long candidateStarted = Stopwatch.GetTimestamp();
        _candidates.Clear();

        foreach (Entity entity in nearby)
        {
            if (entity is not EntityItem itemEntity || itemEntity.Itemstack?.Collectible?.Code == null) continue;

            string itemCode = showLabels ? itemEntity.Itemstack.Collectible.Code.ToString() : string.Empty;
            string displayName = showLabels ? itemEntity.Itemstack.GetName() : string.Empty;

            double dist = origin.DistanceTo(itemEntity.Pos.XYZ);
            _candidates.Add(new GroundItemCandidate(
                itemEntity.EntityId,
                itemCode,
                displayName,
                itemEntity.Itemstack.StackSize,
                dist,
                itemEntity.Pos.X,
                itemEntity.Pos.Y + 0.35,
                itemEntity.Pos.Z));
        }

        double candidateMs = Stopwatch.GetElapsedTime(candidateStarted).TotalMilliseconds;
        long plannerStarted = Stopwatch.GetTimestamp();
        _cachedIndicators.AddRange(GroundItemHighlightPlanner.BuildIndicators(_candidates, radius, showLabels));
        double plannerMs = Stopwatch.GetElapsedTime(plannerStarted).TotalMilliseconds;

        LogScanPerformance(
            nowMs,
            started,
            queryMs,
            candidateMs,
            plannerMs,
            nearby.Length,
            _candidates.Count,
            showLabels,
            _modSystem.Diagnostics.Enabled ? GC.GetAllocatedBytesForCurrentThread() - allocatedBefore : 0);
    }

    private void LogScanPerformance(
        long nowMs,
        long started,
        double queryMs,
        double candidateMs,
        double plannerMs,
        int entityCount,
        int candidateCount,
        bool showLabels,
        long allocatedBytes)
    {
        double totalMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (!_modSystem.Diagnostics.Enabled) return;

        long minimumIntervalMs = totalMs >= 2.0 ? 1000 : 5000;
        if (nowMs - _lastScanPerfLogMs < minimumIntervalMs) return;

        _lastScanPerfLogMs = nowMs;
        _modSystem.Diagnostics.Log(
            "GroundItem/Perf",
            "stage=scan total={0:0.00}ms alloc={1}B query={2:0.00}ms candidates={3:0.00}ms planner={4:0.00}ms entities={5} candidatesCount={6} indicators={7} labels={8}",
            totalMs,
            allocatedBytes,
            queryMs,
            candidateMs,
            plannerMs,
            entityCount,
            candidateCount,
            _cachedIndicators.Count,
            showLabels);
    }

    private void LogRenderPerformance(
        long nowMs,
        long started,
        int projectedCount,
        int drawnCount,
        int drawnLabels,
        long allocatedBytes)
    {
        double elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if (!_modSystem.Diagnostics.Enabled) return;

        if (_renderWindowStartedMs == 0)
        {
            _renderWindowStartedMs = nowMs;
        }

        _renderWindowFrameCount++;
        _renderWindowMaxIndicators = Math.Max(_renderWindowMaxIndicators, _cachedIndicators.Count);
        _renderWindowProjected += projectedCount;
        _renderWindowDrawn += drawnCount;
        _renderWindowLabels += drawnLabels;
        _renderWindowAllocatedBytes += allocatedBytes;
        _renderWindowMaxAllocatedBytes = Math.Max(_renderWindowMaxAllocatedBytes, allocatedBytes);
        _renderWindowTotalMs += elapsedMs;
        _renderWindowMaxMs = Math.Max(_renderWindowMaxMs, elapsedMs);

        if (nowMs - _renderWindowStartedMs < 1000) return;

        _modSystem.Diagnostics.Log(
            "GroundItem/Perf",
            "stage=render window={0}ms frames={1} avg={2:0.00}ms max={3:0.00}ms avgAlloc={4}B maxAlloc={5}B avgIndicators={6:0.0} maxIndicators={7} avgDrawn={8:0.0} avgLabels={9:0.0}",
            nowMs - _renderWindowStartedMs,
            _renderWindowFrameCount,
            _renderWindowTotalMs / _renderWindowFrameCount,
            _renderWindowMaxMs,
            _renderWindowAllocatedBytes / _renderWindowFrameCount,
            _renderWindowMaxAllocatedBytes,
            (double)_renderWindowProjected / _renderWindowFrameCount,
            _renderWindowMaxIndicators,
            (double)_renderWindowDrawn / _renderWindowFrameCount,
            (double)_renderWindowLabels / _renderWindowFrameCount);

        _renderWindowStartedMs = nowMs;
        _renderWindowFrameCount = 0;
        _renderWindowMaxIndicators = 0;
        _renderWindowProjected = 0;
        _renderWindowDrawn = 0;
        _renderWindowLabels = 0;
        _renderWindowAllocatedBytes = 0;
        _renderWindowMaxAllocatedBytes = 0;
        _renderWindowTotalMs = 0.0;
        _renderWindowMaxMs = 0.0;
    }

    private void EnsureMarkerTexture()
    {
        if (_markerTexture.TextureId > 0) return;

        using var surface = new ImageSurface(Format.Argb32, MarkerTexSize, MarkerTexSize);
        using var ctx = new Context(surface);
        ctx.Operator = Operator.Clear;
        ctx.Paint();
        ctx.Operator = Operator.Over;

        double c = MarkerTexSize * 0.5;
        double r = 10.0;

        ctx.MoveTo(c, c - r);
        ctx.LineTo(c + r, c);
        ctx.LineTo(c, c + r);
        ctx.LineTo(c - r, c);
        ctx.ClosePath();
        MarkerFill.Apply(ctx);
        ctx.FillPreserve();
        MarkerStroke.Apply(ctx);
        ctx.LineWidth = 2.5;
        ctx.Stroke();

        _capi.Gui.LoadOrUpdateCairoTexture(surface, linearMag: true, ref _markerTexture);
    }

    private LoadedTexture GetOrCreateLabelTexture(string text)
    {
        if (_labelTextures.TryGetValue(text, out LoadedTexture? existing))
        {
            _labelLru.Remove(text);
            _labelLru.AddLast(text);
            return existing;
        }

        if (_labelTextures.Count >= MaxLabelCacheEntries && _labelLru.First != null)
        {
            string oldest = _labelLru.First.Value;
            _labelLru.RemoveFirst();
            if (_labelTextures.TryGetValue(oldest, out LoadedTexture? tex))
            {
                _labelTextures.Remove(oldest);
                tex.Dispose();
            }
        }

        LoadedTexture created = _capi.Gui.TextTexture.GenTextTexture(text, _modSystem.ClientTheme.HudFont(), _labelBackground);
        _labelTextures[text] = created;
        _labelLru.AddLast(text);

        return created;
    }

    public void ClearLabelCache()
    {
        foreach (LoadedTexture tex in _labelTextures.Values)
        {
            tex.Dispose();
        }
        _labelTextures.Clear();
        _labelLru.Clear();
    }

    public void Dispose()
    {
        _markerTexture.Dispose();
        ClearLabelCache();
    }
}
