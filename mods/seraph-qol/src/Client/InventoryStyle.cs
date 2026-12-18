using SystemUI;
using Vintagestory.API.MathTools;

namespace SeraphQoL.Client;

internal static class InventoryStyle
{
    public const double ButtonSize = 16;
    public const double Spacing = 24;
    public const double TitleBarRightReserve = 80;
    public const double TitleBarLeftReserve = 48;
    public const double TitleBarInset = 3;
    public const double HeaderFallbackInset = 4;
    public const double BadgeSize = 11;
    public const double BadgePadding = 2.5;
    public const double BadgeTextureSize = 12;
    public const double SlotTextureSize = 48;
    public static readonly int FavoriteColor = ColorUtil.ColorFromRgba(84, 185, 222, 255);
    public static readonly int LockColor = ColorUtil.ColorFromRgba(224, 198, 111, 255);
    public static readonly int StackColor = ColorUtil.ColorFromRgba(125, 230, 130, 255);
    public static readonly UiTint SelectionFill = new(0.80, 0.58, 0.36, 0.20);
    public static readonly UiTint SelectionStroke = new(0.62, 0.41, 0.20, 0.98);
    public static readonly UiTint InactiveFill = new(0.09, 0.07, 0.05, 0.28);
    public static readonly UiTint InactiveStripe = new(0.62, 0.50, 0.36, 0.34);
    public static readonly UiTint InactiveStroke = new(0.62, 0.50, 0.36, 0.42);
}
