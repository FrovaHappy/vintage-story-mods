using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

// Handle input before the map, but draw after terrain while the GUI shader is active.
internal sealed partial class MapNavigation : GuiElement
{
    private readonly GuiElementMap map;
    private readonly GuiDialogWorldMap dialog;
    private readonly GuiElementVerticalTabs tabs;
    private readonly List<GuiComposer> parts = [];
    private readonly GuiComposer[] interactive;
    private readonly GuiComposer bar;
    private readonly GuiElementTextInput input;
    private MapSearch? search;
    private GuiComposer? pressed;
    private bool disposed;
    private GuiDialog? positionedDialog;
    private readonly AtlasMarkers markers;

    internal static bool CanCompose(bool open, bool full) => open && full;
    internal bool IsCurrent(GuiElementMap current) => !disposed && current == map && host?.Enabled == true;
    internal bool BrowsingMap => !showPanel && !showSurvey;

    public MapNavigation(ICoreClientAPI client, GuiElementMap map, GuiDialogWorldMap dialog,
        GuiComposer composer, Dictionary<string, double> positions, DepositFilters filters, Action refresh, AtlasMarkers markers)
        : base(client, ElementBounds.Fixed(0, 0, 1, 1))
    {
        this.map = map;
        this.markers = markers;
        this.dialog = dialog;
        this.filters = filters;
        this.refresh = refresh;
        tabs = (GuiElementVerticalTabs)composer.GetElement("verticalTabs");
        try
        {
            bar = Part("search", EnumDialogArea.CenterTop, 0, 17, 486, 34)
                .AddStaticElement(new Symbol(api, Box(0, 0, 486, 34), Symbol.Kind.Search))
                .AddTextInput(Box(1, 1, 392, 32), _ => { }, key: "query")
                .AddSmallButton(Text("search"), Find, Box(403, 1, 82, 32));
            input = bar.GetTextInput("query");
            input.SetMaxLength(128);
            input.SetPlaceHolderText(Text("search-hint"));
            var controls = Part("zoom", EnumDialogArea.RightBottom, -14, -58, 50, 112)
                .AddDialogBG(ElementBounds.Fill, false)
                .AddSmallButton(" ", Center, Box(6, 6, 38, 33))
                .AddSmallButton("+", () => Zoom(0.25f), Box(6, 40, 38, 32))
                .AddSmallButton("−", () => Zoom(-0.25f), Box(6, 73, 38, 33));
            var layers = Part("layers", EnumDialogArea.LeftBottom, 14, -15, 80, 32)
                .AddSmallButton(Text("layers"), TogglePanel, Box(1, 1, 78, 30));
            panel = Layers(positions);
            MakeSurvey();
            interactive = [surveyPanel, grid, panel, layers, controls, bar];
            Readouts();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private static string Text(string key) => Lang.Get("seraphatlas:" + key);
    private static ElementBounds Box(double x, double y, double w, double h) => ElementBounds.Fixed(x, y, w, h);

    private GuiComposer Part(string key, EnumDialogArea anchor, int x, int y, int w, int h)
    {
        var bounds = Box(0, 0, w, h).WithAlignment(anchor).WithFixedAlignmentOffset(x, y);
        var part = api.Gui.CreateCompo("atlas-" + key, bounds);
        bounds.ParentBounds = map.Bounds;
        parts.Add(part);
        return part;
    }

    public void Arrange(GuiComposer composer)
    {
        var (w, h) = AtlasLayout.Size(api.Render.FrameWidth / scaled(1), api.Render.FrameHeight / scaled(1));
        composer.Bounds.Alignment = EnumDialogArea.CenterTop;
        composer.Bounds.fixedOffsetX = 0;
        // CenterTop keeps the previous vertical margin from the vanilla centered dialog.
        composer.Bounds.absMarginY = 0;
        composer.Bounds.fixedOffsetY = AtlasLayout.Top(api.Render.FrameHeight / scaled(1), h);
        map.Bounds.WithFixedSize(w, h);
        foreach (var child in map.Bounds.ParentBounds.ChildBounds)
            if (child.fixedWidth == 1 && child.fixedHeight == 350) child.fixedX = w;
        composer.GetElement("hoverText").Bounds.WithFixedSize(w, h);
        // Preserve the game's toggle handlers, outside the visible and clickable area.
        tabs.Bounds.fixedX = -w - 1000;
        composer.Bounds.MarkDirtyRecursive();
        composer.Bounds.CalcWorldBounds();
        foreach (var part in parts) part.Compose(false);
    }

    private GuiComposer? host;
    public void Bind(GuiComposer pending)
    {
        host = pending;
        dialog.OnOpened += Open;
        dialog.OnClosed += Close;
        Open();
    }

    private void Open()
    {
        host!.Enabled = dialog.DialogType == EnumDialogType.Dialog;
        if (host.Enabled)
        {
            RestoreSurvey();
            HideProspecting();
            if (filters.Chunks || filters.Ore != null) LoadSurvey();
        }
    }

    private void HideProspecting()
    {
        if (dialog.Composers["worldmap-layer-prospecting"] is { } ore) ore.Enabled = false;
    }

    private void Close()
    {
        if (pressed == surveyPanel) SaveSurvey();
        positionedDialog = null;
        ClearOverlay();
        host!.Enabled = false;
        bar.UnfocusOwnElements();
        surveyPanel.UnfocusOwnElements();
        pressed = null;
    }

    private IEnumerable<Place> Places()
    {
        foreach (var layer in map.mapLayers)
            if (layer is WaypointMapLayer { Active: true } markers)
                foreach (var marker in markers.ownWaypoints)
                    if (marker?.Position is { } pos)
                        yield return new(marker.Title, pos.X, pos.Z);
    }

    private bool Find()
    {
        if (api.World.DefaultSpawnPosition is not { } origin) return true;
        var spawn = origin.AsBlockPos;
        var blocks = api.World.BlockAccessor;
        search ??= new(spawn.X, spawn.Z, blocks.MapSizeX, blocks.MapSizeZ);
        if (search.Find(input.GetText(), Places()) is { } target)
        {
            var pos = api.World.Player.Entity.Pos.AsBlockPos;
            pos.X = target.X;
            pos.Z = target.Z;
            Move(pos);
        }
        else api.ShowChatMessage(Lang.Get("seraphatlas:no-match"));
        return true;
    }

    private bool Center() => Move(api.World.Player.Entity.Pos.AsBlockPos);

    private bool Move(BlockPos pos)
    {
        map.CenterMapTo(pos);
        map.EnsureMapFullyLoaded();
        return true;
    }

    private bool Zoom(float change)
    {
        map.ZoomAdd(change, 0.5f, 0.5f);
        return true;
    }

    // Vanilla owns selection, input, focus and every waypoint operation. Move only
    // the existing window once, so dragging it afterwards remains possible.
    private void PositionWaypointDialog()
    {
        if (!markers.MoveDialog || positionedDialog?.IsOpened() == true) return;
        positionedDialog = null;
        if (dialog.Focused) return;
        foreach (var window in api.Gui.OpenedGuis)
        {
            if (window is not (GuiDialogAddWayPoint or GuiDialogEditWayPoint) ||
                !window.Focused || window.SingleComposer?.Bounds is not { } bounds) continue;
            double scale = scaled(1);
            double w = api.Render.FrameWidth / scale, h = api.Render.FrameHeight / scale;
            double width = bounds.OuterWidth / scale, height = bounds.OuterHeight / scale;
            if (AtlasLayout.MarkerDialog(api.Input.MouseX / scale, api.Input.MouseY / scale,
                width, height, w, h) is not { } pos) return;
            bounds.WithAlignment(EnumDialogArea.CenterMiddle)
                .WithFixedAlignmentOffset(pos.X - (w - width) / 2, pos.Y - (h - height) / 2);
            bounds.MarkDirtyRecursive();
            bounds.CalcWorldBounds();
            positionedDialog = window;
            return;
        }
    }

    internal sealed class Overlay(ICoreClientAPI client, MapNavigation controls, GuiComposer host)
        : GuiElement(client, ElementBounds.Fixed(0, 0, 1, 1))
    {
        public override double DrawOrder => 100;

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (!host.Enabled || controls.disposed) return;
            controls.PositionWaypointDialog();
            controls.UpdateReadouts();
            // Native ore and waypoint glyphs sit at z=60; composers start at 50.
            api.Render.GlPushMatrix();
            try
            {
                api.Render.GlTranslate(0f, 0f, 20f);
                foreach (var part in controls.parts)
                    if (controls.Visible(part)) part.Render(deltaTime);
            }
            finally { api.Render.GlPopMatrix(); }
        }
    }

    public override void PostRenderInteractiveElements(float deltaTime)
    {
        foreach (var part in parts)
            if (Visible(part)) part.PostRender(deltaTime);
    }

    private bool Visible(GuiComposer part)
    {
        int row = Array.IndexOf(oreRows, part);
        if (row >= 0) return showSurvey && firstOre + row < choices.Length &&
            surveyPanel.Bounds.OuterWidth <= map.Bounds.InnerWidth;
        return (part != panel && part != grid || showPanel) &&
        (part != surveyPanel || showSurvey) &&
        (part != reading || filters.Mode != MapMode.None) &&
        part.Bounds.OuterWidth <= map.Bounds.InnerWidth;
    }

    public override void OnMouseDown(ICoreClientAPI client, MouseEvent args)
    {
        pressed = interactive.FirstOrDefault(p => Visible(p) && p.Bounds.PointInside(args.X, args.Y));
        if (pressed != bar) bar.UnfocusOwnElements();
        if (pressed != surveyPanel) surveyPanel.UnfocusOwnElements();
        if (pressed == null) return;
        if (pressed == grid) downMode = GridHit(args);
        if (pressed == surveyPanel) pressedOre = OreHit(args);
        if (args.Button == EnumMouseButton.Left) pressed.OnMouseDown(args);
        args.Handled = true;
    }

    public void Release(GuiElementMap current, MouseEvent args)
    {
        if (current != map || pressed is not { } target) return;
        pressed = null;
        if (args.Button == EnumMouseButton.Left) target.OnMouseUp(args);
        if (target == surveyPanel) SaveSurvey();
        if (target == surveyPanel && args.Button == EnumMouseButton.Left && pressedOre >= 0 && pressedOre == OreHit(args))
            SelectOre(Survey.Toggle(filters.Ore, choices[pressedOre]));
        if (target == grid && args.Button == EnumMouseButton.Left && downMode != MapMode.None && downMode == GridHit(args))
        {
            filters.Toggle(downMode);
            ClearOverlay();
            grid.ReCompose();
            refresh();
        }
        applyOpacity?.Invoke();
        applyOpacity = null;
        args.Handled = true;
    }

    public override void OnMouseUp(ICoreClientAPI client, MouseEvent args) => Release(map, args);
    public override void OnMouseMove(ICoreClientAPI client, MouseEvent args)
    {
        foreach (var part in interactive)
            if (Visible(part)) part.OnMouseMove(args);
    }

    public override void OnKeyDown(ICoreClientAPI client, KeyEvent args)
    {
        if (showSurvey && surveyPanel.GetTextInput("ore").HasFocus)
        {
            if (args.KeyCode == (int)GlKeys.Escape) surveyPanel.UnfocusOwnElements();
            else surveyPanel.OnKeyDown(args, true);
            args.Handled = true;
            return;
        }
        if (!input.HasFocus) return;
        if (args.KeyCode == (int)GlKeys.Enter) Find();
        else if (args.KeyCode == (int)GlKeys.Escape) bar.UnfocusOwnElements();
        else bar.OnKeyDown(args, true);
        args.Handled = true;
    }

    public override void OnKeyPress(ICoreClientAPI client, KeyEvent args)
    {
        if (input.HasFocus) bar.OnKeyPress(args);
        else if (showSurvey && surveyPanel.GetTextInput("ore").HasFocus) surveyPanel.OnKeyPress(args);
    }

    public override void Dispose()
    {
        if (disposed) return;
        disposed = true;
        chunkFill?.Dispose();
        positionedDialog = null;
        ClearOverlay();
        dialog.OnOpened -= Open;
        dialog.OnClosed -= Close;
        foreach (var part in parts) part.Dispose();
        base.Dispose();
    }
}
