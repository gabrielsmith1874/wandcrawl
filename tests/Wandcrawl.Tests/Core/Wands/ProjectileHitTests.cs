using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>What a Projectile does where it hits, by its stats: Chains, Pierces, Forks, Blast, Area, igniting and Homing.</summary>
public class ProjectileHitTests
{
    private static CastProjectile Bolt(Func<ProjectileStats, ProjectileStats> change)
    {
        var shot = Range.Shot(BaseSpells.SparkBolt);
        return shot with { Stats = change(shot.Stats) };
    }

    /// <summary>What a Spark Bolt deals, so a dummy's damage taken counts its hits.</summary>
    private static readonly int Hit = Range.Shot(BaseSpells.SparkBolt).Stats.Damage;

    private static int Taken(Range range, Arch.Core.Entity dummy) => range.World.Get<Dummy>(dummy).Taken;

    [Fact]
    public void Its_first_hit_arcs_on_to_the_nearest_bodies_not_yet_struck_as_many_as_its_chains()
    {
        using var range = new Range();
        var (first, near, next, far) = (range.Dummy(20, 0), range.Dummy(20, 20), range.Dummy(20, 40), range.Dummy(20, -60));
        range.Launch(Bolt(s => s with { Chains = 3 }));

        range.Step(10);

        Assert.Equal((Hit, Hit, Hit, 0), (Taken(range, first), Taken(range, near), Taken(range, next), Taken(range, far)));
        var arcs = range.Impacts.Where(i => i.Kind == ImpactKind.Arc).Select(i => (i.FromX, i.FromY, i.X, i.Y));
        Assert.Equal([(20, 0, 20, 20), (20, 20, 20, 40)], arcs);
        Assert.Empty(range.Flying());
    }

    [Fact]
    public void An_arc_never_leaps_through_a_wall()
    {
        using var range = new Range((x, y) => y == 10 ? Cell.Bare(MaterialId.Masonry, 90) : null);
        var (first, behind) = (range.Dummy(20, 0), range.Dummy(20, 20));
        range.Launch(Bolt(s => s with { Chains = 1 }));

        range.Step(10);

        Assert.Equal((Hit, 0), (Taken(range, first), Taken(range, behind)));
        Assert.DoesNotContain(range.Impacts, i => i.Kind == ImpactKind.Arc);
    }

    [Fact]
    public void A_piercing_projectile_hurts_each_body_once_and_flies_on_until_one_stops_it()
    {
        using var range = new Range();
        var (a, b, c) = (range.Dummy(12, 0), range.Dummy(24, 0), range.Dummy(36, 0));
        range.Launch(Bolt(s => s with { Pierces = 1, Lifetime = 100 }));

        range.Step(20);

        Assert.Equal((Hit, Hit, 0), (Taken(range, a), Taken(range, b), Taken(range, c)));
        Assert.Empty(range.Flying());
    }

    [Fact]
    public void A_piercing_projectile_never_meets_a_body_it_pierced_again_though_their_reaches_overlap()
    {
        using var range = new Range();
        var (a, b, c) = (range.Dummy(12, 0), range.Dummy(18, 0), range.Dummy(32, 0));
        range.Launch(Bolt(s => s with { Pierces = 2, Lifetime = 100 }));

        range.Step(20);

        Assert.Equal((Hit, Hit, Hit), (Taken(range, a), Taken(range, b), Taken(range, c)));
    }

    [Fact]
    public void A_blast_reaches_no_farther_than_the_most_however_grown()
    {
        using var range = new Range();
        range.Launch(Bolt(s => s with { Blast = 20, Area = 75 }), x: 30);

        range.Step(6);

        Assert.Equal(ProjectileSystem.MostBlast, Assert.Single(range.Impacts, i => i.Kind == ImpactKind.Blast).Radius);
    }

    [Fact]
    public void A_forking_projectile_splits_where_a_body_stops_it_and_its_forks_spare_that_body()
    {
        using var range = new Range();
        var dummy = range.Dummy(20, 0);
        range.Launch(Bolt(s => s with { Forks = 3, Lifetime = 100 }));

        range.Step(6);

        var forks = range.Flying();
        Assert.Equal(3, forks.Count);
        Assert.All(forks, f => Assert.Equal((0, dummy), (f.Projectile.Stats.Forks, f.Projectile.Passing)));
        Assert.Equal(1, forks.Count(f => f.Projectile.Vy < 0));
        Assert.Equal(1, forks.Count(f => f.Projectile.Vy > 0));
        Assert.Equal(Hit, Taken(range, dummy));
    }

    [Fact]
    public void A_blast_hurts_every_other_body_within_its_radius()
    {
        using var range = new Range();
        var (hit, near, far) = (range.Dummy(20, 0), range.Dummy(20, 8), range.Dummy(20, -16));
        range.Launch(Bolt(s => s with { Blast = 10 }));

        range.Step(10);

        Assert.Equal((Hit, Hit, 0), (Taken(range, hit), Taken(range, near), Taken(range, far)));
        Assert.Equal(10, Assert.Single(range.Impacts, i => i.Kind == ImpactKind.Blast).Radius);
    }

    [Fact]
    public void Area_grows_the_blast_and_how_near_a_projectile_must_pass_a_body()
    {
        using var plain = new Range();
        using var grown = new Range();
        var (missed, struck) = (plain.Dummy(20, 6), grown.Dummy(20, 6));
        plain.Launch(Bolt(s => s with { Blast = 10 }));
        grown.Launch(Bolt(s => s with { Blast = 10, Area = 50 }));

        plain.Step(12);
        grown.Step(12);

        // The plain bolt misses and blasts on the wall, too far off; the grown one hits.
        Assert.Equal((0, Hit), (Taken(plain, missed), Taken(grown, struck)));
        Assert.Equal(15, Assert.Single(grown.Impacts, i => i.Kind == ImpactKind.Blast).Radius);
    }

    [Fact]
    public void An_igniting_blast_sets_the_cells_within_it_alight_and_never_a_wall()
    {
        using var range = new Range();
        range.Launch(Bolt(s => s with { Blast = 6, Ignites = true }), x: 30);

        for (var i = 0; i < 10 && !range.Impacts.Any(i => i.Kind == ImpactKind.Blast); i++)
        {
            range.Step();
        }

        var blast = Assert.Single(range.Impacts, i => i.Kind == ImpactKind.Blast);
        var burning = range.Layer.Cells().Where(c => c.Cell.Material == MaterialId.Fire).ToList();
        Assert.True(burning.Count > 60, $"{burning.Count} Cells alight");
        Assert.All(burning, c => Assert.True(c.X < Range.WallX && ((c.X - blast.X) * (c.X - blast.X)) + ((c.Y - blast.Y) * (c.Y - blast.Y)) <= 36));
    }

    [Fact]
    public void An_igniting_blast_sets_no_chasm_alight()
    {
        using var range = new Range(ProjectileTests.Chasm);
        range.Dummy(26, 0);
        range.Launch(Bolt(s => s with { Blast = 6, Ignites = true }));

        range.Step(10);

        Assert.True(Assert.Single(range.Impacts, i => i.Kind == ImpactKind.Blast).X >= 20);
        var cells = range.Layer.Cells();
        Assert.Contains(cells, c => c.Cell.Material == MaterialId.Fire);
        Assert.All(cells.Where(c => ProjectileTests.Chasm(c.X, c.Y) is not null), c => Assert.Equal(MaterialId.Stone, c.Cell.Material));
    }

    [Fact]
    public void An_igniting_blast_leaves_water_and_ice_as_they_were()
    {
        using var range = new Range((x, y) => y > 1 ? Cell.Bare(MaterialId.Water, 50) : y < -1 ? Cell.Bare(MaterialId.Ice, 50) : null);
        range.Launch(Bolt(s => s with { Blast = 6, Ignites = true }), x: 30);

        for (var i = 0; i < 10 && !range.Impacts.Any(i => i.Kind == ImpactKind.Blast); i++)
        {
            range.Step();
        }

        // Fire beside water may boil it by the Reactions; the Blast itself sets no water or ice alight.
        Assert.Single(range.Impacts, i => i.Kind == ImpactKind.Blast);
        var cells = range.Layer.Cells();
        Assert.DoesNotContain(cells, c => (c.Y > 1 || c.Y < -1) && c.Cell.Material == MaterialId.Fire);
        Assert.Contains(cells, c => c.Cell.Material == MaterialId.Fire);
    }

    [Fact]
    public void A_projectile_with_fewer_than_two_forks_does_not_split()
    {
        using var range = new Range();
        range.Dummy(20, 0);
        range.Launch(Bolt(s => s with { Forks = 1, Lifetime = 100 }));

        range.Step(6);

        Assert.Empty(range.Flying());
    }

    [Fact]
    public void A_homing_projectile_turns_toward_the_nearest_body_keeping_its_speed()
    {
        using var range = new Range();
        range.Dummy(30, -30);
        range.Launch(Bolt(s => s with { Homing = 100 }));
        var speed = Range.Shot(BaseSpells.SparkBolt).Stats.Speed;

        range.Step(3);

        var p = Assert.Single(range.Flying()).Projectile;
        Assert.True(p.Vy < 0, $"heading ({p.Vx}, {p.Vy})");
        Assert.InRange((p.Vx * (long)p.Vx) + (p.Vy * (long)p.Vy), (speed - 2L) * (speed - 2), (speed + 2L) * (speed + 2));
    }

    [Fact]
    public void Without_homing_a_projectile_flies_straight_past_a_body()
    {
        using var range = new Range();
        range.Dummy(30, -30);
        range.Launch(Range.Shot(BaseSpells.SparkBolt));

        range.Step(3);

        Assert.Equal(0, Assert.Single(range.Flying()).Projectile.Vy);
    }
}
