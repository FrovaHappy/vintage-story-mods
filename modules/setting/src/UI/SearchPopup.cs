using Cairo;
using Vintagestory.API.Client;

namespace Modules.Setting;

internal readonly record struct SearchLayout(int Count, int Cursor)
{
    public const int Width = 510, Header = 40, Row = 52, PageSize = 5;
    public int Start => Cursor / PageSize * PageSize;
    public int Rows => Math.Min(PageSize, Count - Start);
    public int Footer => Header + Math.Max(1, Rows) * Row;
    public int Height => Footer + (Count > 0 ? 36 : 4);
    public int RowAt(int x, int y) =>
        x >= 0 && x < Width && y >= Header && y < Footer && Rows > 0 ? Start + (y - Header) / Row : -1;
}

public sealed partial class GuiDialogSettings
{
    private sealed class SearchPopup(GuiDialogSettings owner, ElementBounds input, ElementBounds bounds)
        : GuiElement(owner.capi, bounds)
    {
        private const int Width = SearchLayout.Width;
        private LoadedTexture texture = new(owner.capi);
        private int painted = -1;
        private SearchLayout Layout => new(owner._matches.Count, owner._cursor);
        public override double DrawOrder => 1;
        public bool OverInput(int x, int y) => input.PointInside(x, y);
        public void Invalidate() => painted = -1;

        public override void ComposeElements(Context ctx, ImageSurface surface)
        {
            Bounds.CalcWorldBounds();
            Invalidate();
        }

        private (int X, int Y) Local(int x, int y) =>
            ((int)Math.Floor((x - Bounds.renderX) / scaled(1)), (int)Math.Floor((y - Bounds.renderY) / scaled(1)));

        public void Hover(int x, int y)
        {
            var p = Local(x, y);
            int row = Layout.RowAt(p.X, p.Y);
            if (row >= 0) owner._cursor = row;
        }

        public bool Click(int mouseX, int mouseY)
        {
            var (x, y) = Local(mouseX, mouseY);
            var layout = Layout;
            if (x < 0 || x >= Width || y < 0 || y >= layout.Height) return false;
            int row = layout.RowAt(x, y);
            if (y < SearchLayout.Header)
            {
                owner._filter = (SearchFilter)(x * 5 / Width);
                owner.SubmitSearch();
            }
            else if (owner._hiddenResults > 0 && (layout.Count == 0 || y >= layout.Footer && x < Width - 152))
                owner.SwitchMode();
            else if (row >= 0) owner.SelectResult(row);
            else if (y >= layout.Footer && layout.Count > SearchLayout.PageSize)
            {
                if (x >= Width - 40 && layout.Start + layout.Rows < layout.Count)
                    owner._cursor = layout.Start + layout.Rows;
                else if (x >= Width - 152 && x < Width - 112 && layout.Start > 0)
                    owner._cursor = layout.Start - SearchLayout.PageSize;
            }
            return true;
        }

        public override void RenderInteractiveElements(float deltaTime)
        {
            if (!owner._searching) return;
            if (painted != owner._cursor)
            {
                using var surface = new ImageSurface(Format.Argb32, (int)Math.Ceiling(scaled(Width)),
                    (int)Math.Ceiling(scaled(Layout.Height)));
                using var c = GenContext(surface);
                c.Scale(scaled(1), scaled(1));
                Paint(c, Layout);
                generateTexture(surface, ref texture);
                painted = owner._cursor;
            }
            // DrawOrder schedules the draw call; depth must also clear icons, scrollbars
            // and the expanded dropdown (316 plus its 200-unit translation).
            api.Render.Render2DTexturePremultipliedAlpha(texture.TextureId, Bounds.renderX, Bounds.renderY,
                texture.Width, texture.Height, 550f);
        }

        private void Paint(Context c, SearchLayout layout)
        {
            const int gold = 0xe7bd72, ivory = 0xfff2db, muted = 0xd0bda4, dark = 0x30271f;
            void Color(int rgb) => c.SetSourceRGB((rgb >> 16) / 255d, (rgb >> 8 & 255) / 255d, (rgb & 255) / 255d);
            void Box(int x, int y, int w, int h, int color)
            {
                Color(color);
                c.Rectangle(x, y, w, h);
                c.Fill();
            }
            void Label(string value, int x, int y, int max, int color, int size, bool bold = false, bool center = false)
            {
                c.SelectFontFace(owner.Theme.BadgeFontFamily, FontSlant.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
                c.SetFontSize(size);
                string text = value.Replace('\n', ' ').Replace('\r', ' ');
                if (c.TextExtents(text).XAdvance > max)
                {
                    int end = text.Length;
                    do
                    {
                        end--;
                        if (end > 0 && char.IsLowSurrogate(text[end])) end--;
                    } while (end > 0 && c.TextExtents(text[..end] + "…").XAdvance > max);
                    text = text[..end] + "…";
                }
                Color(color);
                c.MoveTo(center ? x + (max - c.TextExtents(text).XAdvance) / 2 : x, y);
                c.ShowText(text);
            }

            Box(0, 0, Width, layout.Height, 0x17120e);
            Box(1, 1, Width - 2, layout.Height - 2, 0x947854);
            Box(2, 2, Width - 4, layout.Height - 4, dark);
            foreach (var filter in Enum.GetValues<SearchFilter>())
            {
                int x = (int)filter * Width / 5;
                bool active = filter == owner._filter;
                if (active)
                {
                    Box(x + 3, 3, Width / 5 - 5, 34, 0x60482f);
                    Box(x + 3, 35, Width / 5 - 5, 2, gold);
                }
                Label(Text("search-" + filter.ToString().ToLowerInvariant()), x + 4, 25, Width / 5 - 8,
                    active ? gold : ivory, 13, active, true);
            }
            if (layout.Count == 0)
            {
                Label(owner._hiddenResults > 0 ? Text("advanced-results", owner._hiddenResults) : Text("search-empty"), 14, 70, Width - 28, gold, 14);
                return;
            }
            for (int i = 0; i < layout.Rows; i++)
            {
                int y = SearchLayout.Header + i * SearchLayout.Row;
                int index = layout.Start + i;
                var (hit, locked) = owner._matches[index];
                bool selected = index == layout.Cursor;
                Box(3, y, Width - 6, SearchLayout.Row - 1, selected ? 0x60482f : 0x403428);
                if (selected) Box(3, y, 4, SearchLayout.Row - 1, gold);
                Label(hit.Label, 16, y + 21, Width - (locked ? 158 : 32), selected ? gold : ivory, 16, true);
                if (locked) Label(Text("search-locked"), Width - 138, y + 21, 128, muted, 12, false, true);
                string path = hit.Path;
                string prefix = owner._draft?.Workspace.DisplayName + SettingSearch.PathSeparator;
                if (owner._draft != null && path.StartsWith(prefix, StringComparison.Ordinal)) path = path[prefix.Length..];
                Label(path, 16, y + 41, Width - 32, muted, 13);
            }
            int baseline = layout.Footer + 23;
            string scope = owner._draft == null ? Text("search-global") + " · " : "";
            Label(owner._hiddenResults > 0 ? Text("advanced-results", owner._hiddenResults) : scope + Text("search-count", layout.Count), 16, baseline, 330, gold, 13);
            if (layout.Count <= SearchLayout.PageSize) return;
            Label($"{layout.Start + 1}-{layout.Start + layout.Rows}", Width - 112, baseline, 72, ivory, 13, false, true);
            Color(gold);
            if (layout.Start > 0) IconGridPaint.Chevron(c, Width - 132, baseline - 5, -1);
            if (layout.Start + layout.Rows < layout.Count) IconGridPaint.Chevron(c, Width - 20, baseline - 5, 1);
        }

        public override void Dispose()
        {
            texture.Dispose();
            base.Dispose();
        }
    }
}
