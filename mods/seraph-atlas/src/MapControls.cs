using Cairo;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace SeraphAtlas;

internal sealed partial class MapNavigation
{
    private readonly GuiComposer panel;
    private bool showPanel;
    private Action? applyOpacity;

    private bool TogglePanel()
    {
        if (showSurvey)
        {
            showSurvey = false;
            surveyPanel.UnfocusOwnElements();
        }
        showPanel = !showPanel;
        return true;
    }

    private GuiComposer Layers(Dictionary<string, double> positions)
    {
        // Match WorldMapManager.getTabsOrdered, including groups registered by other mods.
        var groups = map.mapLayers.GroupBy(layer => layer.LayerGroupCode)
            .OrderBy(group => positions.GetValueOrDefault(group.Key, 1)).ToArray();
        int rows = 240 + 33 * groups.Length;
        bool compact = AtlasLayout.Size(api.Render.FrameWidth / scaled(1), api.Render.FrameHeight / scaled(1)).Height < rows + 139;
        int height = rows + (compact ? 0 : 76);
        var box = Part("panel", EnumDialogArea.LeftBottom, 14, -57, 287, height)
            .AddDialogBG(ElementBounds.Fill, withTitleBar: false)
            .AddStaticElement(new Symbol(api, Box(0, 0, 287, 31), Symbol.Kind.Header))
            .AddStaticText(Text("layers"), CairoFont.WhiteSmallText(), Box(17, 5, 220, 26))
            .AddSmallButton("X", TogglePanel, Box(253, 3, 30, 25));

        void Row(string key, string label, int x, int y, bool visible, Action<bool> toggle)
        {
            box.AddSwitch(toggle, Box(x, y, 23, 23), key, 23, 3)
                .AddStaticText(label, CairoFont.WhiteSmallText().WithFontSize(16),
                    Box(x + (key is "clay" or "peat" ? 62 : 36), y + 1, 220 - x, 26));
            box.GetSwitch(key).On = visible;
        }

        MakeGrid(compact, rows);
        int y = compact ? 39 : 115;
        for (int i = 0; i <= groups.Length; i++)
        {
            if (i == Math.Min(2, groups.Length))
            {
                Row("deposits", Text("deposits"), 20, y, filters.Visible, on => { filters.Visible = on; refresh(); });
                box.AddStaticElement(new Symbol(api, Box(0, 0, 287, height), Symbol.Kind.Deposits, row: y));
                Row("clay", Text("clay"), 53, y + 36, filters.Clay, on => { filters.Clay = on; refresh(); });
                Row("peat", Text("peat"), 53, y + 68, filters.Peat, on => { filters.Peat = on; refresh(); });
                box.AddStaticText(Text("opacity"), CairoFont.WhiteSmallText().WithFontSize(16), Box(53, y + 102, 145, 24))
                    .AddDynamicText($"{filters.Opacity} %", CairoFont.WhiteSmallText().WithFontSize(16),
                        Box(210, y + 102, 70, 24), "amount")
                    .AddSlider(value =>
                    {
                        filters.Opacity = (byte)value;
                        box.GetDynamicText("amount").SetNewText($"{value} %");
                        applyOpacity = refresh;
                        return true;
                    }, Box(53, y + 130, 207, 18), "opacity");
                box.GetSlider("opacity").SetValues(filters.Opacity, 0, 100, 5, "%");
                y += 162;
                Row("translocators", Text("translocators"), 20, y, filters.Translocators,
                    on => filters.Translocators = on);
                y += 33;
            }
            if (i == groups.Length) break;
            int index = i;
            var group = groups[i];
            Row("layer-" + i, Lang.Get("maplayer-" + group.Key), 20, y, group.First().Active, _ =>
            {
                tabs.SetValue(index);
                ClearOverlay();
                HideProspecting();
                if (group.Key == "prospect-together")
                {
                    if (group.First().Active)
                    {
                        filters.Together = false;
                        surveyPanel.GetSwitch("pt").On = false;
                    }
                    LoadSurvey();
                }
            });
            if (group.Key == "prospect-together") togetherIndex = index;
            if (group.Key == "prospecting")
                box.AddIconButton("right", _ => ToggleSurvey(), Box(235, y - 2, 39, 27), "openSurvey");
            y += 33;
        }
        return box;
    }

    private GuiComposer ruler = null!;
    private GuiComposer position = null!;
    private float zoom;
    private long nextPosition;
    private readonly Vec2f cursor = new();
    private Vec3d world = new();
    private static CairoFont Label() => CairoFont.WhiteSmallText().WithFontSize(16)
        .WithWeight(FontWeight.Bold).WithColor([1, .94, .81, 1])
        .WithStroke([0.12, 0.08, 0.05, 1], 2.5);

    private void Readouts()
    {
        Part("north", EnumDialogArea.RightTop, -18, 14, 42, 80)
            .AddStaticText("N", Label().WithFontSize(21), EnumTextOrientation.Center, Box(0, 0, 42, 28))
            .AddStaticElement(new Symbol(api, Box(0, 0, 42, 80), Symbol.Kind.North));
        Part("pin", EnumDialogArea.RightBottom, -26, -136, 26, 24)
            .AddStaticElement(new Symbol(api, Box(0, 0, 26, 24), Symbol.Kind.Pin));
        ruler = Part("scale", EnumDialogArea.LeftBottom, 110, -13, 160, 32);
        ruler.AddStaticElement(new Symbol(api, Box(0, 0, 160, 32), Symbol.Kind.Scale, this));
        position = Part("coords", EnumDialogArea.RightBottom, -80, -15, 340, 26)
            .AddDynamicText("", Label(), Box(0, 0, 340, 26), "coords");
    }

    private void UpdateReadouts()
    {
        if (zoom != map.ZoomLevel)
        {
            zoom = map.ZoomLevel;
            ruler.ReCompose();
        }
        long now = Environment.TickCount64;
        if (now < nextPosition || api.World.DefaultSpawnPosition is not { } origin) return;
        nextPosition = now + 80;
        cursor.X = (float)(api.Input.MouseX - map.Bounds.renderX);
        cursor.Y = (float)(api.Input.MouseY - map.Bounds.renderY);
        if (!map.Bounds.PointInside(api.Input.MouseX, api.Input.MouseY))
        {
            cursor.X = (float)map.Bounds.InnerWidth / 2;
            cursor.Y = (float)map.Bounds.InnerHeight / 2;
        }
        map.TranslateViewPosToWorldPos(cursor, ref world);
        UpdateReading();
        var spawn = origin.AsBlockPos;
        position.GetDynamicText("coords").SetNewText($"X {(int)(world.X - spawn.X)}     Y {(int)world.Y}     Z {(int)(world.Z - spawn.Z)}");
    }

    private sealed class Symbol(ICoreClientAPI client, ElementBounds bounds, Symbol.Kind kind, MapNavigation? owner = null, int row = 0)
        : GuiElement(client, bounds)
    {
        internal enum Kind { North, Pin, Scale, Search, Header, Survey, Deposits }
        public override void ComposeElements(Context ctx, ImageSurface surface)
        {
            ctx.Save();
            ctx.Scale(scaled(1), scaled(1));
            ctx.SetSourceRGBA(1, .91, .74, 1);
            if (kind == Kind.Search)
            {
                ctx.SetSourceRGBA(.18, .135, .10, 1);
                ctx.Rectangle(1, 1, 392, 32);
                ctx.Fill();
                ctx.SetSourceRGBA(.30, .215, .15, 1);
                ctx.Rectangle(403, 1, 82, 32);
                ctx.Fill();
            }
            else if (kind is Kind.Header or Kind.Survey)
            {
                if (kind == Kind.Survey)
                {
                    ctx.SetSourceRGBA(.235, .19, .15, 1);
                    ctx.Rectangle(2, 2, 283, row - 4);
                    ctx.Fill();
                    ctx.SetSourceRGBA(.15, .115, .09, 1);
                    ctx.Rectangle(12, 132, 261, 34);
                    ctx.Rectangle(12, 204, 261, 174);
                    ctx.Fill();
                    ctx.SetSourceRGBA(.33, .26, .19, .45);
                    for (int i = 0; i < Rows; i += 2) ctx.Rectangle(12, 204 + 29 * i, 261, 29);
                    ctx.Fill();
                    for (int level = 1; level <= 7; level++)
                    {
                        int color = GuiStyle.DamageColorGradient[Survey.BandIndex(level)];
                        ctx.SetSourceRGBA((color >> 16 & 255) / 255d, (color >> 8 & 255) / 255d, (color & 255) / 255d, 1);
                        ctx.Rectangle(160 + 15 * level, 45, 11, 11);
                        ctx.Fill();
                    }
                }
                ctx.SetSourceRGBA(.35, .29, .22, 1);
                ctx.Rectangle(2, 2, 283, 28);
                ctx.Fill();
                ctx.SetSourceRGBA(.69, .53, .33, .8);
                ctx.Rectangle(2, 2, 283, 1);
                ctx.Fill();
            }
            else if (kind == Kind.Deposits)
            {
                ctx.SetSourceRGBA(.17, .12, .08, .48);
                ctx.Rectangle(13, row + 29, 260, 129);
                ctx.Fill();
                ctx.SetSourceRGBA(.69, .53, .33, .9);
                ctx.LineWidth = 1;
                ctx.MoveTo(31, row + 33);
                ctx.LineTo(31, row + 139);
                ctx.LineTo(46, row + 139);
                foreach (int offset in new[] { 47, 79 })
                {
                    ctx.MoveTo(31, row + offset);
                    ctx.LineTo(46, row + offset);
                }
                ctx.Stroke();
                ctx.SetSourceRGBA(.89, .42, .26, 1);
                ctx.Rectangle(89, row + 39, 16, 16);
                ctx.Fill();
                ctx.SetSourceRGBA(.35, .17, .29, 1);
                ctx.Rectangle(89, row + 71, 16, 16);
                ctx.Fill();
                ctx.SetSourceRGBA(1, .88, .67, .92);
                for (int x = 90; x < 105; x += 5)
                for (int y = 72; y < 87; y += 5)
                    ctx.Rectangle(x, row + y, 2, 2);
                ctx.Fill();
            }
            else if (kind == Kind.Pin)
            {
                ctx.Arc(13, 10, 7, Math.PI * .8, Math.PI * 2.2);
                ctx.LineTo(13, 21);
                ctx.ClosePath();
                ctx.Fill();
                ctx.SetSourceRGBA(.22, .14, .09, 1);
                ctx.Arc(13, 10, 2.6, 0, Math.PI * 2);
                ctx.Fill();
            }
            else if (kind == Kind.North)
            {
                ctx.MoveTo(21, 26);
                ctx.LineTo(9, 74);
                ctx.LineTo(21, 65);
                ctx.LineTo(33, 74);
                ctx.ClosePath();
                ctx.FillPreserve();
                ctx.SetSourceRGBA(.22, .14, .09, 1);
                ctx.LineWidth = 1;
                ctx.Stroke();
                ctx.MoveTo(21, 26);
                ctx.LineTo(21, 65);
                ctx.LineTo(33, 74);
                ctx.Fill();
            }
            else
            {
                var (metres, width) = AtlasLayout.Ruler(owner!.map.ZoomLevel, scaled(1));
                ctx.MoveTo(3, 17);
                ctx.LineTo(3, 26);
                ctx.LineTo(3 + width, 26);
                ctx.LineTo(3 + width, 17);
                ctx.SetSourceRGBA(.16, .10, .06, 1);
                ctx.LineWidth = 5;
                ctx.StrokePreserve();
                ctx.SetSourceRGBA(1, .91, .74, 1);
                ctx.LineWidth = 2;
                ctx.Stroke();
                ctx.SetFontSize(14);
                string label = $"{metres} m";
                ctx.MoveTo(3 + (width - ctx.TextExtents(label).Width) / 2, 17);
                ctx.TextPath(label);
                ctx.SetSourceRGBA(.16, .10, .06, 1);
                ctx.LineWidth = 3;
                ctx.StrokePreserve();
                ctx.SetSourceRGBA(1, .91, .74, 1);
                ctx.Fill();
            }
            ctx.Restore();
        }
    }
}
