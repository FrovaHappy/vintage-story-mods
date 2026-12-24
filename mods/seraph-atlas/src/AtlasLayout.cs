namespace SeraphAtlas;

internal static class AtlasLayout
{
    public static (double X, double Y)? MarkerDialog(double x, double y, double width, double height,
        double screenWidth, double screenHeight)
    {
        if (width <= 0 || height <= 0 || width + 16 > screenWidth || height + 16 > screenHeight)
            return null;
        double left = x + 14 + width <= screenWidth - 8 ? x + 14 : x - width - 14;
        return (Math.Clamp(left, 8, screenWidth - width - 8), Math.Clamp(y - 32, 8, screenHeight - height - 8));
    }

    public static MapMode GridHit(double x, double y) =>
        x >= 4 && x < 283 && y >= 4 && y < 72
            ? (MapMode)(1 + (int)((x - 4) / 93)) : MapMode.None;

    public static void RemoveCoordinates(System.Text.StringBuilder lines)
    {
        for (int i = 0; i < lines.Length; i++)
            if (lines[i] == '\n')
            {
                lines.Remove(0, i + 1);
                return;
            }
    }

    public static (int Width, int Height) Size(double width, double height) =>
        ((int)Math.Round(width * 1300 / 1440), (int)Math.Round(height * 692 / 900));

    public static int Top(double screenHeight, int mapHeight) =>
        Math.Max(0, (int)Math.Min(Math.Round(screenHeight * 48 / 900), screenHeight - mapHeight - 34 - 120));

    public static (int Metres, double Width) Ruler(double zoom, double scale)
    {
        double pixels = zoom / scale;
        double unit = Math.Pow(10, Math.Floor(Math.Log10(100 / pixels)));
        double span = unit * pixels;
        int metres = Math.Max(1, (int)Math.Round(unit * (span >= 65 ? 1 : span >= 30 ? 2 : span >= 13 ? 5 : 10)));
        return (metres, metres * pixels);
    }
}

internal sealed class DepositFilters
{
    public bool Chunks, Together;
    public bool Translocators = true;
    public int ChunkOpacity = 30;
    public string? Ore;
    public bool Visible = true;
    public bool Clay = true;
    public bool Peat = true;
    public byte Opacity = 40;
    public bool Sepia;
    public MapMode Mode { get; private set; }
    public void Toggle(MapMode mode)
    {
        if (mode == MapMode.Sepia) Sepia = !Sepia;
        else Mode = Mode == mode ? MapMode.None : mode;
    }
    public Tint Tint => Visible ? new(Clay, Peat, Opacity, Sepia) : new(false, false, 0, Sepia);
}
