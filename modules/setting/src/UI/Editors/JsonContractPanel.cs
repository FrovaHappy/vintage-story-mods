using Cairo;
using Vintagestory.API.Client;

namespace Modules.Setting;

internal sealed class JsonContractPanel(ICoreClientAPI client, ElementBounds bounds, CairoFont font,
    JsonContract contract, JsonTextArea area) : GuiElement(client, bounds)
{
    private LoadedTexture texture = new(client);
    private LoadedTexture tooltip = new(client);
    private JsonContract.Row[] lines = [];
    private JsonContract.Property? active;
    private double lineHeight;
    public override double DrawOrder => 1;
    private int first, visible;
    private bool dirty = true;

    public void Scroll(int delta)
    {
        int next = Math.Clamp(first + delta, 0, Math.Max(0, lines.Length - visible));
        if (next == first) return;
        first = next;
        dirty = true;
    }

    public override void ComposeElements(Context ctx, ImageSurface surface)
    {
        Bounds.CalcWorldBounds();
        font.WithFont("monospace").WithFontSize(15);
        int width = (int)((Bounds.InnerWidth - scaled(26)) / font.GetTextExtents("M").XAdvance);
        lines = contract.Wrapped(Math.Max(10, width)).ToArray();
        lineHeight = font.GetFontExtents().Height;
        visible = Math.Max(1, (int)((Bounds.InnerHeight - scaled(16)) / lineHeight));
        active = null;
        dirty = true;
    }

    public override void RenderInteractiveElements(float deltaTime)
    {
        int x = api.Input.MouseX, y = api.Input.MouseY;
        var property = area.PropertyAt(x, y);
        bool fromJson = property != null;
        if (!fromJson && Bounds.PointInside(x, y))
        {
            int row = (int)Math.Floor((y - Bounds.renderY - scaled(8)) / lineHeight);
            if (row >= 0 && row < visible && first + row < lines.Length)
                property = lines[first + row].Property;
        }
        if (active != property)
        {
            active = property;
            dirty = true;
            if (property != null)
            {
                if (fromJson)
                {
                    int row = Array.FindIndex(lines, l => l.Property == property);
                    if (row < first || row >= first + visible)
                        first = Math.Clamp(row - visible / 2, 0, Math.Max(0, lines.Length - visible));
                }
                PaintTooltip(property);
            }
        }
        if (dirty)
        {
            using var surface = new ImageSurface(Format.Argb32, (int)Bounds.OuterWidth, (int)Bounds.OuterHeight);
            using var c = GenContext(surface);
            c.SetSourceRGBA(0.07, 0.05, 0.03, 0.55);
            c.Paint();
            font.SetupContext(c);
            var metrics = c.FontExtents;
            for (int i = 0; i < visible && first + i < lines.Length; i++)
            {
                var entry = lines[first + i];
                string line = entry.Text;
                if (active != null && entry.Property == active)
                {
                    c.SetSourceRGBA(1, 0.76, 0.34, 0.22);
                    c.Rectangle(0, scaled(8) + i * metrics.Height, Bounds.InnerWidth, metrics.Height);
                    c.Fill();
                }
                bool comment = line.TrimStart().StartsWith("//");
                int split = comment ? -1 : line.IndexOf(':');
                c.MoveTo(scaled(10), scaled(8) + metrics.Ascent + i * metrics.Height);
                if (split >= 0)
                {
                    c.SetSourceRGB(1, 0.82, 0.49);
                    c.ShowText(line[..(split + 1)]);
                }
                if (comment) c.SetSourceRGB(0.76, 0.88, 0.65);
                else c.SetSourceRGB(0.6, 0.86, 1);
                c.ShowText(line[(split + 1)..]);
            }
            if (lines.Length > visible)
            {
                double step = Bounds.OuterHeight / lines.Length;
                c.SetSourceRGB(0.88, 0.71, 0.42);
                c.Rectangle(Bounds.OuterWidth - scaled(4), first * step, scaled(3), visible * step);
                c.Fill();
            }
            generateTexture(surface, ref texture);
            dirty = false;
        }
        api.Render.Render2DTexturePremultipliedAlpha(texture.TextureId, Bounds);
        if (active == null) return;
        var anchor = fromJson ? area.Bounds : Bounds;
        double left = Math.Clamp(x + scaled(12), anchor.renderX, anchor.renderX + Math.Max(0, anchor.InnerWidth - tooltip.Width));
        double top = y + scaled(22);
        if (top + tooltip.Height > anchor.renderY + anchor.InnerHeight)
            top = Math.Max(anchor.renderY, y - scaled(22) - tooltip.Height);
        api.Render.Render2DTexturePremultipliedAlpha(tooltip.TextureId, left, top, tooltip.Width, tooltip.Height);
    }

    private void PaintTooltip(JsonContract.Property property)
    {
        double pad = scaled(12);
        int width = Math.Max(10, (int)((Bounds.InnerWidth - 2 * pad) / font.GetTextExtents("M").XAdvance));
        var title = JsonContract.Wrap([$"{property.Name}: {property.Type}"], width).Take(3).ToArray();
        string[] help = property.Help.Length == 0 ? [] : JsonContract.Wrap([property.Help], width).Take(7).ToArray();
        using var surface = new ImageSurface(Format.Argb32, (int)Bounds.InnerWidth,
            (int)Math.Ceiling(2 * pad + (title.Length + help.Length) * lineHeight));
        using var c = GenContext(surface);
        c.SetSourceRGB(0.8, 0.63, 0.36);
        c.Paint();
        c.SetSourceRGB(0.14, 0.11, 0.08);
        c.Rectangle(1, 1, surface.Width - 2, surface.Height - 2);
        c.Fill();
        font.SetupContext(c);
        double y = pad + c.FontExtents.Ascent;
        void Draw(string line)
        {
            c.MoveTo(pad, y);
            c.ShowText(line);
            y += lineHeight;
        }
        c.SetSourceRGB(1, 0.82, 0.49);
        foreach (string line in title) Draw(line);
        c.SetSourceRGB(1, 0.95, 0.85);
        foreach (string line in help) Draw(line);
        generateTexture(surface, ref tooltip);
    }

    public override void Dispose()
    {
        texture.Dispose();
        tooltip.Dispose();
        base.Dispose();
    }
}
