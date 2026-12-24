using System.Collections.Concurrent;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

public sealed class AtlasTerrainLayer : MapLayer
{
    private readonly ICoreClientAPI client;
    private readonly Modules.Utils.ModDebug diagnostics;
    private readonly ClientSurface sampler;
    private readonly AtlasStore store;
    private readonly TerrainTextures textures;
    private readonly TranslocatorMap translocators;
    private TerrainView? view;
    private readonly ChunkQueue dirty = new(4096);
    private readonly Queue<(int X, int Z, ulong Missing)> reads = new();
    private readonly KnownGaps knownGaps = new();
    private readonly RecentTerrain recent = new(16);
    private readonly Queue<(ChunkAddress Address, ChunkImage Image)> hits = new();
    private int reusedChunks;
    private int requestedSections;
    private readonly CaptureRetries retry = new(4096);
    private readonly HeightWait heights = new(4096);
    private readonly ChunkQueue loaded = new(4096);
    private readonly TerrainRepair repair = new();
    private readonly ChunkQueue repairs = new(4096);
    private readonly ConcurrentQueue<(int X, int Z, ulong Bits)> gaps = new();
    private int gapCaptures;
#if SERAPH_INSTRUMENTATION
    private readonly Modules.Diagnostics.Probe probe;
    private long nextSample;
    private string viewKind = "view.cold.ms";
#endif
    private int repaired;
    private readonly HashSet<ChunkAddress> damaged = [];
    private int retried, rejected;
    private long nextCleanup;
    private readonly TerrainWrites writes;
    private readonly Action<List<ChunkWrite>> commit;
    private enum Source { Read, Live, Scan }
    private readonly ConcurrentQueue<(ChunkAddress Address, ChunkImage Image, Source Kind)> ready = new();
    private volatile OverviewScan? overview;
    private volatile bool loadingView;
    private volatile bool overviewOpened;
    private readonly object worker = new();
    private long retryAfter;
    private volatile bool closed;
    private volatile bool enabled;
    private bool seeded;
    private volatile bool reading;
    private bool firstViewDrawn;
    private long viewStarted;
#if DEBUG
    private long nextReport;
    private readonly HashSet<int> reportedScales = [];
#endif

    public override string Title => "Terrain";
    public override string LayerGroupCode => "terrain";
    public override EnumMapAppSide DataSide => EnumMapAppSide.Client;

    private MapNavigation? navigation;
    private readonly AtlasMarkers markers;
    private readonly DepositFilters deposits = new();

    private void RefreshDeposits()
    {
        if (textures.Tint == deposits.Tint) return;
        textures.Recolor(deposits.Tint);
        view = null;
    }

    public override void ComposeDialogExtras(GuiDialogWorldMap dialog, GuiComposer composer)
    {
        const string key = "atlas-navigation";
        // The constructor also composes a full map while initializing the HUD.
        if (!MapNavigation.CanCompose(dialog.IsOpened(), dialog.DialogType == EnumDialogType.Dialog)) return;
        if (composer.GetElement("mapElem") is not GuiElementMap map) return;
        var previous = dialog.Composers[key];
        GuiComposer? pending = null;
        long composeStart = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            var next = new MapNavigation(client, map, dialog, composer,
                ((WorldMapManager)mapSink).LayerGroupPositions, deposits, RefreshDeposits, markers);
            pending = client.Gui.CreateCompo("atlas-navigation", ElementBounds.Fixed(0, 0, 1, 1))
                .AddInteractiveElement(next, "navigation");
            pending.Compose(false);
            composer.AddInteractiveElement(new MapNavigation.Overlay(client, next, pending), "atlas-overlay");
            next.Arrange(composer);
            composer.ReCompose();
            dialog.Composers[key] = pending;
            navigation = next;
            // On the first HUD -> full transition the HUD already owns the first
            // input slot. Keep the map after the toolbar in dispatch order.
            if (previous == null && dialog.SingleComposer is { } hud)
            {
                dialog.Composers.Remove("single");
                dialog.SingleComposer = hud;
            }
            previous?.Dispose();
            next.Bind(pending);
            pending = null;
            if (diagnostics.Enabled)
                client.Logger.Notification("[SeraphAtlas] Full map controls ready in {0:F2} ms.",
                    System.Diagnostics.Stopwatch.GetElapsedTime(composeStart).TotalMilliseconds);
        }
        catch (Exception error)
        {
            client.Logger.Error("[SeraphAtlas] Navigation unavailable: {0}", error);
            pending?.Dispose();
            if (previous != null && dialog.Composers[key] == previous)
            {
                dialog.Composers.Remove(key);
                navigation = null;
                previous.Dispose();
            }
        }
    }

    // Vanilla dispatches releases to marker layers before the dialog's controls.
    public override void OnMouseUpClient(MouseEvent args, GuiElementMap mapElem) =>
        navigation?.Release(mapElem, args);

    public override void OnMouseMoveClient(MouseEvent args, GuiElementMap mapElem, System.Text.StringBuilder hoverText)
    {
        if (navigation?.IsCurrent(mapElem) == true)
        {
            AtlasLayout.RemoveCoordinates(hoverText);
            navigation.SurveyHover(args, hoverText);
            if (enabled && Active && deposits.Translocators && navigation.BrowsingMap)
                translocators.Hover(mapElem, args, hoverText);
        }
    }

    public AtlasTerrainLayer(ICoreAPI api, IWorldMapManager manager) : base(api, manager)
    {
        client = (ICoreClientAPI)api;
        var atlas = api.ModLoader.GetModSystem<AtlasSystem>();
        diagnostics = atlas.Diagnostics;
        markers = new(client, (WorldMapManager)manager, atlas.Config);
        store = atlas.Claim();
        translocators = new(client, atlas.TranslocatorPath, atlas.Config);
        writes = new(store);
        commit = Commit;
        sampler = new(client);
        textures = new(client);
#if SERAPH_INSTRUMENTATION
        textures.Probe = probe = Modules.Diagnostics.Probe.For(client, "atlas.client");
#endif
    }

    public override void OnLoaded()
    {
        client.Event.ChunkDirty += Changed;
        client.Event.ChatMessage += OnChat;
        markers.Start();
#if SERAPH_INSTRUMENTATION
        probe.Count("terrain.active", 1);
#endif
        client.Logger.Notification("[SeraphAtlas] Terrain layer active. Storage: {0}.", store.Format);
    }

    private void OnChat(int group, string message, EnumChatType type, string data)
    {
        if (closed || !TerrainWrites.IsSave(group, message, type)) return;
        writes.RequestSave();
        diagnostics.Log("Storage", "World save requested.");
    }

    private void Changed(Vec3i pos, IWorldChunk chunk, EnumChunkDirtyReason reason)
    {
        if (closed) return;
        lock (dirty)
        {
            dirty.Add(new(pos.X, pos.Z));
            dirty.Add(new(pos.X + 1, pos.Z));
            dirty.Add(new(pos.X, pos.Z + 1));
        }
    }

    private void UpdateView(GuiElementMap map)
    {
        var bounds = map.CurrentBlockViewBounds;
        var next = TerrainView.From(bounds.X1, bounds.Z1, bounds.X2, bounds.Z2);
        if (view is { } old && old.Size == next.Size &&
            old.Min.Page(old.Size) == next.Min.Page(next.Size) &&
            old.Max.Page(old.Size) == next.Max.Page(next.Size)) return;
        view = next;
        loadingView = true;
        if (next.Size == 512) overviewOpened = true;
        viewStarted = System.Diagnostics.Stopwatch.GetTimestamp();
        textures.SetView(next);
        int cx = (next.Min.X + next.Max.X) / 2, cz = (next.Min.Z + next.Max.Z) / 2;
        var jobs = next.SectionsToLoad(textures.Covered)
            .OrderBy(j => Math.Abs(j.X + 4 - cx) + Math.Abs(j.Z + 4 - cz)).ToArray();
        lock (reads)
        {
            reads.Clear();
            gaps.Clear();
            hits.Clear();
            foreach (var job in jobs)
            {
                ulong mask = knownGaps.ToRead(job.X, job.Z, job.Missing);
                ulong absent = job.Missing & ~mask;
                if (mask != 0) mask = recent.TakeHits(job.X, job.Z, mask, hits);
                if (mask != 0) reads.Enqueue((job.X, job.Z, mask));
                if (absent != 0 && gaps.Count < 2048) gaps.Enqueue((job.X, job.Z, absent));
            }
            requestedSections = reads.Count;
            reusedChunks = hits.Count;
#if SERAPH_INSTRUMENTATION
            viewKind = jobs.Length != 0 ? "view.cold.ms" :
                !firstViewDrawn && textures.Prepared > 0 ? "view.preloaded.ms" : "view.reused.ms";
#endif
        }
    }

    public override void OnMapClosedClient()
    {
        hits.Clear();
        view = null;
        loadingView = false;
        viewStarted = 0;
        gaps.Clear();
        textures.SetView(null);
        lock (reads) reads.Clear();
    }

    public override void OnTick(float dt)
    {
        enabled = !closed && AtlasSystem.Allowed(client, (WorldMapManager)mapSink);
        markers.UpdateScale(enabled);
        if (!enabled) return;
        translocators.Observe();
#if SERAPH_INSTRUMENTATION
        if (Environment.TickCount64 >= nextSample)
        {
            nextSample = Environment.TickCount64 + 1000;
            probe.Count("pages", textures.Count);
            probe.Count("ready", ready.Count);
            probe.Count("snapshots", writes.Snapshots.Count);
            probe.Count("gaps", gaps.Count);
            probe.Count("retries.total", retried);
            probe.Count("repairs.total", repaired);
        }
#endif
#if DEBUG
        if (diagnostics.Enabled && Environment.TickCount64 >= nextReport)
        {
            nextReport = Environment.TickCount64 + 30000;
            client.Logger.Notification("[SeraphAtlas] Process RSS {0} MiB, managed {1} MiB, pages {2}, snapshots {3}, ready {4}.",
                Environment.WorkingSet >> 20, GC.GetTotalMemory(false) >> 20, textures.Count, writes.Snapshots.Count, ready.Count);
            ReportBuffers();
            diagnostics.Log("Repair", "Loaded gap candidates {0}, repaired records {1}.", gapCaptures, repaired);
            diagnostics.Log("Capture", "Partial captures {0}, missing height maps {1}; skipped columns: unloaded {2}, air {3}, invalid {4}.",
                sampler.Partial, sampler.NoHeightMap, sampler.Unloaded, sampler.Air, sampler.Invalid);
            diagnostics.Log("Capture", "Retries {0}, below 90% {1}, exhausted {2}.", retried, rejected, retry.Exhausted);
        }
#endif
        DrainReady();
        if (Environment.TickCount64 >= nextCleanup)
        {
            nextCleanup = Environment.TickCount64 + 5000;
            retry.ForgetUnloaded(key => client.World.BlockAccessor.GetMapChunk(key.X, key.Z) == null);
        }
        if (!seeded)
        {
            if (client.World.Player.Entity is not { } player) return;
            var center = ChunkAddress.At(player.Pos.AsBlockPos.X, player.Pos.AsBlockPos.Z);
            overview = new(center);
            lock (dirty)
            {
                for (int r = 0; r <= 8; r++)
                for (int z = -r; z <= r; z++)
                for (int x = -r; x <= r; x++)
                    if (Math.Max(Math.Abs(x), Math.Abs(z)) == r)
                        dirty.Add(new(center.X + x, center.Z + z));
            }
            seeded = true;
            return;
        }
        if (view != null && !firstViewDrawn) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        heights.Poll(Environment.TickCount64, key =>
            client.World.BlockAccessor.GetMapChunk(key.X, key.Z)?.RainHeightMap is { Length: 1024 }, loaded);
        for (int i = 0; i < 8 && gaps.TryDequeue(out var section); i++)
        {
            for (ulong bits = section.Bits; bits != 0; bits &= bits - 1)
            {
                int bit = System.Numerics.BitOperations.TrailingZeroCount(bits);
                var key = new ChunkAddress(section.X + bit % 8, section.Z + bit / 8);
                if (!textures.InView(key) || textures.Contains(key) ||
                    client.World.BlockAccessor.GetMapChunk(key.X, key.Z) == null) continue;
                lock (dirty) repairs.Add(key);
                gapCaptures++;
            }
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 1) break;
        }
        for (int i = 0; i < 8 && writes.Snapshots.Count < 32; i++)
        {
            if (!CaptureNext()) break;
            if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 2) break;
        }
    }

    private void DrainReady()
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        // Replay before live observations, so a newer observation always wins.
        while (hits.TryDequeue(out var hit))
        {
            textures.Apply(hit.Address, hit.Image, false);
            if ((hits.Count & 15) == 0 && System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 2) return;
        }
        for (int i = 0; i < 192 && ready.TryDequeue(out var result); i++)
        {
#if SERAPH_INSTRUMENTATION
            using var timing = probe.Time("prepare.ms");
#endif
            recent.Remember(result.Address, result.Image);
            if (result.Kind == Source.Scan)
            {
                textures.Prepare(result.Address, result.Image);
                if (result.Image.Incomplete && client.World.BlockAccessor.GetMapChunk(result.Address.X, result.Address.Z) != null)
                    lock (dirty) repairs.Add(result.Address);
            }
            else if (result.Kind == Source.Live || textures.InView(result.Address))
                textures.Apply(result.Address, result.Image, result.Kind == Source.Live);
            if ((i & 15) == 15 && System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 2) break;
        }
    }

    private bool CaptureNext()
    {
        ChunkAddress address;
        lock (dirty)
        {
            if (loaded.Take(out address)) retried++;
            else if (retry.Take(Environment.TickCount64, out address)) retried++;
            else if (!repairs.Take(out address) && !dirty.Take(out address)) return false;
            else if (retry.Blocked(address) || heights.Contains(address)) return true;
        }
        try
        {
#if SERAPH_INSTRUMENTATION
            var timing = probe.Time("capture.ms");
#endif
            var surface = sampler.Capture(address);
#if SERAPH_INSTRUMENTATION
            timing.Dispose();
#endif
            if (surface == null)
            {
                retry.Reset(address);
                if (NearPlayer(address) || client.World.BlockAccessor.GetMapChunk(address.X, address.Z) != null)
                    heights.Add(address, Environment.TickCount64);
                return true;
            }
            if (surface.Missing <= ChunkAddress.MaxMissing) writes.Snapshots.Enqueue((address, surface));
            else rejected++;
            if (surface.Missing == 0) retry.Reset(address);
            else if (client.World.BlockAccessor.GetMapChunk(address.X, address.Z) != null || NearPlayer(address))
                retry.Failed(address, Environment.TickCount64);
            else retry.Reset(address);
        }
        catch (Exception error)
        {
            retry.Failed(address, Environment.TickCount64);
            api.Logger.Warning("[SeraphAtlas] Skipped surface ({0}).", error.GetType().Name);
        }
        return true;
    }

    private bool NearPlayer(ChunkAddress address)
    {
        if (client.World.Player.Entity is not { } player) return false;
        var pos = player.Pos.AsBlockPos;
        var center = ChunkAddress.At(pos.X, pos.Z);
        return Math.Abs(center.X - address.X) <= 8 && Math.Abs(center.Z - address.Z) <= 8;
    }

    private void ScheduleRepair(ChunkAddress address)
    {
        if (damaged.Count < 4096) damaged.Add(address);
        lock (dirty) repairs.Add(address);
    }

    public override void OnOffThreadTick(float dt)
    {
        if (!enabled || Environment.TickCount64 < retryAfter) return;
        lock (worker)
        {
            if (closed) return;
            try
            {
                if (ready.Count < 256 && writes.Process(Publish, commit))
                    diagnostics.Log("Storage", "World save processed; {0} pending.", writes.Remaining);
                reading = true;
                long started = Environment.TickCount64;
                for (int i = 0; i < 64 && ready.Count <= 192; i++)
                {
                    if (i >= 16 && Environment.TickCount64 - started >= 3) break;
                    (int X, int Z, ulong Missing) job;
                    lock (reads)
                        if (!reads.TryPeek(out job)) break;
#if SERAPH_INSTRUMENTATION
                    var readingSection = probe.Time("read.ms");
#endif
                    ulong missing = writes.ReadSection(job.X, job.Z, job.Missing,
                        (address, image) =>
                        {
                            ready.Enqueue((address, image, Source.Read));
                            if (image.Incomplete)
                            {
                                lock (dirty) repairs.Add(address);
                            }
                        }, ScheduleRepair);
#if SERAPH_INSTRUMENTATION
                    readingSection.Dispose();
#endif
                    lock (reads)
                    {
                        if (missing != 0)
                        {
                            knownGaps.Remember(job.X, job.Z, missing);
                            if (gaps.Count < 2048) gaps.Enqueue((job.X, job.Z, missing));
                        }
                        if (reads.TryPeek(out var current) && current == job) reads.Dequeue();
                    }
                }
                reading = false;
                if (!repair.Complete && overview is { } scan && !loadingView && ready.Count < 32)
                {
                    repair.Step(store, ScheduleRepair, 64, (key, image) =>
                    {
                        if (scan.Include(key) && !overviewOpened && image.Usable && !writes.HasLive(key))
                            ready.Enqueue((key, image, Source.Scan));
                    });
                    if (repair.Complete)
                    {
                        lock (reads) scan.Publish(knownGaps);
                        overview = null;
                        api.Logger.Notification("[SeraphAtlas] Scan: {0} checked, {1} damaged (including {2} empty).",
                            repair.Checked, repair.Damaged, repair.Empty);
                    }
                }
            }
            catch (Exception error)
            {
                retryAfter = Environment.TickCount64 + 5000;
                api.Logger.Warning("[SeraphAtlas] Deferring storage ({0}).", error.GetType().Name);
            }
            finally
            {
                reading = false;
            }
        }
    }

    private void Publish(ChunkWrite item)
    {
        lock (reads)
        {
            knownGaps.Filled(item.Address);
            overview?.Include(item.Address);
        }
        ready.Enqueue((item.Address, item.Image, Source.Live));
    }

    private void Commit(List<ChunkWrite> pending)
    {
#if SERAPH_INSTRUMENTATION
        var saving = probe.Time("commit.ms");
#endif
        store.Commit(pending);
#if SERAPH_INSTRUMENTATION
        saving.Dispose();
#endif
        foreach (var item in pending)
            if (damaged.Remove(item.Address)) repaired++;
    }

    public override void Render(GuiElementMap mapElem, float dt)
    {
        if (!enabled || closed || !Active) return;
        UpdateView(mapElem);
        DrainReady();
        bool drawn = textures.Draw(mapElem);
        navigation?.DrawOverlay(mapElem, textures);
        if (navigation?.IsCurrent(mapElem) == true) navigation.DrawSurvey();
        if (deposits.Translocators) translocators.Draw(mapElem);
        if (drawn && viewStarted != 0 && !reading && ready.IsEmpty && hits.Count == 0)
        {
            lock (reads)
                if (reads.Count != 0 || reading || !ready.IsEmpty) return;
            firstViewDrawn = true;
            double elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(viewStarted).TotalMilliseconds;
#if SERAPH_INSTRUMENTATION
            probe.Count(viewKind, (long)Math.Round(elapsed));
#endif
            loadingView = false;
            if (diagnostics.Enabled)
                client.Logger.Notification("[SeraphAtlas] Cached view ready in {0:F2} ms, zoom {1}, pages {2}, requested sections {3}, reused chunks {4}.",
                    elapsed, mapElem.ZoomLevel, textures.Count, requestedSections, reusedChunks);
            viewStarted = 0;
#if DEBUG
            if (diagnostics.Enabled && view is { } current && reportedScales.Add(current.Size))
            {
                client.Logger.Notification("[SeraphAtlas] First view span {0}: RSS {1} MiB, managed {2} MiB.",
                    current.Size, Environment.WorkingSet >> 20, GC.GetTotalMemory(false) >> 20);
                ReportBuffers();
            }
#endif
        }
    }

    [System.Diagnostics.Conditional("DEBUG")]
    private void ReportBuffers()
    {
        client.Logger.Notification("[SeraphAtlas] Page buffers {0} bytes, uploaded pages {1}, prepared chunks {2}.",
            textures.BufferBytes, textures.Uploaded, textures.Prepared);
    }

    public override void OnShutDown() => Dispose();

    public override void Dispose()
    {
        lock (worker)
        {
            if (closed) return;
            closed = true;
            client.Event.ChunkDirty -= Changed;
            client.Event.ChatMessage -= OnChat;
            markers.Dispose();
            translocators.Dispose();
            try
            {
                writes.Finish(commit);
            }
            catch (Exception error)
            {
                api.Logger.Error("[SeraphAtlas] Final write failed ({0}); {1} unconfirmed snapshots.",
                    error.GetType().Name, writes.Remaining);
            }
            finally
            {
                store.Dispose();
                textures.Dispose();
            }
        }
    }
}
