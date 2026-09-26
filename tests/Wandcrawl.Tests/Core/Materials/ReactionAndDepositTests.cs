using Wandcrawl.Core.Materials;

namespace Wandcrawl.Tests.Core.Materials;

public class ReactionAndDepositTests
{
    [Fact]
    public void Reactions_under_the_cap_are_all_reported()
    {
        using var layer = Layers.Flat(MaterialId.Stone, Layers.Small with { ReactionCap = 1000 });
        var pairs = PlaceWaterFirePairs(layer);

        layer.Step();

        Assert.Equal(pairs.Count, layer.Reactions.Count);
        Assert.Equal(0, layer.DroppedReactions);
        Assert.Equal(pairs.Order(), layer.Reactions.Select(r => (r.X, r.Y)).Order());
    }

    [Fact]
    public void Reactions_over_the_cap_are_a_deterministic_sample()
    {
        var options = Layers.Small with { ReactionCap = 8 };
        using var first = Layers.Flat(MaterialId.Stone, options);
        using var second = Layers.Flat(MaterialId.Stone, options);
        var pairs = PlaceWaterFirePairs(first);
        PlaceWaterFirePairs(second);

        first.Step();
        second.Step();

        Assert.Equal(8, first.Reactions.Count);
        Assert.Equal(pairs.Count - 8, first.DroppedReactions);
        Assert.Equal(first.Reactions, second.Reactions);
        Assert.Equal(8, first.Reactions.Distinct().Count());
        Assert.All(first.Reactions, r => Assert.Contains((r.X, r.Y), pairs));
        Assert.All(first.Reactions, r => Assert.Equal((MaterialId.Fire, MaterialId.Water), (r.Active, r.Other)));
    }

    [Fact]
    public void Reactions_are_only_reported_for_the_tick_they_happen()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(0, 0, MaterialId.Water);
        layer.Place(1, 0, MaterialId.Fire);

        layer.Step();
        layer.Step();

        Assert.Empty(layer.Reactions);
    }

    [Fact]
    public void Deposits_fill_bare_cells_nearest_first()
    {
        using var layer = Layers.Flat(MaterialId.Grass);

        var written = layer.Deposit(0, 0, MaterialId.Ash, 5);

        Assert.Equal(5, written);
        Assert.Equal(5, layer.CountActive(MaterialId.Ash));
        foreach (var (x, y) in new[] { (0, 0), (1, 0), (-1, 0), (0, 1), (0, -1) })
        {
            Assert.Equal(new Cell(MaterialId.Ash, MaterialId.Grass, 50, 0), layer.At(x, y));
        }
    }

    [Fact]
    public void Deposits_are_capped()
    {
        using var layer = Layers.Flat(MaterialId.Grass);

        Assert.Equal(MaterialLayer.MaxDepositCells, layer.Deposit(0, 0, MaterialId.Glass, 1000));
        Assert.Equal(0, layer.Deposit(0, 0, MaterialId.Glass, -3));
        Assert.Equal(0, layer.Deposit(0, 0, MaterialId.None, 5));
    }

    [Fact]
    public void Repeated_deposits_merge_into_one_bounded_pile()
    {
        using var layer = Layers.Flat(MaterialId.Grass);

        Assert.Equal(5, layer.Deposit(0, 0, MaterialId.Ash, 5));
        Assert.Equal(5, layer.Deposit(0, 0, MaterialId.Ash, 5));
        for (var i = 0; i < 20; i++)
        {
            layer.Deposit(0, 0, MaterialId.Ash, 10);
        }

        var ash = layer.Cells().Where(c => c.Cell.Material == MaterialId.Ash).ToList();
        Assert.Equal(49, ash.Count);
        Assert.All(ash, c => Assert.True(Math.Max(Math.Abs(c.X), Math.Abs(c.Y)) <= 3));
    }

    [Fact]
    public void Deposits_pass_over_occupied_cells()
    {
        using var layer = Layers.Flat(MaterialId.Stone);
        layer.Place(0, 0, MaterialId.Water);

        layer.Deposit(0, 0, MaterialId.Ice, 1);

        Assert.Equal(MaterialId.Water, layer.At(0, 0).Material);
        Assert.Equal(1, layer.CountActive(MaterialId.Ice));
    }

    [Fact]
    public void Deposits_outside_the_active_chunks_are_not_written()
    {
        using var layer = Layers.Flat(MaterialId.Grass);

        Assert.Equal(0, layer.Deposit(1000, 1000, MaterialId.Ash, 5));
    }

    [Fact]
    public void Deposited_gas_fades_away()
    {
        using var layer = Layers.Flat(MaterialId.Grass);
        layer.Deposit(0, 0, MaterialId.Gas, 9);

        layer.Run(MaterialCatalog.Get(MaterialId.Gas).Lifetime + 1);

        Assert.Equal(0, layer.CountActive(MaterialId.Gas));
    }

    /// <summary>Water with fire just south of it, spread out so no two pairs touch. Returns the water Cells.</summary>
    private static List<(int X, int Y)> PlaceWaterFirePairs(MaterialLayer layer)
    {
        var pairs = new List<(int X, int Y)>();
        for (var y = -30; y < 28; y += 6)
        {
            for (var x = -30; x < 30; x += 3)
            {
                layer.Place(x, y, MaterialId.Water);
                layer.Place(x, y + 1, MaterialId.Fire);
                pairs.Add((x, y));
            }
        }

        return pairs;
    }
}
