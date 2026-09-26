namespace Wandcrawl.Core.Materials;

/// <summary>
/// Fills a freshly generated chunk. Must be a pure function of the seed and the chunk position:
/// regenerating a chunk is how the Far and Pruned Persistence Tiers restore it.
/// </summary>
public interface IChunkSource
{
    /// <summary>Writes the <see cref="ChunkCoord.CellCount"/> Cells of <paramref name="coord"/>, row-major, into <paramref name="cells"/>.</summary>
    void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells);
}
