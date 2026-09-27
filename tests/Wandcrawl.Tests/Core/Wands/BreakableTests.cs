using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>Breakables: what breaks them, what passes them by, and what a broken one leaves.</summary>
public class BreakableTests
{
    private static CastProjectile Bolt(Func<ProjectileStats, ProjectileStats> change)
    {
        var shot = Range.Shot(BaseSpells.SparkBolt);
        return shot with { Stats = change(shot.Stats) };
    }

    [Fact]
    public void A_projectile_breaks_a_breakable_in_its_way_and_flies_on_to_the_body_behind()
    {
        using var range = new Range();
        var (urn, dummy) = (range.Breakable(12, 0), range.Dummy(30, 0));
        range.Launch(Bolt(s => s));

        range.Step(20);

        Assert.False(range.World.IsAlive(urn));
        Assert.Equal([(PropKind.Urn, 12, 0)], range.Broken);
        Assert.Equal(3, range.World.Get<Dummy>(dummy).Taken);
        Assert.DoesNotContain(range.Impacts, i => i.X is > 8 and < 16 && i.Kind != ImpactKind.Dummy);
    }

    [Fact]
    public void A_breakable_off_the_way_of_every_projectile_stands()
    {
        using var range = new Range();
        var urn = range.Breakable(12, 12);
        range.Launch(Bolt(s => s));

        range.Step(20);

        Assert.True(range.World.IsAlive(urn));
        Assert.Empty(range.Broken);
    }

    [Fact]
    public void A_blast_breaks_every_breakable_within_its_radius()
    {
        using var range = new Range();
        range.Dummy(20, 0);
        var (near, far) = (range.Breakable(20, 8), range.Breakable(20, 40));
        range.Launch(Bolt(s => s with { Blast = 12 }));

        range.Step(10);

        Assert.False(range.World.IsAlive(near));
        Assert.True(range.World.IsAlive(far));
    }

    [Fact]
    public void A_chain_leaps_past_a_breakable_to_the_next_body()
    {
        using var range = new Range();
        var (first, next) = (range.Dummy(20, 0), range.Dummy(20, 30));
        var urn = range.Breakable(20, 12);
        range.Launch(Bolt(s => s with { Chains = 1 }));

        range.Step(10);

        Assert.Equal((3, 3), (range.World.Get<Dummy>(first).Taken, range.World.Get<Dummy>(next).Taken));
        Assert.True(range.World.IsAlive(urn));
    }

    [Fact]
    public void A_homing_projectile_never_turns_toward_a_breakable()
    {
        using var range = new Range();
        range.Breakable(20, 20);
        range.Launch(Bolt(s => s with { Homing = 200, Lifetime = 100 }));

        range.Step(4);

        var (_, flying) = Assert.Single(range.Flying());
        Assert.Equal(0, flying.Vy);
    }

    [Fact]
    public void A_broken_breakable_spills_its_material_where_it_stood()
    {
        using var range = new Range();
        range.Breakable(12, 0, MaterialId.Oil);
        range.Launch(Bolt(s => s));

        range.Step(10);

        Assert.True(range.Layer.TryGetCell(12, 0, out var cell));
        Assert.Equal(MaterialId.Oil, cell.Material);
        Assert.Equal(Breakable.SpillCells, range.Layer.CountActive(MaterialId.Oil));
    }
}
