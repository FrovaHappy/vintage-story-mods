using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

// Only the open full map owns a live sample. Never send these pixels to the terrain store.
internal sealed class LocalOverlay(ICoreClientAPI client) : IDisposable
{
    private const int Side = 512;
    private const int Cells = Side / 32;
    private readonly int[] pixels = new int[Cells * Cells];
    private readonly double[] weather = new double[256];
    private readonly Vec3d origin = new();
    private Vec2f view = new();
    private readonly BlockPos pos = new(0);
    private LoadedTexture texture = new(client, 0, Cells, Cells);
    private MapMode mode;
    private int next;
    private long resample;
    private bool dirty;

    public void Draw(GuiElementMap map, MapMode selected, TerrainTextures terrain)
    {
        var player = client.World.Player.Entity.Pos.AsBlockPos;
        int x = (player.X & ~31) - 256, z = (player.Z & ~31) - 256;
        long now = Environment.TickCount64;
        if (mode != selected || x != origin.X || z != origin.Z)
        {
            mode = selected;
            origin.Set(x, 0, z);
            Array.Clear(pixels);
            next = 0;
            resample = 0;
            dirty = true;
        }
        if (now >= resample)
        {
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int n = 0; n < 64; n++)
            {
                // Start in the player's chunk.
                int index = (next + 136) & 255;
                Sample(index, terrain);
                if (++next == 256)
                {
                    next = 0;
                    resample = now + 1500;
                    break;
                }
                if (System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds >= 1) break;
            }
        }
        if (dirty)
        {
            bool update = texture.TextureId != 0;
            client.Render.LoadOrUpdateTextureFromRgba(pixels, false, 1, ref texture);
            if (update) client.Render.GlGenerateTex2DMipmaps();
            dirty = false;
        }
        map.TranslateWorldPosToViewPos(origin, ref view);
        double left = map.Bounds.renderX + view.X, top = map.Bounds.renderY + view.Y;
        double side = Side * map.ZoomLevel;
        client.Render.Render2DTexture(texture.TextureId, (int)left, (int)top,
            (int)(left + side) - (int)left, (int)(top + side) - (int)top, 50);
    }

    private void Sample(int index, TerrainTextures terrain)
    {
        int dx = (index & 15) * 32, dz = (index >> 4) * 32;
        int x = (int)origin.X + dx, z = (int)origin.Z + dz;
        var key = ChunkAddress.At(x, z);
        var blocks = client.World.BlockAccessor;
        var heights = terrain.InView(key) && terrain.Contains(key) ? blocks.GetMapChunk(key.X, key.Z)?.RainHeightMap : null;
        int uniform = 0;
        if (heights is { Length: 1024 })
        {
            pos.Set(x + 16, heights[528], z + 16);
            if (mode == MapMode.Wind)
            {
                var wind = blocks.GetWindSpeedAt(pos);
                weather[index] = Math.Sqrt(wind.X * wind.X + wind.Z * wind.Z);
            }
            else weather[index] = blocks.GetClimateAt(pos)?.Temperature ?? double.NaN;
            if (double.IsFinite(weather[index])) uniform = MapStyle.Overlay(mode, weather[index]);
        }
        if (pixels[index] == uniform) return;
        pixels[index] = uniform;
        dirty = true;
    }

    public string Read(Vec3d world)
    {
        int x = (int)Math.Floor(world.X - origin.X), z = (int)Math.Floor(world.Z - origin.Z);
        if ((uint)x >= Side || (uint)z >= Side) return "—";
        int index = (z >> 5) * Cells + (x >> 5);
        if (pixels[index] == 0) return "—";
        var blocks = client.World.BlockAccessor;
        pos.Set((int)origin.X + x, (int)world.Y, (int)origin.Z + z);
        if (blocks.GetMapChunk(pos.X >> 5, pos.Z >> 5) == null) return "—";
        return mode == MapMode.Temperature ? $"{weather[index]:0.0} °C" : $"{weather[index]:0.00}";
    }

    public void Dispose() => texture.Dispose();
}
