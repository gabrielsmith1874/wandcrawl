using Wandcrawl.Core.Materials;

namespace Wandcrawl.Tests.Core.Materials;

/// <summary>Generates every Cell from a function of its world position.</summary>
internal sealed class FuncChunks(Func<int, int, Cell> cellAt) : IChunkSource
{
    public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells)
    {
        for (var y = 0; y < ChunkCoord.Size; y++)
        {
            for (var x = 0; x < ChunkCoord.Size; x++)
            {
                cells[(y * ChunkCoord.Size) + x] = cellAt(coord.OriginX + x, coord.OriginY + y);
            }
        }
    }
}

/// <summary>Small, controlled Material Layers focused on the origin: the Active Chunks are the four covering Cells [-64, 64) on both axes.</summary>
internal static class Layers
{
    public static readonly MaterialLayerOptions Small = new()
    {
        ActiveWidth = 64,
        ActiveHeight = 64,
        NearDistance = 2,
        FarDistance = 6,
        NearTicks = 600,
        FarTicks = 1200,
    };

    public static MaterialLayer Create(Func<int, int, Cell> cellAt, MaterialLayerOptions? options = null, ulong seed = 1) =>
        new(seed, options ?? Small, new FuncChunks(cellAt));

    public static MaterialLayer Flat(MaterialId ground, MaterialLayerOptions? options = null) =>
        Create((_, _) => Cell.Bare(ground, 50), options);

    public static void Run(this MaterialLayer layer, int ticks)
    {
        for (var i = 0; i < ticks; i++)
        {
            layer.Step();
        }
    }

    public static Cell At(this MaterialLayer layer, int x, int y)
    {
        Assert.True(layer.TryGetCell(x, y, out var cell), $"({x}, {y}) is outside the Active Chunks.");
        return cell;
    }

    /// <summary>Every Cell of the Active Chunks with its position, row by row.</summary>
    public static List<(int X, int Y, Cell Cell)> Cells(this MaterialLayer layer, int left = -64, int top = -64, int size = 128)
    {
        var cells = new List<(int, int, Cell)>();
        for (var y = top; y < top + size; y++)
        {
            for (var x = left; x < left + size; x++)
            {
                if (layer.TryGetCell(x, y, out var cell))
                {
                    cells.Add((x, y, cell));
                }
            }
        }

        return cells;
    }

    public static ulong Hash(this MaterialLayer layer)
    {
        var hasher = new Wandcrawl.Core.Determinism.StateHasher();
        layer.HashState(hasher);
        return hasher.Value;
    }
}
