using Cairo;
using Modules.Utils.Inventory;
using SeraphQoL.Inventory;
using SeraphQoL.Inventory.ItemEvents;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Client;

public sealed record ItemActivityCardModel(
    string? LeadingText,
    string QuantityText,
    string? TotalText,
    string Name,
    bool IsPositive,
    ItemStack? IconStack,
    string IconKey,
    ItemActivityRowMetrics Metrics);

public sealed class ItemActivityCardRenderer : IDisposable
{
    public const double HorizontalPadding = 14.0;
    public const double VerticalPadding = 4.0;
    public const double SegmentGap = 6.0;
    public const double IconGap = 10.0;
    public const double RowSpacing = 4.0;
    public const double MaxRowWidth = 360.0;
    private const double BackgroundAlpha = 0.70;
    private const double BackgroundShade = 0.05;
    private const int MaxItemCacheEntries = 512;

    private readonly ICoreClientAPI _capi;
    private readonly ItemActivityTextureCache _textureCache;
    private readonly CairoFont _positiveFont;
    private readonly CairoFont _negativeFont;
    private readonly CairoFont _totalFont;
    private readonly CairoFont _nameFont;
    private readonly CairoFont _leadingFont;
    private readonly Dictionary<string, DummySlot> _slotCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ItemStack?> _stackCache = new(StringComparer.Ordinal);
    private readonly double _iconSize;
    private readonly double _rowHeight;

    public double IconSize => _iconSize;
    public double RowHeight => _rowHeight;
    public double HorizontalPaddingScaled => GuiElement.scaled(HorizontalPadding);
    public double SegmentGapScaled => GuiElement.scaled(SegmentGap);
    public double IconGapScaled => GuiElement.scaled(IconGap);
    public double RowSpacingScaled => GuiElement.scaled(RowSpacing);
    public double MaxRowWidthScaled => GuiElement.scaled(MaxRowWidth);
    public ItemActivityCardRenderer(ICoreClientAPI capi, SystemUI.SystemUITheme theme, int textureCacheCapacity = 128)
    {
        _capi = capi;
        _textureCache = new ItemActivityTextureCache(textureCacheCapacity);
        _positiveFont = theme.OverlayFont(theme.OverlayGain);
        _negativeFont = theme.OverlayFont(theme.OverlayLoss);
        _totalFont = theme.OverlayFont(theme.MutedColor);
        _nameFont = theme.OverlayFont(theme.OverlayText);
        _leadingFont = _totalFont;
        _iconSize = GuiElement.scaled(22.0);
        _rowHeight = _iconSize + GuiElement.scaled(VerticalPadding) * 2.0;
    }

    public ItemActivityCardModel MeasureCard(
        ItemHistoryEntry entry,
        bool showTotal,
        double maxRowWidth,
        string? leadingText = null)
    {
        ItemIdentity identity = ItemIdentityResolver.ToItemIdentity(entry.Item);
        string iconKey = BuildIconKey(identity);
        return MeasureCardCore(
            entry.DisplayName,
            entry.Sign,
            entry.Quantity,
            entry.TotalAfter,
            showTotal,
            maxRowWidth,
            leadingText,
            ResolveStack(identity, iconKey),
            iconKey);
    }

    public ItemActivityCardModel MeasureCard(
        ItemNotification notification,
        bool showTotal,
        double maxRowWidth,
        string? leadingText = null)
    {
        if (notification.IsSummary)
            return MeasureCardCore(notification.DisplayName, "+", notification.Quantity, null, false,
                maxRowWidth, leadingText, null, "activity-summary");
        ItemIdentity identity = ItemIdentityResolver.ToItemIdentity(notification.Item);
        string iconKey = BuildIconKey(identity);
        bool positive = notification.Sign == "+";
        return MeasureCardCore(
            notification.DisplayName,
            notification.Sign,
            notification.Quantity,
            notification.TotalAfter,
            showTotal,
            maxRowWidth,
            leadingText,
            ResolveStack(identity, iconKey),
            iconKey);
    }

    private ItemActivityCardModel MeasureCardCore(
        string displayName,
        string sign,
        int quantity,
        int? totalAfter,
        bool showTotal,
        double maxRowWidth,
        string? leadingText,
        ItemStack? iconStack,
        string iconKey)
    {
        bool positive = sign == "+";
        string quantityText = sign.Length > 0 ? sign + quantity : quantity.ToString();
        string? totalText = showTotal && totalAfter.HasValue
            ? $"({totalAfter})"
            : null;

        CairoFont quantityFont = positive ? _positiveFont : _negativeFont;
        double leadingWidth = string.IsNullOrEmpty(leadingText) ? 0.0 : MeasureWidth(_leadingFont, leadingText);
        double quantityWidth = MeasureWidth(quantityFont, quantityText);
        double totalWidth = totalText != null ? MeasureWidth(_totalFont, totalText) : 0.0;
        double fixedWidth = HorizontalPaddingScaled * 2.0
            + leadingWidth
            + (leadingWidth > 0.0 ? SegmentGapScaled : 0.0)
            + quantityWidth
            + (totalWidth > 0.0 ? SegmentGapScaled + totalWidth : 0.0)
            + SegmentGapScaled
            + IconGapScaled
            + _iconSize;
        double availableNameWidth = Math.Max(1.0, maxRowWidth - fixedWidth);
        string name = Ellipsize(displayName, _nameFont, availableNameWidth);
        double nameWidth = MeasureWidth(_nameFont, name);

        var metrics = new ItemActivityRowMetrics(leadingWidth, quantityWidth, totalWidth, nameWidth, _iconSize);
        return new ItemActivityCardModel(
            leadingText,
            quantityText,
            totalText,
            name,
            positive,
            iconStack,
            iconKey,
            metrics);
    }

    public void RenderCard(
        ItemActivityRowLayout layout,
        ItemActivityCardModel model,
        double alpha,
        double originX = 0.0,
        double originY = 0.0,
        bool drawBackground = true,
        float z = 50f)
    {
        if (alpha <= 0.01) return;

        if (drawBackground)
        {
            bool darkOnRight = layout.Icon.X >= layout.BackgroundX + layout.BackgroundWidth * 0.5;
            LoadedTexture background = GetBackgroundTexture(layout.BackgroundWidth, layout.BackgroundHeight, darkOnRight);
            if (background.TextureId > 0)
            {
                _capi.Render.Render2DTexturePremultipliedAlpha(
                    background.TextureId,
                    (float)(layout.BackgroundX + originX),
                    (float)(layout.BackgroundY + originY),
                    (float)layout.BackgroundWidth,
                    (float)layout.BackgroundHeight,
                    z,
                    new Vec4f(1f, 1f, 1f, (float)alpha));
            }
        }

        RenderSegment(layout.Leading, model.LeadingText, _leadingFont, "leading", alpha, originX, originY, z + 1f);
        RenderSegment(layout.Quantity, model.QuantityText, model.IsPositive ? _positiveFont : _negativeFont, model.IsPositive ? "positive" : "negative", alpha, originX, originY, z + 1f);
        RenderSegment(layout.Total, model.TotalText, _totalFont, "total", alpha, originX, originY, z + 1f);
        RenderSegment(layout.Name, model.Name, _nameFont, "name", alpha, originX, originY, z + 1f);

        if (model.IconStack != null && layout.Icon.Width > 0.0)
        {
            DummySlot slot = GetSlot(model.IconStack, model.IconKey);
            int colorRgba = ColorUtil.ColorFromRgba(255, 255, 255, (int)Math.Round(alpha * 255.0));
            _capi.Render.RenderItemstackToGui(
                slot,
                layout.Icon.X + originX + layout.Icon.Width * 0.5,
                layout.Icon.Y + originY + layout.Icon.Height * 0.5,
                z + 2f,
                (float)layout.Icon.Width,
                colorRgba,
                shading: true,
                rotate: false,
                showStackSize: false);
        }
    }

    public void Clear()
    {
        _textureCache.Clear();
        _slotCache.Clear();
        _stackCache.Clear();
    }

    public void Dispose()
    {
        Clear();
        _textureCache.Dispose();
    }

    private void RenderSegment(
        ItemActivitySegmentLayout segment,
        string? text,
        CairoFont font,
        string cachePrefix,
        double alpha,
        double originX,
        double originY,
        float z)
    {
        if (segment.Width <= 0.0 || string.IsNullOrEmpty(text)) return;

        LoadedTexture texture = _textureCache.GetOrCreate(
            cachePrefix + ":" + text,
            () => _capi.Gui.TextTexture.GenTextTexture(text, font, null));

        if (texture.TextureId <= 0) return;

        _capi.Render.Render2DTexturePremultipliedAlpha(
            texture.TextureId,
            (float)(segment.X + originX),
            (float)(segment.Y + originY + (segment.Height - texture.Height) / 2.0),
            texture.Width,
            texture.Height,
            z,
            new Vec4f(1f, 1f, 1f, (float)alpha));
    }

    private LoadedTexture GetBackgroundTexture(double width, double height, bool darkOnRight)
    {
        int textureWidth = Math.Max(1, (int)Math.Ceiling(width));
        int textureHeight = Math.Max(1, (int)Math.Ceiling(height));
        int quantizedWidth = Math.Max(8, (textureWidth + 3) / 4 * 4);
        string key = $"background:{(darkOnRight ? "right" : "left")}:{quantizedWidth}:{textureHeight}";
        return _textureCache.GetOrCreate(
            key,
            () => CreateBackgroundTexture(quantizedWidth, textureHeight, darkOnRight));
    }

    private LoadedTexture CreateBackgroundTexture(int width, int height, bool darkOnRight)
    {
        using var surface = new ImageSurface(Format.Argb32, width, height);
        using var context = new Context(surface);
        context.Operator = Operator.Clear;
        context.Paint();
        context.Operator = Operator.Over;

        context.Rectangle(0.0, 0.0, width, height);

        using var gradient = new LinearGradient(0.0, 0.0, width, 0.0);
        var transparent = new Color(BackgroundShade, BackgroundShade, BackgroundShade, 0);
        var dark = new Color(BackgroundShade, BackgroundShade, BackgroundShade, BackgroundAlpha);

        if (darkOnRight)
        {
            gradient.AddColorStop(0.0, transparent);
            gradient.AddColorStop(1.0, dark);
        }
        else
        {
            gradient.AddColorStop(0.0, dark);
            gradient.AddColorStop(1.0, transparent);
        }

        context.SetSource(gradient);
        context.Fill();

        var texture = new LoadedTexture(_capi);
        _capi.Gui.LoadOrUpdateCairoTexture(surface, true, ref texture);
        return texture;
    }

    private ItemStack? ResolveStack(ItemIdentity item, string key)
    {
        if (_stackCache.TryGetValue(key, out ItemStack? cached))
        {
            return cached;
        }

        if (_stackCache.Count >= MaxItemCacheEntries)
        {
            _stackCache.Clear();
        }

        ItemStack? stack = ItemStackResolver.Resolve(
            _capi.World,
            item.ItemClass,
            item.ItemId,
            item.Code,
            item.AttributesBase64);
        _stackCache[key] = stack;
        return stack;
    }

    private DummySlot GetSlot(ItemStack stack, string key)
    {
        if (_slotCache.TryGetValue(key, out DummySlot? slot))
        {
            return slot;
        }

        if (_slotCache.Count >= MaxItemCacheEntries)
        {
            _slotCache.Clear();
        }

        slot = new DummySlot(stack);
        _slotCache[key] = slot;
        return slot;
    }

    private static string BuildIconKey(ItemIdentity item)
    {
        return string.IsNullOrEmpty(item.AttributesBase64)
            ? $"{item.ItemClass}:{item.ItemId}:{item.Code}"
            : $"{item.ItemClass}:{item.ItemId}:{item.Code}:{item.AttributesBase64}";
    }

    private static double MeasureWidth(CairoFont font, string text)
    {
        if (string.IsNullOrEmpty(text)) return 0.0;
        return font.GetTextExtents(text).Width;
    }

    private static string Ellipsize(string text, CairoFont font, double maxWidth)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (MeasureWidth(font, text) <= maxWidth) return text;

        const string ellipsis = "…";
        double ellipsisWidth = MeasureWidth(font, ellipsis);
        if (ellipsisWidth > maxWidth) return string.Empty;

        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            double width = MeasureWidth(font, text[..mid]) + ellipsisWidth;
            if (width <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return low <= 0 ? ellipsis : text[..low] + ellipsis;
    }
}
