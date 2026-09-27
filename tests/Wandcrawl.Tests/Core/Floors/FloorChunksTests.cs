using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Tests.Core.Floors;

public class FloorChunksTests
{
    [Fact]
    public void Prepared_kept_and_released_chunks_come_out_as_chunks_built_on_demand()
    {
        var prepared = new FloorChunks(8, Content.Base);
        var fresh = new FloorChunks(8, Content.Base);
        var calls = 0;
        while (!prepared.Prepare(2, 16))
        {
            Assert.True(++calls < 1000, "Preparing a Floor never finished.");
        }

        var area = fresh.Plan(2).Area;
        var (a, b) = (new Cell[ChunkCoord.CellCount], new Cell[ChunkCoord.CellCount]);
        for (var pass = 0; pass < 3; pass++)
        {
            for (var y = area.Top; y <= area.Bottom; y += ChunkCoord.Size)
            {
                for (var x = area.Left; x <= area.Right; x += ChunkCoord.Size)
                {
                    var coord = ChunkCoord.Of(x, y);
                    prepared.Generate(8, coord, a);
                    fresh.Generate(8, coord, b);
                    Assert.True(a.AsSpan().SequenceEqual(b), $"Chunk {coord} differs on pass {pass}.");
                }
            }

            prepared.ReleaseAbove(3);
        }
    }
}
