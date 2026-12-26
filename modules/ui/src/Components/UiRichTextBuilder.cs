using Vintagestory.API.Client;
using Vintagestory.API.Common;

namespace SystemUI;

/// <summary>
/// Builds a single rich text block with styled text, SVGs and game stacks.
/// </summary>
public sealed class UiRichTextBuilder
{
    private readonly ICoreClientAPI _capi;
    private readonly SystemUITheme _theme;
    private readonly List<RichTextComponentBase> _components = [];

    public UiRichTextBuilder(ICoreClientAPI capi, SystemUITheme theme)
    {
        _capi = capi;
        _theme = theme;
    }

    public UiRichTextBuilder Text(string text, CairoFont? font = null)
    {
        if (string.IsNullOrEmpty(text)) return this;
        font ??= _theme.DetailFont();
        if (!text.Contains("<<", StringComparison.Ordinal)) return Literal(text, font);
        return Append(InlineMarkup.Parse(text), font);
    }

    public UiRichTextBuilder Message(string template, CairoFont? font, params object[] arguments) =>
        Append(InlineMarkup.Format(template, arguments), font ?? _theme.DetailFont());

    public UiRichTextBuilder Localized(string key, CairoFont? font = null, params object[] arguments) =>
        Message(Vintagestory.API.Config.Lang.GetUnformatted(key), font, arguments);

    private UiRichTextBuilder Append(IEnumerable<InlineMarkup.Run> runs, CairoFont original)
    {
        foreach (var run in runs)
        {
            var font = Styled(original, run.Style);
            if (run.Kind == "") Literal(run.Value, font);
            else if (!TryAppend(run, font)) Literal($"[{run.Value}]", font);
        }
        return this;
    }

    private CairoFont Styled(CairoFont original, InlineMarkup.Style style)
    {
        if (style == default) return original;
        var font = original.Clone();
        if (style.Bold) font.WithWeight(Cairo.FontWeight.Bold);
        if (style.Size > 0) font.WithFontSize(style.Size);
        return style.Color switch
        {
            null => font,
            "gold" => font.WithColor(_theme.HighlightColor),
            "positive" => font.WithColor(_theme.PositiveColor),
            "negative" => font.WithColor(_theme.NegativeColor),
            "warning" => font.WithColor(_theme.WarningColor),
            "muted" => font.WithColor(_theme.MutedColor),
            var rgb => font.WithColor([Convert.ToByte(rgb[1..3], 16) / 255d,
                Convert.ToByte(rgb[3..5], 16) / 255d, Convert.ToByte(rgb[5..7], 16) / 255d, 1])
        };
    }

    public UiRichTextBuilder Literal(string text, CairoFont? font = null)
    {
        if (!string.IsNullOrEmpty(text))
            _components.Add(new RichTextComponent(_capi, text, font ?? _theme.DetailFont()));
        return this;
    }

    private bool TryAppend(InlineMarkup.Run run, CairoFont font)
    {
        string code = run.Value;
        if (run.Kind is "item" or "block")
        {
            var world = _capi.World;
            if (world == null) return false;
            var location = new AssetLocation(code);
            ItemStack? stack = run.Kind == "item"
                ? world.GetItem(location) is { IsMissing: false } item ? new ItemStack(item) : null
                : world.GetBlock(location) is { IsMissing: false, Id: > 0 } block ? new ItemStack(block) : null;
            if (stack == null) return false;
            ItemIcon(stack, font.UnscaledFontsize, 0);
            return true;
        }

        if (run.Kind == "icon" && InlineMarkup.IsArrow(code))
        {
            _components.Add(new InlineTradeIcon(_capi, code, font));
            return true;
        }

        if (run.Kind == "icon" && (code is "wpCircle" or "wpHome" or "wpStar1" or "wpStar2"
            or "left" or "right" or "plus" or "undo" or "redo" or "dice" or "move"
            or "leftmousebutton" or "rightmousebutton" || _capi.Gui.Icons.CustomIcons.ContainsKey(code)))
        {
            _components.Add(new IconComponent(_capi, code, null, font));
            return true;
        }

        string path = InlineMarkup.SvgPath(code);
        var asset = _capi.Assets.TryGet(new AssetLocation(path));
        if (asset == null) return false;
        if (code == "gear") _components.Add(new InlineTradeIcon(_capi, code, font, asset));
        else VectorIcon(code, path, font);
        return true;
    }

    public UiRichTextBuilder Bold(string text, bool detail = true) =>
        Text(text, _theme.Font(_theme.NeutralColor, detail, bold: true));

    public UiRichTextBuilder Positive(string text, bool detail = true, bool bold = true) =>
        Text(text, _theme.PositiveFont(detail, bold));

    public UiRichTextBuilder Negative(string text, bool detail = true, bool bold = true) =>
        Text(text, _theme.NegativeFont(detail, bold));

    public UiRichTextBuilder Warning(string text, bool detail = true, bool bold = true) =>
        Text(text, _theme.WarningFont(detail, bold));

    public UiRichTextBuilder Highlight(string text, bool detail = true, bool bold = true) =>
        Text(text, _theme.HighlightFont(detail, bold));

    public UiRichTextBuilder Muted(string text, bool detail = true) =>
        Text(text, _theme.MutedFont(detail));

    public UiRichTextBuilder Color(string text, double[] rgba, bool detail = true, bool bold = false) =>
        Text(text, _theme.Font(rgba, detail, bold));

    public UiRichTextBuilder Trend(double deltaPct, bool detail = true, bool spaced = false, bool includeNeutralPct = true)
    {
        string label = SystemUITheme.TrendLabel(deltaPct, true, spaced, includeNeutralPct);
        return Text(label, _theme.TrendFont(deltaPct, detail));
    }

    public UiRichTextBuilder ItemIcon(ItemStack? stack, double size = 20, double rightPadding = 4)
    {
        if (stack?.Collectible != null)
        {
            _components.Add(new ItemstackTextComponent(_capi, stack, size, rightPadding, EnumFloat.Inline, null));
        }
        return this;
    }

    public UiRichTextBuilder VectorIcon(string iconName, string iconPath, CairoFont? font = null)
    {
        _components.Add(new IconComponent(_capi, iconName, iconPath, font ?? _theme.DetailFont()));
        return this;
    }

    public UiRichTextBuilder NewLine() => Text("\n");

    public RichTextComponentBase[] Build() => _components.ToArray();

    // Keep the game's wrapping and align the shape with the middle of the digits.
    private sealed class InlineTradeIcon : IconComponent
    {
        private readonly IAsset? _svg;
        private readonly double _size;

        public InlineTradeIcon(ICoreClientAPI api, string code, CairoFont style, IAsset? svg = null)
            : base(api, code, null, style)
        {
            _svg = svg;
            var bounds = BoundsPerLine[0];
            (_size, bounds.Width) = InlineMarkup.TradeIcon(code, bounds.Height);
        }

        public override void ComposeElements(Cairo.Context ctx, Cairo.ImageSurface surface)
        {
            var bounds = BoundsPerLine[0];
            double em = bounds.Height;
            double x = bounds.X + bounds.Width * .5;
            double y = bounds.Y + font.GetFontExtents().Ascent - em * (_svg != null ? .29 : .36);
            if (_svg != null)
            {
                int size = (int)Math.Round(_size);
                capi.Gui.DrawSvg(_svg, surface, (int)Math.Round(x - size * .5), (int)Math.Round(y - size * .5),
                    size, size, Vintagestory.API.MathTools.ColorUtil.ColorFromRgba(font.Color));
                return;
            }
            ctx.Save();
            ctx.SetSourceRGBA(font.Color[0], font.Color[1], font.Color[2], font.Color[3]);
            if (iconName == "return")
            {
                ctx.LineWidth = em * .12;
                ctx.MoveTo(x + em * .34, y - em * .33);
                ctx.LineTo(x + em * .34, y + em * .07);
                ctx.LineTo(x - em * .34, y + em * .07);
                ctx.Stroke();
                ctx.MoveTo(x - em * .09, y - em * .18);
                ctx.LineTo(x - em * .34, y + em * .07);
                ctx.LineTo(x - em * .09, y + em * .32);
                ctx.Stroke();
            }
            else
            {
                double h = _size * (iconName == "up" ? .34 : -.34);
                ctx.MoveTo(x, y - h);
                ctx.LineTo(x + _size * .5, y + h);
                ctx.LineTo(x - _size * .5, y + h);
                ctx.Fill();
            }
            ctx.Restore();
        }
    }
}
