using Cairo;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;

namespace SeraphAtlas;

internal sealed class WaypointPicker : GuiElement
{
    private readonly string[] icons;
    private readonly IconPage[] pages;
    private readonly Action<int> select, apply;
    private readonly List<int> palette;
    private LoadedTexture texture;
    private readonly int width, iconY;
    private readonly Action<bool> arrange;
    private int page, sheet, selected;
    private PickerColor color;
    private bool mixing, dirty = true;
    private static readonly SystemUITheme Theme = new();

    public WaypointPicker(ICoreClientAPI client, ElementBounds bounds, string[] icons, int index,
        int argb, Action<int> select, Action<int> apply, List<int> palette, int iconY,
        Action<bool> arrange, IconPage[] pages) : base(client, bounds)
    {
        this.icons = icons;
        this.select = select;
        this.apply = apply;
        this.palette = palette;
        this.pages = pages;
        index = IconPage.VisibleIndex(icons, index);
        page = Array.FindIndex(pages, p => p.Sheets.Any(s => s.Contains(index)));
        sheet = Array.FindIndex(pages[page].Sheets, s => s.Contains(index));
        width = (int)bounds.fixedWidth;
        this.iconY = iconY;
        this.arrange = arrange;
        selected = index;
        color = PickerColor.From(argb);
        texture = new LoadedTexture(client);
    }

    public void Sync(int argb)
    {
        if (argb == color.Argb) return;
        color = PickerColor.From(argb);
        dirty = true;
    }

    public override void OnMouseDownOnElement(ICoreClientAPI client, MouseEvent args)
    {
        if (args.Button != EnumMouseButton.Left) return;
        int x = (int)((args.X - Bounds.renderX) / scaled(1));
        int y = (int)((args.Y - Bounds.renderY) / scaled(1));
        if (x < 0 || x >= width || y < 0 || y >= Bounds.fixedHeight) return;
        if (!mixing && y >= 30 && y < iconY - 32) return;
        args.Handled = true;
        dirty = true;
        if (y < 30)
        {
            if (x < width - 216) return;
            mixing = x >= width - 108;
            arrange(mixing);
        }
        else if (y < 138 && mixing)
        {
            y -= 30;
            if (y < 78)
            {
                double value = Math.Clamp((x - 30) / (width - 38d), 0, 1);
                color = (y / 26) switch
                {
                    0 => color with { H = value },
                    1 => color with { S = value },
                    _ => color with { V = value }
                };
                apply(color.Argb);
            }
            else if (x >= width - 100)
            {
                palette.Remove(color.Argb);
                palette.Insert(0, color.Argb);
                if (palette.Count > 6) palette.RemoveAt(6);
            }
            else if (x / 32 < palette.Count)
            {
                Sync(palette[x / 32]);
                apply(color.Argb);
            }
        }
        else if (y < iconY) return;
        else if (y < iconY + IconPage.Bar)
        {
            int group = IconPage.GridHit(x, y - iconY, width, pages.Length);
            if (group >= 0 && group < pages.Length && group != page)
            {
                page = group;
                sheet = 0;
            }
        }
        else if (y < iconY + IconPage.GridTop)
        {
            int count = pages[page].Sheets.Length;
            if (count > 1)
                sheet = (sheet + IconPage.PagerHit(x, y - iconY, width) + count) % count;
        }
        else
        {
            int cell = (y - iconY - IconPage.GridTop) / 34 * 8 + x * 8 / width;
            var indices = pages[page].Sheets[sheet];
            if (cell < indices.Length) select(selected = indices[cell]);
        }
    }

    private static string Label(string key) => Lang.Get("seraphatlas:picker-" + key);
    private static double[] Tint(int rgb) => [ColorUtil.ColorR(rgb) / 255d, ColorUtil.ColorG(rgb) / 255d,
        ColorUtil.ColorB(rgb) / 255d, 1];

    private static void Box(Context c, int x, int y, int w, int h, int rgb)
    {
        c.SetSourceRGB(ColorUtil.ColorR(rgb) / 255d, ColorUtil.ColorG(rgb) / 255d, ColorUtil.ColorB(rgb) / 255d);
        c.Rectangle(x, y, w, h);
        c.Fill();
    }

    private static void Text(Context c, string text, double x, double y)
    {
        c.SetSourceRGB(1, .94, .81);
        c.MoveTo(x - c.TextExtents(text).XAdvance / 2, y);
        c.ShowText(text);
    }

    private void Icon(Context c, int index, int x, int y, int rgb)
    {
        string name = "wp" + icons[index].UcFirst();
        api.Gui.Icons.DrawIcon(c, name, x, y, 24, 24, Tint(rgb));
    }

    private void DrawPage(Context c)
    {
        var current = pages[page];
        string[] groups = pages.Select(p =>
        {
            string symbol = "wp" + p.Symbol.UcFirst();
            return api.Gui.Icons.CustomIcons.ContainsKey(symbol) ? symbol : "wp" + icons[p.Sheets[0][0]].UcFirst();
        }).ToArray();
        var indices = current.Sheets[sheet];
        Modules.Setting.IconGridPaint.Draw(api, c, width, iconY, groups, page, sheet, current.Sheets.Length,
            indices.Select(i => "wp" + icons[i].UcFirst()).ToArray(), Array.IndexOf(indices, selected));
    }

    private static void Tab(Context c, int x, int y, int w, string key, bool active)
    {
        Box(c, x, y, w - 2, 28, active ? 0x705732 : 0x392f25);
        if (active) Box(c, x, y + 26, w - 2, 2, 0xe7bd72);
        Text(c, Label(key), x + (w - 2) / 2, y + 19);
    }

    private void DrawMixer(Context c)
    {
        Box(c, 0, 30, width, 108, 0x211d19);
        for (int row = 0; row < 3; row++)
        {
            int y = 30 + row * 26;
            Text(c, "HSV"[row].ToString(), 14, y + 18);
            for (int i = 0; i <= width - 38; i += 2)
            {
                double v = i / (width - 38d);
                var sample = row switch
                {
                    0 => new PickerColor(v, 1, 1),
                    1 => color with { S = v, V = 1 },
                    _ => color with { V = v }
                };
                Box(c, 30 + i, y + 5, 3, 16, sample.Argb);
            }
            int x = 30 + (int)((width - 38) * (row == 0 ? color.H : row == 1 ? color.S : color.V));
            Box(c, x - 3, y + 2, 6, 22, 0);
            Box(c, x - 1, y + 3, 2, 20, 0xffffff);
        }
        for (int i = 0; i < 6; i++) Box(c, 5 + i * 32, 111, 24, 24, i < palette.Count ? palette[i] : 0x453b30);
        Box(c, width - 100, 110, 96, 26, 0x51412f);
        Text(c, Label("save"), width - 52, 128);
    }

    public override void ComposeElements(Context ctx, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        dirty = true;
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        if (dirty)
        {
            using var surface = new ImageSurface(Format.Argb32, (int)Math.Ceiling(Bounds.InnerWidth),
                (int)Math.Ceiling(Bounds.InnerHeight));
            using var c = GenContext(surface);
            c.Scale(scaled(1), scaled(1));
            c.SelectFontFace(Theme.BadgeFontFamily, FontSlant.Normal, FontWeight.Bold);
            c.SetFontSize(14);
            Tab(c, width - 216, 0, 108, "presets", !mixing);
            Tab(c, width - 108, 0, 108, "color", mixing);
            if (mixing) DrawMixer(c);
            DrawPage(c);
            Box(c, width - 115, iconY - 32, 113, 29, 0x211d19);
            Text(c, ColorUtil.Int2Hex(color.Argb), width - 42, iconY - 12);
            if (MarkerShade.WhiteBehind(color.Argb))
                Box(c, width - 111, iconY - 32, 28, 28, 0xffffff);
            Icon(c, selected, width - 109, iconY - 30, color.Argb);
            generateTexture(surface, ref texture);
            dirty = false;
        }
        api.Render.Render2DTexturePremultipliedAlpha(texture.TextureId, Bounds.renderX, Bounds.renderY,
            texture.Width, texture.Height);
    }

    public override void Dispose()
    {
        texture.Dispose();
        base.Dispose();
    }
}
