using Vintagestory.API.Client;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;

namespace SeraphAtlas;

internal sealed class TerrainTextures(ICoreClientAPI client) : IDisposable
{
    private const int Size = 256;
    private const int Limit = 128;
#if SERAPH_INSTRUMENTATION
    internal Modules.Diagnostics.Probe Probe;
#endif
    private readonly ZoomCache<Tile> pages = new(Limit,
        (x, z, blocks) => new(client, x, z, blocks), tile => tile.Texture.Dispose());
    public int Count => pages.Count;
    public int BufferBytes => pages.SumBuffers(static tile => tile.Page.BufferBytes);
    public int Uploaded => pages.SumBuffers(static tile => tile.Texture.TextureId == 0 ? 0 : 1);
    public int Prepared { get; private set; }
    public Tint Tint { get; private set; } = new(true, true, 40);

    public void Recolor(Tint tint)
    {
        Tint = tint;
        pages.Clear();
    }
    private Vec2f view = new();

    private sealed class Tile(ICoreClientAPI api, int x, int z, int blocks)
    {
        public readonly AtlasPage Page = new(Size, blocks / Size);
        public readonly Vec3d Origin = new(x * blocks, 0, z * blocks);
        public LoadedTexture Texture = new(api, 0, Size, Size);
        public bool Dirty;
    }

    public void SetView(TerrainView? area) => pages.SetView(area);

    public bool InView(ChunkAddress address) => pages.InView(address);

    public void Prepare(ChunkAddress address, ChunkImage image)
    {
        if (pages.Prepare(address, 512) is not { } tile) return;
        var (x, z) = address.Offset(512);
        if (tile.Page.At(x / 2, z / 2) != Coverage.Unknown) return;
        tile.Page.Apply(address, image, Tint);
        tile.Dirty = true;
        Prepared++;
    }

    public ulong Covered(int x, int z) => pages.Find(new(x, z), pages.Size)?.Page.Covered(x, z) ?? 0;

    public bool Contains(ChunkAddress address)
    {
        int span = pages.Size;
        var (x, z) = address.Offset(span);
        return pages.Find(address, span) is { } tile &&
            tile.Page.At(x * Size / span, z * Size / span) != Coverage.Unknown;
    }

    public void Apply(ChunkAddress address, ChunkImage image, bool changed)
    {
        // A live observation also refreshes retained scales. Reads only fill the active view.
        if (!changed && Contains(address)) return;
        for (int size = Size; size <= 1024; size *= 2)
        {
            var tile = size == pages.Size && InView(address) ? pages.Get(address)
                : changed ? pages.Find(address, size) : null;
            if (tile == null) continue;
            tile.Page.Apply(address, image, Tint);
            tile.Dirty = true;
        }
    }

    public bool Draw(GuiElementMap map)
    {
        int uploads = 3;
        bool complete = true;
        float side = pages.Size * map.ZoomLevel;
        foreach (var tile in pages.Visible())
        {
            map.TranslateWorldPosToViewPos(tile.Origin, ref view);
            if (view.X + side <= 0 || view.Y + side <= 0 ||
                view.X >= map.Bounds.InnerWidth || view.Y >= map.Bounds.InnerHeight) continue;
            if (tile.Dirty && uploads > 0)
            {
                bool update = tile.Texture.TextureId != 0;
#if SERAPH_INSTRUMENTATION
                using var timing = Probe.Time("upload.ms");
#endif
                client.Render.LoadOrUpdateTextureFromRgba(tile.Page.Pixels, false, 1, ref tile.Texture);
                // 1.22.7 leaves the updated texture bound but builds mipmaps only on creation.
                if (update) client.Render.GlGenerateTex2DMipmaps();
                tile.Dirty = false;
                uploads--;
            }
            if (tile.Dirty) complete = false;
            if (tile.Texture.TextureId == 0) continue;
            double x = map.Bounds.renderX + view.X, y = map.Bounds.renderY + view.Y;
            client.Render.Render2DTexture(tile.Texture.TextureId, (int)x, (int)y,
                (int)(x + side) - (int)x, (int)(y + side) - (int)y, 50);
        }
        return complete;
    }

    public void Dispose()
    {
        pages.Clear();
    }
}
