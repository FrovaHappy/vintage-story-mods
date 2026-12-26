using Cairo;
using SystemUI;
using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace Modules.Setting;

internal readonly record struct GridLayout(int Count)
{
    public const int Width = 360, Bar = 32, Top = 56, Stride = 34, Arrow = 30;
    public int Height => Top + Math.Max(1, (Count + 7) / 8) * Stride;

    public int CellAt(int x, int y)
    {
        if (x < 0 || x >= Width || y < Top) return -1;
        int i = (y - Top) / Stride * 8 + x * 8 / Width;
        return i < Count ? i : -1;
    }

    public static int PagerHit(int x, int y, int width)
    {
        if (y < Bar || y >= Top) return 0;
        int dx = x - width / 2;
        return Math.Abs(Math.Abs(dx) - Arrow) <= 12 ? Math.Sign(dx) : 0;
    }
}

internal static class IconGridPaint
{
    internal static void Chevron(Context c, int x, int y, int direction)
    {
        c.Save();
        c.LineWidth = 2;
        c.MoveTo(x - 2 * direction, y - 5);
        c.LineTo(x + 3 * direction, y);
        c.LineTo(x - 2 * direction, y + 5);
        c.Stroke();
        c.Restore();
    }

    private static void Box(Context c, int x, int y, int w, int h, int rgb)
    {
        c.SetSourceRGB((rgb >> 16) / 255d, (rgb >> 8 & 255) / 255d, (rgb & 255) / 255d);
        c.Rectangle(x, y, w, h);
        c.Fill();
    }

    public static void Draw(ICoreClientAPI api, Context c, int width, int top, string[] groups,
        int active, int page, int pages, string[] icons, int selected)
    {
        int mid = width / 2, baseline = top + (GridLayout.Bar + GridLayout.Top) / 2 - 1;
        void Text(string text, int x)
        {
            c.SetSourceRGB(1, .94, .81);
            c.MoveTo(x - c.TextExtents(text).XAdvance / 2, baseline + 5);
            c.ShowText(text);
        }
        if (pages > 1)
        {
            int gap = GridLayout.Arrow + 14;
            Box(c, 2, baseline, mid - gap - 2, 1, 0xbba17c);
            Box(c, mid + gap, baseline, mid - gap - 2, 1, 0xbba17c);
            Text($"{page + 1}/{pages}", mid);
            Chevron(c, mid - GridLayout.Arrow, baseline, -1);
            Chevron(c, mid + GridLayout.Arrow, baseline, 1);
        }
        else Box(c, 2, baseline, width - 4, 1, 0xbba17c);
        for (int i = 0; i < groups.Length; i++)
        {
            int x = (i * width + groups.Length - 1) / groups.Length;
            int w = width / groups.Length - 2;
            Box(c, x, top, w, 29, i == active ? 0x705732 : 0x392f25);
            if (i == active) Box(c, x, top + 27, w, 2, 0xe7bd72);
            api.Gui.Icons.DrawIcon(c, groups[i], x + (w - 20) / 2, top + 4, 20, 20,
                i == active ? [1, .863, .537, 1] : [.969, .918, .827, 1]);
        }
        for (int i = 0; i < icons.Length; i++)
        {
            int x = (i % 8 * width + 7) / 8, y = top + GridLayout.Top + i / 8 * GridLayout.Stride;
            int w = width / 8 - 2;
            if (i == selected) Box(c, x, y, w, 32, 0xe7bd72);
            Box(c, x + 2, y + 2, w - 4, 28, 0x302a24);
            api.Gui.Icons.DrawIcon(c, icons[i], x + (w - 24) / 2, y + 4, 24, 24, [1, 1, 1, 1]);
        }
    }
}

internal sealed class IconGrid : GuiElement
{
    private readonly SettingGrid model;
    private readonly SettingGridChoice[] visible;
    private readonly string[] groups;
    private readonly Action<string> select;
    private readonly Action refresh;
    private LoadedTexture texture;
    private string? painted;

    public IconGrid(ICoreClientAPI client, ElementBounds bounds, SettingGrid model,
        Action<string> select, Action refresh) : base(client, bounds)
    {
        this.model = model;
        this.select = select;
        this.refresh = refresh;
        visible = model.Visible;
        int first = Math.Max(0, Array.IndexOf(model.Groups, model.Group)) / 8 * 8;
        groups = model.Groups.Skip(first).Take(8).ToArray();
        texture = new LoadedTexture(client);
    }

    public override void ComposeElements(Context ctx, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        painted = null;
    }

    public string? Hover(int x, int y)
    {
        if (!Bounds.PointInside(x, y)) return null;
        int i = new GridLayout(visible.Length).CellAt((int)((x - Bounds.renderX) / scaled(1)),
            (int)((y - Bounds.renderY) / scaled(1)));
        return i < 0 ? null : visible[i].Label.Length > 0 ? visible[i].Label : visible[i].Value;
    }

    public override void OnMouseDownOnElement(ICoreClientAPI client, MouseEvent args)
    {
        if (args.Button != EnumMouseButton.Left) return;
        int x = (int)((args.X - Bounds.renderX) / scaled(1));
        int y = (int)((args.Y - Bounds.renderY) / scaled(1));
        if (x < 0 || x >= GridLayout.Width || y < 0) return;
        args.Handled = true;
        if (y < GridLayout.Bar && groups.Length > 0)
        {
            model.Show(groups[x * groups.Length / GridLayout.Width]);
            refresh();
        }
        else if (y < GridLayout.Top)
        {
            int step = GridLayout.PagerHit(x, y, GridLayout.Width);
            if (step == 0 || model.Pages <= 1) return;
            model.Move(step);
            refresh();
        }
        else
        {
            int cell = new GridLayout(visible.Length).CellAt(x, y);
            if (cell >= 0) select(visible[cell].Value);
        }
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        if (painted != model.Selected)
        {
            using var surface = new ImageSurface(Format.Argb32, (int)Math.Ceiling(Bounds.InnerWidth),
                (int)Math.Ceiling(Bounds.InnerHeight));
            using var c = GenContext(surface);
            c.Scale(scaled(1), scaled(1));
            c.SelectFontFace(new SystemUITheme().BadgeFontFamily, FontSlant.Normal, FontWeight.Bold);
            c.SetFontSize(14);
            IconGridPaint.Draw(api, c, GridLayout.Width, 0, groups, Array.IndexOf(groups, model.Group),
                model.Page, model.Pages, visible.Select(v => v.Icon).ToArray(), Array.FindIndex(visible, v => v.Value == model.Selected));
            generateTexture(surface, ref texture);
            painted = model.Selected;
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
