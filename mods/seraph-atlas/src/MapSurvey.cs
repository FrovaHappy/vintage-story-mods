using System.Collections;
using System.Reflection;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed partial class MapNavigation
{
    private const int Rows = 6;
    private GuiComposer surveyPanel = null!;
    private readonly GuiComposer[] oreRows = new GuiComposer[Rows];
    private LoadedTexture? chunkFill;
    private readonly Vec4f chunkTint = new();
    private bool showSurvey;
    private int pressedOre = -1;
    private Survey survey = new();
    private OreMapLayer? points;
    private MapLayer? togetherLayer;
    private int firstOre, sampleCount, togetherIndex = -1;
    private PropickReading? lastSample;
    private string[] choices = [];
    private readonly Vec3d cellOrigin = new();
    private Vec2f cellScreen = new();
    private readonly Vec2f hoverScreen = new();
    private Vec3d hoverWorld = new();
    private Action<string?, bool>? filterPoints;

    private static string OreName(string? code) => Lang.Get(code == null ? "worldmap-ores-everything" : "ore-" + code);

    private void RestoreSurvey()
    {
        var config = api.ModLoader.GetModSystem<AtlasSystem>().Config;
        filters.Chunks = config.ShowSurveyChunks;
        filters.ChunkOpacity = config.SurveyChunkOpacity;
        surveyPanel.GetSwitch("chunks").On = filters.Chunks;
        surveyPanel.GetSlider("alpha").SetValues(filters.ChunkOpacity, 0, 100, 5, "%");
        surveyPanel.GetDynamicText("percent").SetNewText($"{filters.ChunkOpacity} %");
    }

    private void SaveSurvey() =>
        api.ModLoader.GetModSystem<AtlasSystem>().SaveSurvey(filters.Chunks, filters.ChunkOpacity);

    private void MakeSurvey()
    {
        points = map.mapLayers.OfType<OreMapLayer>().FirstOrDefault();
        togetherLayer = map.mapLayers.FirstOrDefault(l => l.LayerGroupCode == "prospect-together");
        if (points != null)
            filterPoints = typeof(OreMapLayer).GetMethod("onSelectionChanged", BindingFlags.NonPublic | BindingFlags.Instance,
                [typeof(string), typeof(bool)])?.CreateDelegate<Action<string?, bool>>(points);
        var font = CairoFont.WhiteSmallText().WithFontSize(16);
        int height = togetherLayer == null ? 418 : 452;
        surveyPanel = Part("survey", EnumDialogArea.LeftBottom, 14, -57, 287, height)
            .AddDialogBG(ElementBounds.Fill, false)
            .AddStaticElement(new Symbol(api, Box(0, 0, 287, height), Symbol.Kind.Survey, row: height))
            .AddStaticText(Lang.Get("maplayer-prospecting"), font, Box(14, 5, 220, 26))
            .AddSmallButton("‹", TogglePanel, Box(249, 3, 30, 25))
            .AddSwitch(on => filters.Chunks = on, Box(14, 39, 23, 23), "chunks", 23, 3)
            .AddStaticText(Text("survey-chunks"), CairoFont.WhiteSmallText().WithFontSize(14), Box(44, 42, 137, 24))
            .AddStaticText(Text("opacity"), font, Box(14, 68, 201, 24))
            .AddDynamicText($"{filters.ChunkOpacity} %", font, Box(218, 68, 64, 23), "percent")
            .AddSlider(n =>
            {
                filters.ChunkOpacity = n;
                surveyPanel.GetDynamicText("percent").SetNewText($"{n} %");
                return true;
            }, Box(14, 98, 257, 20), "alpha")
            .AddTextInput(Box(14, 134, 257, 30), _ => RefreshOres(), key: "ore")
            .AddSmallButton(OreName(null), () => SelectOre(null), Box(14, 172, 97, 28))
            .AddDynamicText("", font, Box(117, 176, 158, 24), "selected");
        for (int level = 1; level <= 7; level++)
        {
            int color = GuiStyle.DamageColorGradient[Survey.BandIndex(level)];
            surveyPanel.AddStaticText("■", CairoFont.WhiteSmallText().WithFontSize(17).WithColor(
                [(color >> 16) / 255d, (color >> 8 & 255) / 255d, (color & 255) / 255d, 1]),
                Box(160 + 15 * level, 39, 16, 24));
        }
        surveyPanel.GetSwitch("chunks").On = filters.Chunks;
        surveyPanel.GetSlider("alpha").SetValues(filters.ChunkOpacity, 0, 100, 5, "%");
        surveyPanel.GetTextInput("ore").SetPlaceHolderText(Text("search"));
        if (togetherLayer != null)
        {
            surveyPanel.AddSwitch(UseTogether, Box(14, 416, 23, 23), "pt", 23, 3)
                .AddStaticText("ProspectTogether", font, Box(48, 417, 225, 25));
            surveyPanel.GetSwitch("pt").On = filters.Together;
        }
        for (int i = 0; i < Rows; i++)
        {
            // The panel handles clicks across the entire row, including the switch.
            oreRows[i] = Part("ore" + i, EnumDialogArea.LeftBottom, 28, -57 - height + 231 + i * 29, 259, 26)
                .AddSwitch(_ => { }, Box(3, 3, 20, 20), "check", 20, 3)
                .AddDynamicText("", font, Box(32, 2, 225, 24), "name");
        }
        surveyPanel.AddSmallButton("‹", () => Scroll(-Rows), Box(14, 382, 32, 26))
            .AddSmallButton("›", () => Scroll(Rows), Box(239, 382, 32, 26))
            .AddDynamicText("", CairoFont.WhiteSmallText().WithFontSize(15).WithOrientation(EnumTextOrientation.Center),
                Box(50, 384, 185, 23), "range");
    }

    private void UseTogether(bool on)
    {
        if (on && togetherLayer is { Active: true } && togetherIndex >= 0)
        {
            tabs.SetValue(togetherIndex);
            panel.GetSwitch("layer-" + togetherIndex).On = false;
            HideProspecting();
        }
        if (on) filters.Chunks = surveyPanel.GetSwitch("chunks").On = true;
        filters.Together = on;
        LoadSurvey();
    }

    private bool ToggleSurvey()
    {
        showSurvey = !showSurvey;
        showPanel = !showSurvey;
        if (showSurvey) LoadSurvey();
        else surveyPanel.UnfocusOwnElements();
        return true;
    }

    private void LoadSurvey()
    {
        if (points == null) return;
        survey = new();
        var samples = points.ownPropickReadings;
        sampleCount = samples.Count;
        lastSample = samples.LastOrDefault();
        foreach (var sample in samples) survey.Add(sample);
        // The mod's own overlay has priority, including its native sharing dialog.
        if (filters.Together && togetherLayer is { Active: false })
        {
            try
            {
                var system = api.ModLoader.Systems.FirstOrDefault(s => s.GetType().FullName == "ProspectTogether.ProspectTogetherModSystem");
                if (Survey.Field(Survey.Field(system, "ClientStorage"), "Data") is IDictionary data)
                    survey.Include(data.Values.Cast<object>());
            }
            catch (Exception e)
            {
                api.Logger.Warning("[SeraphAtlas] ProspectTogether: {0}", e.Message);
            }
        }
        RefreshOres();
    }

    private void RefreshOres()
    {
        string query = surveyPanel.GetTextInput("ore").GetText().Trim();
        choices = survey.Codes.Where(code => OreName(code).Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || code.Contains(query, StringComparison.OrdinalIgnoreCase)).OrderBy(OreName).ToArray();
        firstOre = 0;
        Scroll(0);
    }

    private bool Scroll(int delta)
    {
        firstOre = Math.Clamp(firstOre + delta, 0, Math.Max(0, choices.Length - Rows));
        for (int i = 0; i < Rows && firstOre + i < choices.Length; i++)
        {
            string code = choices[firstOre + i];
            oreRows[i].GetSwitch("check").On = code == filters.Ore;
            oreRows[i].GetDynamicText("name").SetNewText(OreName(code));
        }
        surveyPanel.GetDynamicText("selected").SetNewText(filters.Ore == null ? "" : OreName(filters.Ore));
        surveyPanel.GetDynamicText("range").SetNewText(choices.Length == 0 ? "—" :
            $"{firstOre + 1}–{Math.Min(firstOre + Rows, choices.Length)} / {choices.Length}");
        return true;
    }

    private int OreHit(MouseEvent args)
    {
        double x = (args.X - surveyPanel.Bounds.renderX) / scaled(1);
        double y = (args.Y - surveyPanel.Bounds.renderY) / scaled(1) - 204;
        if (x < 14 || x >= 273 || y < 0 || y >= Rows * 29) return -1;
        int index = firstOre + (int)(y / 29);
        return index < choices.Length ? index : -1;
    }

    private bool SelectOre(string? code)
    {
        filters.Ore = code;
        filterPoints?.Invoke(code, true);
        return Scroll(0);
    }

    public override void OnMouseWheel(ICoreClientAPI client, MouseWheelEventArgs args)
    {
        if (!showSurvey || !surveyPanel.Bounds.PointInside(client.Input.MouseX, client.Input.MouseY)) return;
        Scroll(-Math.Sign(args.deltaPrecise == 0 ? args.delta : args.deltaPrecise));
        args.SetHandled();
    }

    internal static void SetChunkTint(Vec4f tint, int color, int opacity)
    {
        tint.Set((color >> 16 & 255) / 255f, (color >> 8 & 255) / 255f, (color & 255) / 255f, opacity / 100f);
    }

    public void DrawSurvey()
    {
        if (points == null || !(filters.Chunks || showSurvey)) return;
        var samples = points.ownPropickReadings;
        if (samples.Count != sampleCount || !ReferenceEquals(samples.LastOrDefault(), lastSample)) LoadSurvey();
        if (!filters.Chunks || filters.ChunkOpacity == 0) return;
        var bounds = map.Bounds;
        var view = map.CurrentBlockViewBounds;
        float width = (float)(32 * bounds.InnerWidth / (view.X2 - view.X1));
        float height = (float)(32 * bounds.InnerHeight / (view.Z2 - view.Z1));
        if (chunkFill == null)
        {
            chunkFill = new(api, 0, 1, 1);
            api.Render.LoadOrUpdateTextureFromRgba([-1], false, 1, ref chunkFill);
        }
        foreach (var (cell, minerals) in survey.Cells)
        {
            cellOrigin.X = cell.X * 32;
            cellOrigin.Z = cell.Z * 32;
            map.TranslateWorldPosToViewPos(cellOrigin, ref cellScreen);
            if (cellScreen.X < -width || cellScreen.Y < -height || cellScreen.X >= bounds.InnerWidth || cellScreen.Y >= bounds.InnerHeight) continue;
            int index = Survey.Gradient(minerals, filters.Ore);
            if (index < 0) continue;
            SetChunkTint(chunkTint, GuiStyle.DamageColorGradient[index], filters.ChunkOpacity);
            float x = (float)bounds.renderX + cellScreen.X, y = (float)bounds.renderY + cellScreen.Y;
            api.Render.Render2DTexture(chunkFill.TextureId, x, y, width, height, 51, chunkTint);
            if (width < 12 || height < 12 || filters.ChunkOpacity == 100) continue;
            chunkTint.W = MathF.Sqrt(chunkTint.W);
            api.Render.Render2DTexture(chunkFill.TextureId, x, y, width, 1, 52, chunkTint);
            api.Render.Render2DTexture(chunkFill.TextureId, x, y + height - 1, width, 1, 52, chunkTint);
            api.Render.Render2DTexture(chunkFill.TextureId, x, y + 1, 1, height - 2, 52, chunkTint);
            api.Render.Render2DTexture(chunkFill.TextureId, x + width - 1, y + 1, 1, height - 2, 52, chunkTint);
        }
    }

    public void SurveyHover(MouseEvent args, StringBuilder text)
    {
        if (!filters.Chunks || showPanel || showSurvey || !map.Bounds.PointInside(args.X, args.Y)) return;
        foreach (var control in interactive)
            if (Visible(control) && control.Bounds.PointInside(args.X, args.Y)) return;
        hoverScreen.X = (float)(args.X - map.Bounds.renderX);
        hoverScreen.Y = (float)(args.Y - map.Bounds.renderY);
        map.TranslateViewPosToWorldPos(hoverScreen, ref hoverWorld);
        var cell = ((int)Math.Floor(hoverWorld.X / 32), (int)Math.Floor(hoverWorld.Z / 32));
        if (!survey.Cells.TryGetValue(cell, out var values) ||
            filters.Ore != null && !values.Any(v => v.Code == filters.Ore)) return;
        text.AppendLine(survey.Together.Contains(cell) ? "ProspectTogether" : Text("survey-chunks"));
        foreach (var value in values.OrderByDescending(v => v.Code == filters.Ore).ThenByDescending(v => v.Level))
            text.AppendLine($"{OreName(value.Code)}: {value.PerMille:0.####} ‰" + (value.Level == 1 ? " · " + Text("trace") : ""));
    }
}
