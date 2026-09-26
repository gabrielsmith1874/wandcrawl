using Wandcrawl.Core.Materials;

namespace Wandcrawl.Tests.Core.Materials;

/// <summary>ADR 0002 for the Material Layer: same seed and actions give the same state, for any worker count.</summary>
public class MaterialDeterminismTests
{
    private static readonly MaterialLayerOptions Wide = new()
    {
        ActiveWidth = 8 * ChunkCoord.Size,
        ActiveHeight = 6 * ChunkCoord.Size,
        NearDistance = 1,
        FarDistance = 3,
        NearTicks = 120,
        FarTicks = 240,
        ReactionCap = 16,
    };

    [Fact]
    public void Same_seed_and_actions_give_the_same_state_every_tick()
    {
        Assert.Equal(Trace(Wide, seed: 7), Trace(Wide, seed: 7));
    }

    [Fact]
    public void Worker_count_does_not_change_the_state()
    {
        var sequential = Trace(Wide, seed: 3);
        var parallel = Trace(Wide with { Workers = 4 }, seed: 3);

        for (var tick = 0; tick < sequential.Length; tick++)
        {
            Assert.True(sequential[tick] == parallel[tick], $"4 workers diverged from 1 worker at tick {tick}.");
        }
    }

    [Fact]
    public void Different_seeds_generate_different_chunks()
    {
        Assert.NotEqual(Generate(1, new ChunkCoord(0, 0)), Generate(2, new ChunkCoord(0, 0)));
    }

    [Fact]
    public void Generation_is_a_pure_function_of_seed_and_chunk()
    {
        var coord = new ChunkCoord(-3, 5);

        Assert.Equal(Generate(9, coord), Generate(9, coord));
    }

    [Fact]
    public void Default_generation_has_height_variation_and_several_materials()
    {
        var cells = Enumerable.Range(0, 16).SelectMany(i => Generate(1, new ChunkCoord((i % 4) - 2, (i / 4) - 2))).ToList();

        Assert.True(cells.Max(c => c.Height) - cells.Min(c => c.Height) >= 16);
        Assert.True(cells.Select(c => c.Material).Distinct().Count() >= 3);
    }

    /// <summary>State Hash after each tick of a scripted run that spreads fire and water across chunk borders and moves the focus.</summary>
    private static ulong[] Trace(MaterialLayerOptions options, ulong seed)
    {
        using var layer = new MaterialLayer(seed, options);
        var hashes = new ulong[241];
        hashes[0] = layer.Hash();
        for (var tick = 0; tick < 240; tick++)
        {
            if (tick % 20 == 0)
            {
                var x = (tick * 13 % 400) - 200;
                var y = (tick * 7 % 300) - 150;
                for (var i = -8; i <= 8; i++)
                {
                    layer.Place(x + i, y, MaterialId.Spark);
                    layer.Place(x + i, y + 3, MaterialId.Water);
                    layer.Place(x + i, y - 3, MaterialId.Fire);
                    layer.Place(ChunkCoord.Size - 1, y + i, MaterialId.Oil);
                }

                layer.Place(ChunkCoord.Size, y, MaterialId.Fire);
                layer.Deposit(-x, -y, MaterialId.Gas, 12);
            }

            layer.SetFocus(tick, tick / 2);
            layer.Step();
            hashes[tick + 1] = layer.Hash();
        }

        return hashes;
    }

    private static Cell[] Generate(ulong seed, ChunkCoord coord)
    {
        var cells = new Cell[ChunkCoord.CellCount];
        new NoiseChunks().Generate(seed, coord, cells);
        return cells;
    }
}
