using Cairo;
using Vintagestory.API.Client;

namespace Modules.Setting;

// The native editor owns input, selection and the caret. Draw syntax with its exact
// font and line breaks so coloring never inserts markup into the editable buffer.
internal sealed class JsonTextArea : GuiElementTextArea
{
    private LoadedTexture syntax;
    private readonly List<string> pages;
    private readonly int index;
    private bool dirty = true;
    private readonly JsonContract contract;
    private readonly List<(double Left, double Right, double Top, double Bottom, JsonContract.Property Property)> hits = [];

    internal JsonContract.Property? PropertyAt(int x, int y)
    {
        if (!Bounds.PointInside(x, y)) return null;
        double px = x - Bounds.renderX, py = y - Bounds.renderY;
        foreach (var hit in hits)
            if (px >= hit.Left && px < hit.Right && py >= hit.Top && py < hit.Bottom) return hit.Property;
        return null;
    }

    internal JsonTextArea(ICoreClientAPI client, ElementBounds bounds, CairoFont font,
        List<string> pages, int index, bool editable, JsonContract contract, Action<string> changed)
        : base(client, bounds, null, font.WithFont("monospace").WithFontSize(16).WithColor([1, 1, 1, 0]))
    {
        this.pages = pages;
        this.contract = contract;
        this.index = index;
        syntax = new(client);
        Enabled = editable;
        Autoheight = false;
        OnTextChanged = value =>
        {
            if (Enabled) changed(value);
            dirty = true;
        };
    }

    public override void ComposeTextElements(Context ctx, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        // Lineize uses InnerWidth. Setting text before layout wraps every space.
        var callback = OnTextChanged;
        OnTextChanged = null;
        SetValue(pages[index], false);
        SetMaxLines(19);
        OnTextChanged = callback;
        dirty = true;
        base.ComposeTextElements(ctx, surface);
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        base.RenderInteractiveElements(deltaTime);
        if (dirty)
        {
            Paint();
            dirty = false;
        }
        api.Render.Render2DTexturePremultipliedAlpha(syntax.TextureId, Bounds.renderX - scaled(54),
            Bounds.renderY, syntax.Width, syntax.Height);
    }

    private void Paint()
    {
        double gutter = scaled(54);
        using var surface = new ImageSurface(Format.Argb32, (int)(Bounds.OuterWidth + gutter), (int)Bounds.OuterHeight);
        using var c = GenContext(surface);
        Font.SetupContext(c);
        var metrics = c.FontExtents;
        string text = string.Concat(pages);
        int offset = pages.Take(index).Sum(p => p.Length);
        int number = 1;
        for (int i = 0; i < offset; i++) if (text[i] == '\n') number++;
        // Start at the logical line, including a string split over two pages.
        int start = offset == 0 ? 0 : text.LastIndexOf('\n', offset - 1) + 1;
        hits.Clear();
        using var keys = contract.Keys(text).GetEnumerator();
        bool hasKey = keys.MoveNext();
        text = text[start..];
        offset -= start;
        using var runs = JsonSyntax.Scan(text).GetEnumerator();
        bool more = runs.MoveNext();
        for (int row = 0; row < lines.Count; row++)
        {
            double y = metrics.Ascent + row * metrics.Height;
            if (offset == 0 || text[offset - 1] == '\n')
            {
                string label = number.ToString();
                c.SetSourceRGB(0.75, 0.68, 0.58);
                c.MoveTo(gutter - scaled(10) - c.TextExtents(label).XAdvance, y);
                c.ShowText(label);
            }
            int end = Math.Min(text.Length, offset + lines[row].Length);
            double x = gutter + 3;
            while (offset < end)
            {
                while (more && runs.Current.End <= offset) more = runs.MoveNext();
                if (!more) break;
                var run = runs.Current;
                int stop = Math.Min(end, run.End);
                string segment = text[offset..stop].TrimEnd('\r', '\n');
                int rgb = run.Kind switch
                {
                    "key" => 0xffd27d, "string" => 0xb6e59a, "number" => 0x87dafa,
                    "boolean" => 0xdab6ff, "null" => 0xffb482, "error" => 0xff8275, _ => 0xeee6d9
                };
                c.SetSourceRGB((rgb >> 16) / 255d, (rgb >> 8 & 255) / 255d, (rgb & 255) / 255d);
                c.MoveTo(x, y);
                c.ShowText(segment);
                double right = x + c.TextExtents(segment).XAdvance;
                if (run.Kind == "key")
                {
                    while (hasKey && keys.Current.End <= start + offset) hasKey = keys.MoveNext();
                    if (hasKey && keys.Current.Start == start + run.Start)
                        hits.Add((x - gutter, right - gutter, row * metrics.Height,
                            (row + 1) * metrics.Height, keys.Current.Property));
                }
                x = right;
                if (text[stop - 1] == '\n') number++;
                offset = stop;
            }
        }
        generateTexture(surface, ref syntax);
    }

    public override void Dispose()
    {
        syntax.Dispose();
        base.Dispose();
    }
}
