using SystemUI;
using Vintagestory.API.Client;

namespace SeraphQoL.Interaction;

internal static class RadialStyle
{
    public static readonly UiTint Ring = new(0.10, 0.075, 0.055, 0.90);
    public static readonly UiTint Rim = new(0.07, 0.05, 0.04, 0.95);
    public static readonly UiTint Trim = new(0.62, 0.50, 0.36, 0.92);
    public static readonly UiTint Center = new(0.14, 0.105, 0.08, 0.92);
    public static readonly UiTint Inset = new(0.08, 0.06, 0.045, 0.70);
    public static readonly UiTint Glint = new(0.98, 0.88, 0.66, 0.28);
    public static readonly UiTint Shade = new(0.08, 0.06, 0.05, 0.55);
    public readonly record struct Sector(UiTint Fill, UiTint Stroke, double Width);
    public static readonly Sector Disabled = new(new(0.13, 0.10, 0.08, 0.78), new(0.40, 0.33, 0.25, 0.65), 1.6);
    public static readonly Sector Hover = new(new(0.44, 0.32, 0.21, 0.96), new(0.95, 0.83, 0.60, 1), 2.6);
    public static readonly Sector Selected = new(new(0.31, 0.23, 0.16, 0.94), new(0.84, 0.69, 0.48, 0.98), 2.2);
    public static readonly Sector Default = new(new(0.19, 0.15, 0.11, 0.92), new(0.65, 0.53, 0.38, 0.92), 1.8);

    public static TextBackground Label() => new()
    {
        FillColor = [0.19, 0.15, 0.11, 0.94],
        BorderWidth = Default.Width,
        BorderColor = [0.65, 0.53, 0.38, 0.95],
        Radius = 3,
        Padding = 6
    };
}
