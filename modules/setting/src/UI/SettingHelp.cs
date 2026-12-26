using Vintagestory.API.Client;

namespace Modules.Setting;

internal static class SettingHelp
{
    internal static bool Contains(ElementBounds bounds, int x, int y) =>
        bounds.ParentBounds != null && bounds.Initialized && bounds.PointInside(x, y);

    internal static string Emphasis(string text, string color = "#F4CE83") =>
        $"<font color=\"{color}\" weight=\"bold\">{text}</font>";

    internal static string Property(string label, string value, string color = "#FFF4DD") =>
        Emphasis(label + ":") + $" <font color=\"{color}\">{value.Replace('<', '‹').Replace('>', '›')}</font>";
}
