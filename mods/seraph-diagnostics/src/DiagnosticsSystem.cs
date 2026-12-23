using System.Diagnostics;
using Modules.Diagnostics;
using Modules.Setting;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.GameContent;

namespace SeraphDiagnostics;

public sealed class DiagnosticsSystem : ModSystem, IRenderer
{
    private readonly SettingModuleRuntime settings = new();
    private readonly Options options = new();
    private readonly Stopwatch clock = new();
    private readonly Dictionary<string,object> run = new();
    private ICoreClientAPI api = null!;
    private WorldMapManager? maps;
    private Capture? capture;
    private Session? session;
    private LoadedTexture? panel;
    private Route? route;
    private bool stress;
    private long previous, ready, nextPoll, nextPanel;
    private int frames, openings;
    private float zoom;
    private bool visible, opened, dragging, changed, started, failed, exiting;
    private double frameSum;
    public double RenderOrder => 1.1;
    public int RenderRange => 1;

    public override bool ShouldLoad(EnumAppSide side) => side == EnumAppSide.Client;

    public override void Start(ICoreAPI core)
    {
        if (Environment.GetEnvironmentVariable("SERAPH_DIAGNOSTICS") is not
            ("vanilla-diag" or "atlas-diag" or "qol-diag" or "traders-diag" or "all-diag" or "mp-diag")) return;
        settings.Start(core, Options.Id, Mod.Info.Version);
        settings.RegisterProvider(options);
        started = true;
    }

    public override void StartClientSide(ICoreClientAPI client)
    {
        if (!started || client.ObjectCache.ContainsKey(Probe.Key)) return;
        string profile = Environment.GetEnvironmentVariable("SERAPH_DIAGNOSTICS")!;
        var root = new DirectoryInfo(GamePaths.DataPath);
        string? trial = Environment.GetEnvironmentVariable("SERAPH_TRIAL");
        bool atlasTrial = trial != null && profile is ("atlas-diag" or "all-diag");
        if (root.Name != (atlasTrial ? "mods-sp" : "vanilla-sp")) return;
        api = client;
        settings.StartClientSide(api);
        clock.Start();
        var runtime = root.Parent!;
        if (trial != null)
        {
            if (runtime.Parent?.Name != trial || runtime.Parent.Parent?.Name != "trials" ||
                !trial.StartsWith("trial-", StringComparison.Ordinal) || !Guid.TryParse(trial[6..], out _)) return;
            runtime = runtime.Parent.Parent.Parent!;
        }
        string sessionId = Guid.NewGuid().ToString("N");
        int repetition = 1;
        if (trial != null && Environment.GetEnvironmentVariable("SERAPH_BENCH_SESSION") is { } requested)
        {
            if (!Guid.TryParseExact(requested, "N", out var id) ||
                !int.TryParse(Environment.GetEnvironmentVariable("SERAPH_BENCH_PASS"), out repetition) ||
                repetition is not (1 or 2)) return;
            sessionId = id.ToString("N");
        }
        string directory = Path.Combine(runtime.FullName, "diagnostics", sessionId);
        if (Directory.Exists(directory)) return;
        run["game"] = GameVersion.ShortGameVersion;
        run["profile"] = profile;
        run["setting"] = SettingsVersion.ImplementationVersionString;
        run["mods"] = api.ModLoader.Mods.OrderBy(m => m.Info.ModID).Select(m => $"{m.Info.ModID}@{m.Info.Version}").ToArray();
        run["initial"] = trial ?? "persistent-unverified";
        run["scenario"] = "manual";
        run["repetition"] = repetition;
        try
        {
            session = Session.TryStart(directory, run, () => clock.ElapsedMilliseconds);
            if (session == null) return;
            capture = session.Capture;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            api.Logger.Warning("[SeraphDiagnostics] Report unavailable: {0}", e.GetType().Name);
            return;
        }
        api.ObjectCache[Probe.Key] = (Action<string,string,double>)Feature;
        api.Event.LevelFinalize += Ready;
        api.Event.LeaveWorld += Exit;
        api.Event.RegisterRenderer(this, EnumRenderStage.Ortho, Options.Id);
        SettingsEvents.Committed += Commit;
    }

    private void Feature(string source, string name, double value)
    {
        if (source == "atlas.client" && name == "terrain.active" && value == 1)
            run["atlasActive"] = true;
        if (stress && source == "atlas.client" && name is "pages" or "repairs.total")
            capture?.Record(source, name, value);
        else if (options.Features && capture is { Level: >= Level.Detailed } c)
            c.Record(source, name, value);
    }

    private void Ready()
    {
        bool multiplayer = Environment.GetEnvironmentVariable("SERAPH_DIAGNOSTICS") == "mp-diag";
        if (api.IsSinglePlayer == multiplayer || ready != 0) { failed = true; return; }
        if (settings.ExportEffectiveJson(Options.Id) is { } json) Apply(json);
        maps = api.ModLoader.GetModSystem<WorldMapManager>();
        ready = Math.Max(1, clock.ElapsedMilliseconds);
        run["graphics"] = new {
            api.Render.FrameWidth, api.Render.FrameHeight, distance = api.Settings.Int["viewDistance"],
            fps = api.Settings.Int["maxFps"], vsync = api.Settings.Int["vsyncMode"],
            shadows = api.Settings.Int["shadowMapQuality"], ssaa = api.Settings.Float["ssaa"]
        };
        run["level"] = options.Level.ToString();
        run["categories"] = new { options.ProcessMetrics, options.Map, options.Features };
        api.Input.RegisterHotKey(Options.Id, Lang.Get(Options.Id + ":shortcut"),
            Enum.Parse<GlKeys>(options.Shortcut.ToString()), HotkeyType.GUIOrOtherControls, shiftPressed: true);
        api.Input.SetHotKeyHandler(Options.Id, _ =>
        {
            visible = !visible;
            if (!visible)
            {
                panel?.Dispose();
                panel = null;
            }
            frames = 0;
            frameSum = 0;
            nextPanel = clock.ElapsedMilliseconds + 1000;
            capture?.Record("panel.client", "visible", visible ? 1 : 0);
            if (visible) run["panel"] = true;
            return true;
        });
        var scenario = Environment.GetEnvironmentVariable("SERAPH_ROUTE");
        if (scenario is "map" or "stress" &&
            Environment.GetEnvironmentVariable("SERAPH_TRIAL") != null && options.Map && capture!.Level != Level.Off)
        {
            stress = scenario == "stress";
            route = new(stress);
            run["scenario"] = stress ? "stress-v1" : "map-v2";
        }
        capture!.Record("game.client", "level.ready.ms", ready);
    }

    private void Exit() => exiting = true;

    private void Commit(SettingCommittedEventArgs args)
    {
        if (args.ModId != Options.Id || args.Authority != SettingAuthority.Client) return;
        changed |= ready != 0;
        Apply(args.EffectiveJson);
    }

    private void Apply(Newtonsoft.Json.Linq.JObject json)
    {
        SettingConfigMapper.Apply(json, settings.Manager.GetSchema(Options.Id)!, options, SettingAuthority.Client);
        capture!.Level = options.Level;
        previous = 0;
    }

    public void OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
        if (capture is not { Level: > Level.Off } c || exiting && previous == 0 || failed || route?.Done == true) return;
        long now = clock.ElapsedMilliseconds, stamp = Stopwatch.GetTimestamp();
        double ms = previous == 0 ? 0 : Stopwatch.GetElapsedTime(previous, stamp).TotalMilliseconds;
        previous = stamp;
        if (ms > 0)
        {
            c.Record("frame", exiting ? "exit" : ready == 0 ? "loading" : opened ? "navigation" : "idle", ms);
            if (visible)
            {
                frameSum += ms;
                frames++;
            }
        }
        if (now >= nextPoll)
        {
            nextPoll = now + (c.Level == Level.Trace ? 100 : 1000);
            if (options.ProcessMetrics) Poll(c);
        }
        if (ready == 0 || exiting) return;
        if (options.Map) Observe(now, c);
        if (visible) Draw(now, c);
    }

    private static void Poll(Capture c)
    {
        c.Record("process", "rss.bytes", Environment.WorkingSet);
        c.Record("process", "managed.bytes", GC.GetTotalMemory(false));
        c.Record("process", "allocated.total.bytes", GC.GetTotalAllocatedBytes(false));
        c.Record("process", "cpu.total.ms", Environment.CpuUsage.TotalTime.TotalMilliseconds);
        c.Record("process", "gc0.total", GC.CollectionCount(0));
        c.Record("process", "gc1.total", GC.CollectionCount(1));
        c.Record("process", "gc2.total", GC.CollectionCount(2));
    }

    private void Observe(long now, Capture c)
    {
        var dialog = maps?.worldMapDlg;
        bool full = dialog?.IsOpened() == true && dialog.DialogType == EnumDialogType.Dialog;
        var map = full ? dialog!.SingleComposer?.GetElement("mapElem") as GuiElementMap : null;
        if (opened != full)
        {
            opened = full;
            c.Record("map.client", full ? openings++ == 0 ? "open" : "reopen" : "close", 1);
            zoom = 0;
        }
        if (map != null)
        {
            if (zoom != map.ZoomLevel) c.Record("map.client", "zoom", zoom = map.ZoomLevel);
            if (dragging != map.IsDragingMap)
            {
                dragging = map.IsDragingMap;
                c.Record("map.client", "drag", dragging ? 1 : 0);
            }
        }
        if (route == null || route.Done) return;
        if (api.IsGamePaused || dragging || visible || changed)
        {
            EndRoute(c, true);
            return;
        }
        if (route.Next(now - ready) is not { } action)
        {
            if (route.Done || route.Failed)
            {
                EndRoute(c, route.Failed || full || openings != 11);
            }
            return;
        }
        c.Record("route.client", action, 1);
        if (maps == null || !maps.mapAllowedClient() || (action == "open") == full) failed = true;
        else if (action is "open" or "close") maps.ToggleMap(EnumDialogType.Dialog);
        else if (map == null) failed = true;
        else if (action == "sweep")
        {
            var pos = api.World.Player.Entity.Pos.AsBlockPos;
            pos.X += route.Offset.X;
            pos.Z += route.Offset.Z;
            map.CenterMapTo(pos);
        }
        else if (action.StartsWith("pan", StringComparison.Ordinal))
        {
            var pos = api.World.Player.Entity.Pos.AsBlockPos;
            pos.X += action == "panEast" ? 128 : action == "panWest" ? -128 : 0;
            pos.Z += action == "panNorth" ? -128 : action == "panSouth" ? 128 : 0;
            map.CenterMapTo(pos);
        }
        else
        {
            float step = action switch { "wide" => .25f - zoom, "near" => 4 - zoom, "zoomIn" => .25f, _ => -.25f };
            map.ZoomAdd(step, .5f, .5f);
            if (step != 0 && zoom == map.ZoomLevel) failed = true;
        }
        if (failed) EndRoute(c, true);
    }

    private void EndRoute(Capture c, bool invalid)
    {
        if (!invalid && stress && run["repetition"] is 1)
        {
            var pos = api.World.Player.Entity.Pos.AsBlockPos;
            try
            {
                using var file = File.Open(Path.Combine(GamePaths.DataPath, "stress.target"), FileMode.CreateNew);
                using var writer = new StreamWriter(file);
                writer.Write(FormattableString.Invariant($"{pos.X >> 5},{pos.Z >> 5}"));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { invalid = true; }
        }
        failed = invalid;
        c.Record("route.client", failed ? "failed" : "finished", 1);
        api.ShowChatMessage(Lang.Get(Options.Id + (failed ? ":failed" : ":finished")));
    }

    private void Draw(long now, Capture c)
    {
        long start = Stopwatch.GetTimestamp();
        if (now >= nextPanel)
        {
            nextPanel = now + 1000;
            string text = Lang.Get(Options.Id + ":panel", (int)(frames * 1000 / Math.Max(frameSum, 1)),
                Environment.WorkingSet >> 20, c.Dropped);
            panel?.Dispose();
            panel = api.Gui.TextTexture.GenTextTexture(text, CairoFont.WhiteSmallText());
            frames = 0;
            frameSum = 0;
            c.Record("panel.client", "refresh.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            start = Stopwatch.GetTimestamp();
        }
        if (panel == null) return;
        api.Render.Render2DTexturePremultipliedAlpha(panel.TextureId, 15, 45, panel.Width, panel.Height);
        c.Record("panel.client", "draw.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public override void Dispose()
    {
        if (!started) return;
        started = false;
        if (capture is { } c)
        {
            SettingsEvents.Committed -= Commit;
            api.Event.LevelFinalize -= Ready;
            api.Event.LeaveWorld -= Exit;
            api.Event.UnregisterRenderer(this, EnumRenderStage.Ortho);
            api.ObjectCache.Remove(Probe.Key);
            panel?.Dispose();
            c.Record("game.client", "exit", 1);
            run["changed"] = changed;
            try
            {
                session!.Finish(!failed && ready != 0 && (route == null || route.Done));
                if (c.Error != null) api.Logger.Warning("[SeraphDiagnostics] Writer failed: {0}", c.Error.GetType().Name);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                api.Logger.Warning("[SeraphDiagnostics] Incomplete report: {0}", e.GetType().Name);
            }
        }
        settings.Dispose();
        base.Dispose();
    }
}
