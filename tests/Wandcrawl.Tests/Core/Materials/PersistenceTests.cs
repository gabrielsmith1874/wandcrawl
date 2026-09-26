using Wandcrawl.Core.Materials;

namespace Wandcrawl.Tests.Core.Materials;

/// <summary>Persistence Tiers with <see cref="Layers.Small"/>: Near within 2 chunks and 600 ticks, Far within 6 chunks and 1200 ticks.</summary>
public class PersistenceTests
{
    private static readonly ChunkCoord Home = new(0, 0);

    [Fact]
    public void Default_active_chunks_cover_three_by_three_screens()
    {
        using var layer = new MaterialLayer(1);

        Assert.Equal(PersistenceTier.Active, layer.TierOf(ChunkCoord.Of(-720, -405)));
        Assert.Equal(PersistenceTier.Active, layer.TierOf(ChunkCoord.Of(719, 404)));
        Assert.Equal(PersistenceTier.Pruned, layer.TierOf(ChunkCoord.Of(720 + ChunkCoord.Size, 0)));
    }

    [Fact]
    public void A_near_chunk_is_frozen_and_resumes_exactly()
    {
        using var layer = Scarred();
        var before = layer.Cells(0, 0, ChunkCoord.Size);

        layer.SetFocus(ChunkX(2), 0);
        Assert.Equal(PersistenceTier.Near, layer.TierOf(Home));
        layer.Run(100);
        layer.SetFocus(0, 0);

        Assert.Equal(before, layer.Cells(0, 0, ChunkCoord.Size));
    }

    [Fact]
    public void A_far_chunk_is_kept_as_a_diff_and_restores_exactly()
    {
        using var layer = Scarred();
        var before = layer.Cells(0, 0, ChunkCoord.Size);

        layer.SetFocus(ChunkX(6), 0);
        Assert.Equal(PersistenceTier.Far, layer.TierOf(Home));
        layer.Run(100);
        layer.SetFocus(0, 0);

        Assert.Equal(before, layer.Cells(0, 0, ChunkCoord.Size));
    }

    [Fact]
    public void A_pruned_chunk_regenerates_fresh_and_loses_its_changes()
    {
        using var layer = Scarred();

        layer.SetFocus(ChunkX(10), 0);
        Assert.Equal(PersistenceTier.Pruned, layer.TierOf(Home));
        layer.SetFocus(0, 0);

        Assert.All(layer.Cells(0, 0, ChunkCoord.Size), c => Assert.Equal(Cell.Bare(MaterialId.Grass, 50), c.Cell));
    }

    [Fact]
    public void Left_behind_chunks_age_down_the_tiers()
    {
        using var layer = Scarred();
        layer.SetFocus(ChunkX(2), 0);

        layer.Run(Layers.Small.NearTicks + MaterialLayer.AgingInterval);
        Assert.Equal(PersistenceTier.Far, layer.TierOf(Home));

        layer.Run(Layers.Small.FarTicks - Layers.Small.NearTicks);
        Assert.Equal(PersistenceTier.Pruned, layer.TierOf(Home));
    }

    [Fact]
    public void An_aged_diff_still_restores_the_state_it_was_left_in()
    {
        using var layer = Scarred();
        var before = layer.Cells(0, 0, ChunkCoord.Size);
        layer.SetFocus(ChunkX(2), 0);

        layer.Run(Layers.Small.NearTicks + MaterialLayer.AgingInterval);
        Assert.Equal(PersistenceTier.Far, layer.TierOf(Home));
        layer.SetFocus(0, 0);

        Assert.Equal(before, layer.Cells(0, 0, ChunkCoord.Size));
    }

    [Fact]
    public void Diff_round_trip_reproduces_the_chunk()
    {
        var generated = new Cell[ChunkCoord.CellCount];
        Array.Fill(generated, Cell.Bare(MaterialId.Grass, 30));
        var current = (Cell[])generated.Clone();
        current[0] = new Cell(MaterialId.Fire, MaterialId.Grass, 30, 17);
        current[ChunkCoord.CellCount - 1] = Cell.Bare(MaterialId.Ash, 30);
        current[700] = new Cell(MaterialId.Water, MaterialId.Grass, 30, 0);

        var diff = ChunkDiff.Create(generated, current);
        var restored = (Cell[])generated.Clone();
        diff.ApplyTo(restored);

        Assert.Equal(3, diff.Count);
        Assert.Equal(current, restored);
        Assert.Equal(0, ChunkDiff.Create(generated, generated).Count);
    }

    [Fact]
    public void Tier_changes_are_part_of_the_state_hash()
    {
        using var stay = Scarred();
        using var leave = Scarred();

        leave.SetFocus(ChunkX(2), 0);
        leave.SetFocus(0, 0);

        Assert.Equal(stay.Hash(), stay.Hash());
        Assert.NotEqual(stay.Hash(), leave.Hash());
    }

    /// <summary>A grass layer with lasting marks and a live oil fire in chunk (0, 0), focused on the origin.</summary>
    private static MaterialLayer Scarred()
    {
        var layer = Layers.Flat(MaterialId.Grass);
        layer.Deposit(10, 10, MaterialId.Glass, 12);
        layer.Place(30, 30, MaterialId.Oil);
        layer.Place(30, 30, MaterialId.Fire);
        layer.Place(20, 5, MaterialId.Ice);
        layer.Run(5);
        Assert.Equal(MaterialId.Fire, layer.At(30, 30).Material);
        return layer;
    }

    /// <summary>A focus whose Active Chunks lie <paramref name="chunks"/> chunks east of chunk (0, 0).</summary>
    private static int ChunkX(int chunks) => (chunks + 1) * ChunkCoord.Size;
}
