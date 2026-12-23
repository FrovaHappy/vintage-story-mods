using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace SeraphAtlas;

internal sealed class ClientSurface(ICoreClientAPI client)
{
    private readonly BlockPos position = new(0);
    private readonly Dictionary<string, Block?> soils = [];
    public long Unloaded, Air, Invalid, Partial, NoHeightMap;

    public Surface? Capture(ChunkAddress address)
    {
        var blocks = client.World.BlockAccessor;
        var map = blocks.GetMapChunk(address.X, address.Z);
        if (map?.RainHeightMap is not { Length: 1024 } heights)
        {
            NoHeightMap++;
            return null;
        }
        var surface = new Surface();
        heights.CopyTo(surface.Heights, 0);
        var west = blocks.GetMapChunk(address.X - 1, address.Z)?.RainHeightMap;
        var north = blocks.GetMapChunk(address.X, address.Z - 1)?.RainHeightMap;
        for (int i = 0; i < 32; i++)
        {
            surface.West[i] = west?[32 * i + 31] ?? heights[32 * i];
            surface.North[i] = north?[992 + i] ?? heights[i];
        }
        IWorldChunk? chunk = null;
        int last = -1;
        for (int i = 0; i < 1024; i++)
        {
            int y = surface.Heights[i];
            int id = 0;
            // A changed column can still report air at the previous rain height.
            // Only descend through a few already loaded blocks.
            while (true)
            {
                if (last != y >> 5)
                {
                    last = y >> 5;
                    chunk = blocks.GetChunk(address.X, last, address.Z);
                }
                if (chunk == null || chunk.Disposed)
                {
                    Unloaded++;
                    break;
                }
                id = chunk.UnpackAndReadBlock((y & 31) * 1024 + i, BlockLayersAccess.FluidOrSolid);
                if (id != 0) break;
                if (y == 0 || surface.Heights[i] - y >= 4)
                {
                    Air++;
                    break;
                }
                y--;
            }
            if (id <= 0 || id >= client.World.Blocks.Count)
            {
                if (id != 0) Invalid++;
                surface.Skip(i);
                continue;
            }
            surface.Heights[i] = (ushort)y;
            var block = client.World.Blocks[id];
            position.Set(address.X * 32 + i % 32, y, address.Z * 32 + i / 32);
            string code = block.Code.Path;
            if (MapStyle.Soil(code) is { } soil)
            {
                if (!soils.TryGetValue(soil, out var normal))
                    soils[soil] = normal = client.World.GetBlock(new AssetLocation("game", soil));
                block = normal ?? block;
            }
            surface.Colors[i] = MapStyle.Leaves(code, block.GetColor(client, position));
            surface.Materials[i] = code.StartsWith("rawclay-", StringComparison.Ordinal) ? Deposit.Clay
                : code.StartsWith("peat-", StringComparison.Ordinal) ? Deposit.Peat : Deposit.None;
        }
        if (surface.Missing == ChunkAddress.Area) return null;
        if (surface.Missing > 0) Partial++;
        return surface;
    }
}
