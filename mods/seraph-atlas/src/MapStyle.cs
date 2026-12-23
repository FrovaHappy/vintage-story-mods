namespace SeraphAtlas;

internal enum MapMode { None, Sepia, Temperature, Wind }

internal static class MapStyle
{
    public static string? Soil(string code) => code switch
    {
        "peat-none" or "peat-verysparse" or "soil-high-normal" => "soil-medium-normal",
        "soil-high-sparse" => "soil-medium-sparse",
        "soil-high-verysparse" => "soil-medium-verysparse",
        "soil-high-none" => "soil-medium-none",
        _ => null
    };

    public static int Leaves(string code, int color) =>
        code is "fruittree-foliage" or "fruittree-leaves" ? Tint.Mix(color, 0x385d48, 72) :
        code.StartsWith("leaves-", StringComparison.Ordinal) || code.StartsWith("leavesbranchy-", StringComparison.Ordinal)
            ? Tint.Mix(color, 0x304f42, 32) : color;

    public static int Sepia(int rgba)
    {
        int light = ((rgba & 255) * 77 + (rgba >> 8 & 255) * 150 + (rgba >> 16 & 255) * 29) >> 8;
        return (rgba & unchecked((int)0xff000000)) | Math.Min(255, light * 6 / 5 + 9)
            | (light << 8) | (light * 7 / 10 << 16);
    }

    public static int Overlay(MapMode mode, double value) => mode switch
    {
        MapMode.Temperature => value < 10 ? Ramp(0xe07332, 0xb1e8ff, (value + 10) / 20)
            : Ramp(0xb1e8ff, 0x2933e4, (value - 10) / 25),
        MapMode.Wind => Ramp(0x776333, 0xf5ffad, value),
        _ => 0
    };

    private static int Ramp(int from, int to, double t) =>
        (Tint.Mix(from, to, (int)(Math.Clamp(t, 0, 1) * 100)) & 0xffffff) | unchecked((int)0xad000000);
}
