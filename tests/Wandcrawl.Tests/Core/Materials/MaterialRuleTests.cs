using Wandcrawl.Core.Materials;

namespace Wandcrawl.Tests.Core.Materials;

/// <summary>Each Material behavior and Reaction on small hand-made layers.</summary>
public class MaterialRuleTests
{
    [Theory]
    [InlineData(MaterialId.Water)]
    [InlineData(MaterialId.Oil)]
    public void Liquids_flow_downhill_and_are_conserved(MaterialId liquid)
    {
        // Height falls toward +x.
        using var layer = Layers.Create((x, _) => Cell.Bare(MaterialId.Stone, (byte)(100 - x)));
        for (var y = -5; y <= 5; y++)
        {
            layer.Place(0, y, liquid);
        }

        layer.Run(600);

        var cells = layer.Cells().Where(c => c.Cell.Material == liquid).ToList();
        Assert.Equal(11, cells.Count);
        Assert.All(cells, c => Assert.True(c.X > 20, $"{liquid} at x={c.X} did not run downhill."));
    }

    [Fact]
    public void Liquid_never_climbs()
    {
        // A pit at the origin inside a ring that rises outward.
        using var layer = Layers.Create((x, y) => Cell.Bare(MaterialId.Stone, (byte)(40 + Math.Max(Math.Abs(x), Math.Abs(y)))));
        layer.Place(0, 0, MaterialId.Water);
        layer.Place(1, 0, MaterialId.Water);

        for (var tick = 0; tick < 200; tick++)
        {
            layer.Step();
            Assert.All(layer.Cells().Where(c => c.Cell.Material == MaterialId.Water), c => Assert.True(c.Cell.Height <= 41));
        }

        Assert.Equal(MaterialId.Water, layer.At(0, 0).Material);
    }

    [Fact]
    public void A_lone_puddle_on_flat_ground_stays_put()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(3, 4, MaterialId.Water);

        layer.Run(120);

        Assert.Equal(MaterialId.Water, layer.At(3, 4).Material);
        Assert.Equal(1, layer.CountActive(MaterialId.Water));
    }

    [Fact]
    public void A_pool_on_a_slope_settles_in_the_hollow()
    {
        // A bowl of square rings around the origin.
        using var layer = Layers.Create((x, y) => Cell.Bare(MaterialId.Stone, (byte)(20 + Math.Max(Math.Abs(x), Math.Abs(y)))));
        for (var y = 10; y < 13; y++)
        {
            for (var x = 10; x < 13; x++)
            {
                layer.Place(x, y, MaterialId.Water);
            }
        }

        layer.Run(900);

        var water = layer.Cells().Where(c => c.Cell.Material == MaterialId.Water).ToList();
        Assert.Equal(9, water.Count);
        Assert.Equal(MaterialId.Water, layer.At(0, 0).Material);
        Assert.All(water, c => Assert.True(Math.Max(Math.Abs(c.X), Math.Abs(c.Y)) <= 2, $"water stuck at ({c.X}, {c.Y})"));
    }

    [Theory]
    [InlineData(-1, 10, 2, 10)] // The hollow lies three Cells into the chunk beside the water's.
    [InlineData(-1, -1, 1, 0)] // The hollow lies beside the path, in the chunk diagonal to the water's.
    public void Water_at_rest_on_a_chunk_edge_flows_into_a_hollow_emptied_in_another_chunk(int waterX, int waterY, int hollowX, int hollowY)
    {
        using var layer = Layers.Create((x, y) => Cell.Bare(MaterialId.Sand, (byte)(x == hollowX && y == hollowY ? 49 : 50)));
        layer.Place(hollowX, hollowY, MaterialId.Oil);
        layer.Place(waterX, waterY, MaterialId.Water);
        layer.Run(10);
        Assert.Equal(MaterialId.Water, layer.At(waterX, waterY).Material);

        // Only the hollow's chunk changes; the water's chunk has been at rest since.
        layer.Place(hollowX, hollowY, MaterialId.None);
        layer.Run(60);

        Assert.Equal(MaterialId.Water, layer.At(hollowX, hollowY).Material);
        Assert.Equal(1, layer.CountActive(MaterialId.Water));
    }

    [Fact]
    public void Fire_spreads_through_grass_and_burns_out_to_ash()
    {
        using var layer = Layers.Flat(MaterialId.Grass);
        for (var x = -1; x <= 1; x++)
        {
            layer.Place(x, 0, MaterialId.Fire);
        }

        layer.Run(900);

        Assert.Equal(0, layer.CountActive(MaterialId.Fire));
        Assert.True(layer.CountActive(MaterialId.Ash) > 3, "fire did not spread");
        Assert.Equal(Cell.Bare(MaterialId.Ash, 50), layer.At(0, 0));
    }

    [Fact]
    public void Sparks_crack_masonry_into_rubble()
    {
        using var layer = Layers.Flat(MaterialId.Masonry);

        for (var i = 0; i < 60; i++)
        {
            layer.Place(0, 0, MaterialId.Spark);
            layer.Step();
        }

        Assert.True(layer.CountActive(MaterialId.Rubble) > 0, "no masonry cracked");
        Assert.Equal(Cell.Bare(MaterialId.Rubble, 50), layer.Cells().First(c => c.Cell.Material == MaterialId.Rubble).Cell);
    }

    [Fact]
    public void Fire_on_stone_goes_out_and_leaves_stone()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(0, 0, MaterialId.Fire);

        layer.Run(MaterialCatalog.Get(MaterialId.Fire).Lifetime + 1);

        Assert.Equal(Cell.Bare(MaterialId.Stone, 50), layer.At(0, 0));
    }

    [Fact]
    public void Oil_burns_longer_and_spreads_faster_than_grass()
    {
        // Two parallel fuses on stone: oil at y = -4, grass at y = 4, each lit at its west end.
        using var layer = Layers.Flat(MaterialId.Stone);
        for (var x = -20; x < 20; x++)
        {
            layer.Place(x, -4, MaterialId.Oil);
            layer.Place(x, 4, MaterialId.Grass);
        }

        layer.Place(-21, -4, MaterialId.Fire);
        layer.Place(-21, 4, MaterialId.Fire);
        layer.Place(0, -10, MaterialId.Oil);
        layer.Place(0, 10, MaterialId.Grass);
        layer.Place(0, -10, MaterialId.Fire);
        layer.Place(0, 10, MaterialId.Fire);
        Assert.True(layer.At(0, -10).State > layer.At(0, 10).State, "a fire fed by oil should outlast one fed by grass");

        layer.Run(40);

        int Burning(int y) => layer.Cells().Count(c => c.Y == y && c.Cell.Material == MaterialId.Fire);
        Assert.True(Burning(-4) > Burning(4) + 5, $"oil fuse {Burning(-4)} vs grass fuse {Burning(4)}");
    }

    [Fact]
    public void Water_meeting_fire_makes_steam_and_puts_it_out()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(0, 0, MaterialId.Water);
        layer.Place(1, 0, MaterialId.Fire);

        layer.Step();

        Assert.Equal(MaterialId.Steam, layer.At(0, 0).Material);
        Assert.Equal(Cell.Bare(MaterialId.Stone, 50), layer.At(1, 0));
        Assert.Contains(new Reaction(MaterialId.Fire, MaterialId.Water, 0, 0), layer.Reactions);
    }

    [Fact]
    public void Steam_drifts_and_clears_after_its_lifetime()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(0, 0, MaterialId.Steam);

        layer.Run(MaterialCatalog.Get(MaterialId.Steam).Lifetime + 1);

        Assert.Equal(0, layer.CountActive(MaterialId.Steam));
        Assert.All(layer.Cells(), c => Assert.Equal(Cell.Bare(MaterialId.Stone, 50), c.Cell));
    }

    [Fact]
    public void Fire_melts_ice_into_water()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(0, 0, MaterialId.Ice);
        var reactions = new List<Reaction>();
        for (var tick = 0; tick < 20 && layer.At(0, 0).Material == MaterialId.Ice; tick++)
        {
            // Keep the flame alive until the ice gives.
            layer.Place(1, 0, MaterialId.Fire);
            layer.Step();
            reactions.AddRange(layer.Reactions);
        }

        Assert.Contains(new Reaction(MaterialId.Fire, MaterialId.Ice, 0, 0), reactions);
        Assert.Equal(MaterialId.Water, layer.At(0, 0).Material);
    }

    [Fact]
    public void A_spark_glazes_sand_into_glass_for_good()
    {
        using var layer = Layers.Flat(MaterialId.Sand);
        layer.Place(0, 0, MaterialId.Spark);

        layer.Run(MaterialCatalog.Get(MaterialId.Spark).Lifetime + 1);

        Assert.Equal(Cell.Bare(MaterialId.Glass, 50), layer.At(0, 0));
        Assert.Equal(Cell.Bare(MaterialId.Glass, 50), layer.At(1, 0));
        Assert.Equal(Cell.Bare(MaterialId.Glass, 50), layer.At(0, -1));
        Assert.Equal(5, layer.CountActive(MaterialId.Glass));
    }

    [Fact]
    public void Heat_glazes_sand_under_a_fire_into_glass()
    {
        using var layer = Layers.Flat(MaterialId.Sand);
        layer.Place(0, 0, MaterialId.Fire);

        layer.Run(MaterialCatalog.Get(MaterialId.Fire).Lifetime + 1);

        Assert.Equal(Cell.Bare(MaterialId.Glass, 50), layer.At(0, 0));
    }

    [Fact]
    public void Fire_ignites_gas()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x < 5; x++)
            {
                layer.Place(x, y, MaterialId.Gas);
            }
        }

        layer.Place(-1, 2, MaterialId.Fire);
        var reactions = new List<Reaction>();
        for (var tick = 0; tick < 30; tick++)
        {
            layer.Step();
            reactions.AddRange(layer.Reactions);
        }

        // Gas drifts, so edge Cells may slip away; most of the cloud must still catch.
        Assert.True(reactions.Count(r => r is { Active: MaterialId.Fire, Other: MaterialId.Gas }) >= 15);
        Assert.True(layer.CountActive(MaterialId.Gas) <= 5);
    }

    [Fact]
    public void Deposited_ash_catches_fire_and_burns_away_to_the_ground_below()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Deposit(0, 0, MaterialId.Ash, 9);
        layer.Place(2, 0, MaterialId.Fire);
        var reactions = new List<Reaction>();

        for (var i = 0; i < 300; i++)
        {
            layer.Step();
            reactions.AddRange(layer.Reactions);
        }

        Assert.Contains(reactions, r => r is { Active: MaterialId.Fire, Other: MaterialId.Ash });
        Assert.Equal(0, layer.CountActive(MaterialId.Ash));
        Assert.Equal(0, layer.CountActive(MaterialId.Fire));
        Assert.Equal(Cell.Bare(MaterialId.Stone, 50), layer.At(0, 0));
    }

    [Fact]
    public void Burnt_ash_ground_does_not_catch_fire_again()
    {
        using var layer = Layers.Flat(MaterialId.Ash);
        layer.Place(0, 0, MaterialId.Fire);

        layer.Step();

        Assert.Empty(layer.Reactions);
    }

    [Fact]
    public void Placing_none_clears_a_cell_to_its_ground()
    {
        using var layer = Layers.Flat(MaterialId.Grass);
        layer.Place(0, 0, MaterialId.Oil);

        layer.Place(0, 0, MaterialId.None);

        Assert.Equal(Cell.Bare(MaterialId.Grass, 50), layer.At(0, 0));
    }

    [Fact]
    public void Placing_outside_the_active_chunks_does_nothing()
    {
        using var layer = Layers.Flat(MaterialId.Grass);

        Assert.False(layer.Place(1000, 0, MaterialId.Fire));
        Assert.False(layer.TryGetCell(1000, 0, out _));
    }
}
