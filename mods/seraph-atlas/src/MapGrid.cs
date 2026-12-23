using Cairo;
using Vintagestory.API.Client;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed partial class MapNavigation
{
    private readonly DepositFilters filters;
    private readonly Action refresh;
    private GuiComposer grid = null!, reading = null!;
    private MapMode downMode;
    private LocalOverlay? overlay;

    private static string ModeLabel(MapMode mode) => Text("map-" + mode.ToString().ToLowerInvariant());

    private void MakeGrid(bool compact, int rows)
    {
        grid = Part("grid", EnumDialogArea.LeftBottom, compact ? 307 : 14, compact ? -57 : -57 - rows + 32, 287, 76);
        if (compact) grid.AddDialogBG(ElementBounds.Fill, false);
        grid.AddStaticElement(new GridArt(api, Box(0, 0, 287, 76), filters));
        for (int i = 0; i < 3; i++)
            grid.AddStaticText(ModeLabel((MapMode)(i + 1)), CairoFont.WhiteSmallText().WithFontSize(13),
                EnumTextOrientation.Center, Box(4 + i * 93, 49, 93, 22));
        reading = Part("reading", EnumDialogArea.CenterTop, 0, 57, 390, 28)
            .AddDynamicText("", Label().WithOrientation(EnumTextOrientation.Center), Box(0, 0, 390, 28), "value");
    }

    private MapMode GridHit(MouseEvent args) => AtlasLayout.GridHit(
        (args.X - grid.Bounds.renderX) / scaled(1), (args.Y - grid.Bounds.renderY) / scaled(1));

    public void DrawOverlay(GuiElementMap current, TerrainTextures terrain)
    {
        if (!IsCurrent(current) || filters.Mode == MapMode.None) return;
        try
        {
            (overlay ??= new(api)).Draw(current, filters.Mode, terrain);
        }
        catch (Exception error)
        {
            DisableOverlay(error);
        }
    }

    private void UpdateReading()
    {
        if (filters.Mode == MapMode.None) return;
        try
        {
            reading.GetDynamicText("value").SetNewText($"{ModeLabel(filters.Mode)}: {overlay?.Read(world) ?? "—"}");
        }
        catch (Exception error)
        {
            DisableOverlay(error);
        }
    }

    private void DisableOverlay(Exception error)
    {
        api.Logger.Error("[SeraphAtlas] Disabled {0} overlay: {1}", filters.Mode, error);
        filters.Toggle(filters.Mode);
        ClearOverlay();
        grid.ReCompose();
    }

    private void ClearOverlay()
    {
        overlay?.Dispose();
        overlay = null;
        nextPosition = 0;
    }

    private sealed class GridArt(ICoreClientAPI client, ElementBounds bounds, DepositFilters state)
        : GuiElement(client, bounds)
    {
        public override void ComposeElements(Context ctx, ImageSurface surface)
        {
            ctx.Save();
            ctx.Scale(scaled(1), scaled(1));
            for (int i = 0; i < 3; i++)
            {
                var mode = (MapMode)(i + 1);
                bool active = mode == MapMode.Sepia ? state.Sepia : mode == state.Mode;
                int x = 50 + i * 93, y = 8;
                ctx.SetSourceRGBA(.15, .10, .06, .6);
                ctx.Rectangle(x - 43, y - 3, 86, 64);
                ctx.Fill();
                if (active)
                {
                    ctx.SetSourceRGBA(.98, .8, .46, 1);
                    ctx.LineWidth = 2;
                    ctx.Rectangle(x - 42, y - 2, 84, 62);
                    ctx.Stroke();
                }
                ctx.Save();
                ctx.Translate(x - 21, y + 2);
                Icon(ctx, mode);
                ctx.Restore();
            }
            ctx.Restore();
        }

        private static void Icon(Context c, MapMode mode)
        {
            void Ink(int rgb) => c.SetSourceRGBA((rgb >> 16) / 255d, (rgb >> 8 & 255) / 255d, (rgb & 255) / 255d, 1);
            void Rect(int color, int x, int y, int w, int h)
            {
                Ink(color);
                c.Rectangle(x, y, w, h);
                c.Fill();
            }
            void Shape(int color, params int[] points)
            {
                Ink(color);
                c.MoveTo(points[0], points[1]);
                for (int i = 2; i < points.Length; i += 2) c.LineTo(points[i], points[i+1]);
                c.ClosePath();
                c.Fill();
            }
            Rect(mode switch
            {
                MapMode.Sepia => 0xecd19a, MapMode.Temperature => 0xe7b164, _ => 0x408b92
            }, 0, 0, 42, 36);
            switch (mode)
            {
                case MapMode.Sepia:
                    Shape(0xad7541, 0,21, 11,12, 22,20, 36,5, 42,8, 42,36, 0,36);
                    Shape(0x66482d, 0,30, 10,26, 24,29, 42,17, 42,36, 0,36);
                    Shape(0xffe8b7, 25,13, 20,22, 27,25, 22,36, 14,36, 22,26, 17,22);
                    break;
                case MapMode.Temperature:
                    Rect(0xdb6a46, 0, 23, 42, 13);
                    Rect(0xfff6d7, 16, 4, 10, 21);
                    Ink(0xfff6d7); c.Arc(21, 25, 8, 0, Math.Tau); c.Fill();
                    Rect(0xb33123, 19, 11, 4, 14);
                    Ink(0xb33123); c.Arc(21, 25, 5, 0, Math.Tau); c.Fill();
                    break;
                case MapMode.Wind:
                    Ink(0xe6fff8);
                    c.LineWidth = 3;
                    c.MoveTo(3, 13); c.LineTo(21, 13); c.ArcNegative(21, 9, 4, Math.PI/2, -Math.PI);
                    c.Stroke();
                    c.MoveTo(8, 19); c.LineTo(33, 19); c.ArcNegative(33, 15, 4, Math.PI/2, -Math.PI);
                    c.Stroke();
                    c.MoveTo(3, 25); c.LineTo(24, 25); c.Arc(24, 29, 4, -Math.PI/2, Math.PI);
                    c.Stroke();
                    break;
            }
        }
    }
}
