using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>A flagstone yard walled in masonry from x = 40 east, with whatever <paramref name="cellAt"/> adds, and Projectiles flying over it.</summary>
internal sealed class Range : IDisposable
{
    public const int WallX = 40;
    private const int East = 1024;

    private readonly ProjectileSystem _system;

    public Range(Func<int, int, Cell?>? cellAt = null, IReadOnlyList<(int X, int Y)>? braziers = null)
    {
        Layer = Layers.Create((x, y) => x >= WallX ? Cell.Bare(MaterialId.Masonry, 90) : cellAt?.Invoke(x, y) ?? Cell.Bare(MaterialId.Flagstone, 50));
        Run = new Run(1, Content.Base);
        Run.Register<Position>();
        Run.Register<Projectile>();
        Run.Register<Dummy>();
        Run.Register<Breakable>();
        Run.Register<Coin>();
        _system = new ProjectileSystem(Layer, braziers);
        Run.Add(_system);
    }

    public MaterialLayer Layer { get; }

    public Run Run { get; }

    public World World => Run.World;

    public List<Impact> Impacts { get; } = [];

    public List<(PropKind Look, int X, int Y)> Broken { get; } = [];

    public static SpellId Spell(string name) => Content.Base.Spells.HandleOf(NamespacedId.Of(name));

    public static CastProjectile Shot(string name, IReadOnlyList<CastProjectile>? payload = null) =>
        new(Spell(name), Content.Base.Spells[Spell(name)].Projectile, 0, payload);

    public Entity Launch(CastProjectile shot, int x = 0, int y = 0, int angle = East) =>
        ProjectileSystem.Launch(World, Position.FromCells(x, y), angle, shot);

    /// <summary>Casts <paramref name="shot"/> as the Wizard's Wand does: from a Wizard standing at Cell (0, 0), leaving from the orb <paramref name="reach"/> Cells east.</summary>
    public Entity Cast(CastProjectile shot, int reach) =>
        _system.Cast(World, Position.FromCells(0, 0), Position.FromCells(reach, 0), East, shot);

    public Entity Dummy(int x, int y) => World.Create(Position.FromCells(x, y), default(Dummy));

    public Entity Breakable(int x, int y, MaterialId spill = MaterialId.None, int gold = 0) => World.Create(Position.FromCells(x, y), new Breakable(PropKind.Urn, spill) { Gold = gold });

    public void Step(int ticks = 1)
    {
        for (var i = 0; i < ticks; i++)
        {
            Run.Step(i, default);
            Layer.Step();
            Impacts.AddRange(_system.Impacts);
            Broken.AddRange(_system.Broken);
        }
    }

    public List<(Position At, Projectile Projectile)> Flying()
    {
        var all = new List<(Position, Projectile)>();
        World.Query(new QueryDescription().WithAll<Projectile, Position>(), (ref Position at, ref Projectile p) => all.Add((at, p)));
        return all;
    }

    public void Dispose()
    {
        Run.Dispose();
        Layer.Dispose();
    }
}

public class ProjectileTests
{
    // A chasm across the way east of the launch point.
    internal static Cell? Chasm(int x, int y) => x is >= 10 and < 20 ? Cell.Bare(MaterialId.Stone, 0) : null;

    [Fact]
    public void A_projectile_flies_along_its_angle_at_its_speed()
    {
        using var range = new Range();
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot);
        range.Launch(shot, y: 10, angle: 2048);

        range.Step();

        var flying = range.Flying().Select(f => f.At).ToList();
        Assert.Contains(new Position(shot.Stats.Speed, 0), flying);
        Assert.Contains(new Position(0, (10 * Position.SubCells) + shot.Stats.Speed), flying);
    }

    [Fact]
    public void A_wall_stops_a_projectile_before_it_enters_the_wall()
    {
        using var range = new Range();
        range.Launch(Range.Shot(BaseSpells.SparkBolt));
        var farthest = 0;

        for (var i = 0; i < 30 && range.Flying().Count > 0; i++)
        {
            range.Step();
            farthest = Math.Max(farthest, range.Flying().Select(f => f.At.CellX).DefaultIfEmpty(0).Max());
        }

        Assert.Empty(range.Flying());
        Assert.True(farthest < Range.WallX);
        Assert.Equal([new Impact(ImpactKind.Wall, Range.Spell(BaseSpells.SparkBolt), Range.WallX - 1, 0)], range.Impacts);
    }

    [Fact]
    public void A_projectile_flies_over_a_chasm_without_bouncing_and_hits_what_stands_beyond()
    {
        using var range = new Range(Chasm);
        var dummy = range.Dummy(30, 0);
        var bolt = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(bolt with { Stats = bolt.Stats with { Bounces = 1 } });

        range.Step(20);

        Assert.True(range.World.Get<Dummy>(dummy).Taken > 0);
        Assert.DoesNotContain(range.Impacts, i => i.Kind is ImpactKind.Wall or ImpactKind.Bounce);
    }

    [Fact]
    public void A_fire_trail_over_a_chasm_lays_nothing_in_it()
    {
        using var range = new Range(Chasm);
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } });

        range.Step(10);

        var cells = range.Layer.Cells();
        Assert.Contains(cells, c => c.Cell.Material == MaterialId.Fire && c.X > 20);
        Assert.All(cells.Where(c => Chasm(c.X, c.Y) is not null), c => Assert.Equal(MaterialId.Stone, c.Cell.Material));
    }

    [Fact]
    public void A_bouncing_burst_bounces_off_walls_until_its_bounces_run_out()
    {
        using var range = new Range();
        var burst = Range.Shot(BaseSpells.BouncingBurst) with { Stats = Range.Shot(BaseSpells.BouncingBurst).Stats with { Bounces = 1, Lifetime = 1000 } };
        range.Launch(burst, x: 30);

        range.Step(10);

        var (at, p) = Assert.Single(range.Flying());
        Assert.True(p.Vx < 0);
        Assert.Equal(0, p.Stats.Bounces);
        Assert.True(at.CellX < Range.WallX);
        Assert.Contains(range.Impacts, i => i.Kind == ImpactKind.Bounce);
    }

    [Fact]
    public void A_bounce_is_not_a_hit_and_releases_no_payload()
    {
        using var range = new Range();
        var burst = Range.Shot(BaseSpells.BouncingBurst, [Range.Shot(BaseSpells.SparkBolt)]);
        range.Launch(burst with { Stats = burst.Stats with { Bounces = 1, Lifetime = 1000 } }, x: 30);

        range.Step(10);

        Assert.Equal(Range.Spell(BaseSpells.BouncingBurst), Assert.Single(range.Flying()).Projectile.Spell);
        Assert.False(Assert.Single(range.Impacts, i => i.Kind == ImpactKind.Bounce).Released);
    }

    [Fact]
    public void A_projectile_runs_out_after_its_lifetime_without_a_hit()
    {
        using var range = new Range();
        var shot = Range.Shot(BaseSpells.SparkBolt, [Range.Shot(BaseSpells.SparkBolt)]);
        range.Launch(shot with { Stats = shot.Stats with { Lifetime = 3 } }, x: -60);

        range.Step(4);

        Assert.Empty(range.Flying());
        Assert.Empty(range.Impacts);
    }

    [Fact]
    public void A_projectile_hits_a_training_dummy_for_its_damage_and_its_impact_says_so()
    {
        using var range = new Range();
        var dummy = range.Dummy(20, 2);
        range.Launch(Range.Shot(BaseSpells.SparkBolt) with { Stats = Range.Shot(BaseSpells.SparkBolt).Stats with { Damage = 13 } });

        range.Step(10);

        Assert.Empty(range.Flying());
        var d = range.World.Get<Dummy>(dummy);
        Assert.Equal(13, d.Taken);
        Assert.Equal(13, d.Shown);
        var impact = Assert.Single(range.Impacts);
        Assert.Equal((ImpactKind.Dummy, 13), (impact.Kind, impact.Damage));
    }

    [Fact]
    public void Hits_while_the_damage_still_shows_add_up_and_the_count_fades()
    {
        using var range = new Range();
        var dummy = range.Dummy(20, 0);
        range.Launch(Range.Shot(BaseSpells.SparkBolt));
        range.Launch(Range.Shot(BaseSpells.SparkBolt), x: -4);

        range.Step(10);
        Assert.Equal(18, range.World.Get<Dummy>(dummy).Shown);

        range.Step(Dummy.ShowTicks);
        Assert.Equal(0, range.World.Get<Dummy>(dummy).ShownTicks);
        Assert.Equal(18, range.World.Get<Dummy>(dummy).Taken);
    }

    [Fact]
    public void A_projectile_carrying_a_payload_releases_it_where_it_hits_the_way_it_was_flying()
    {
        using var range = new Range();
        var payload = new[] { Range.Shot(BaseSpells.BouncingBurst), Range.Shot(BaseSpells.BouncingBurst) with { Offset = 1024 } };
        range.Launch(Range.Shot(BaseSpells.SparkBolt, payload), x: 10, angle: 2048 - 1024);

        range.Step(12);

        Assert.Equal((ImpactKind.Wall, true), (range.Impacts[0].Kind, range.Impacts[0].Released));
        var released = range.Flying();
        Assert.Equal(2, released.Count);
        Assert.All(released, r => Assert.Equal(Range.Spell(BaseSpells.BouncingBurst), r.Projectile.Spell));

        // One flies on east into the wall and bounces back west; the other was turned a quarter, south.
        Assert.Contains(released, r => r.Projectile.Vy > 0 && r.Projectile.Vx == 0);
    }

    [Fact]
    public void A_payload_released_on_a_dummy_flies_on_through_it_and_hits_the_next()
    {
        using var range = new Range();
        var first = range.Dummy(14, 0);
        var second = range.Dummy(30, 0);
        range.Launch(Range.Shot(BaseSpells.SparkBolt, [Range.Shot(BaseSpells.SparkBolt)]));

        range.Step(12);

        Assert.Equal(9, range.World.Get<Dummy>(first).Taken);
        Assert.Equal(9, range.World.Get<Dummy>(second).Taken);
        Assert.Equal([(ImpactKind.Dummy, true), (ImpactKind.Dummy, false)], range.Impacts.Select(i => (i.Kind, i.Released)));
    }

    [Fact]
    public void A_payload_that_bounces_back_can_hit_the_dummy_it_was_released_on()
    {
        using var range = new Range();
        var dummy = range.Dummy(30, 0);
        range.Launch(Range.Shot(BaseSpells.SparkBolt, [Range.Shot(BaseSpells.BouncingBurst)]));

        range.Step(20);

        Assert.Equal(18, range.World.Get<Dummy>(dummy).Taken);
        Assert.Equal([ImpactKind.Dummy, ImpactKind.Bounce, ImpactKind.Dummy], range.Impacts.Select(i => i.Kind));
    }

    [Fact]
    public void A_projectile_carrying_an_empty_payload_releases_nothing()
    {
        using var range = new Range();
        range.Launch(Range.Shot(BaseSpells.SparkBolt, []), x: 10);

        range.Step(12);

        Assert.Empty(range.Flying());
        Assert.False(Assert.Single(range.Impacts).Released);
    }

    [Fact]
    public void A_fire_trail_sets_the_cells_it_passes_alight()
    {
        using var range = new Range();
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, x: -60);

        range.Step(3);

        var burning = range.Layer.Cells().Where(c => c.Cell.Material == MaterialId.Fire).ToList();
        Assert.NotEmpty(burning);
        Assert.All(burning, c => Assert.Equal(0, c.Y));
        Assert.All(burning, c => Assert.InRange(c.X, -59, -60 + (3 * shot.Stats.Speed / Position.SubCells)));
    }

    [Fact]
    public void Water_puts_a_fire_trail_out_and_is_not_set_alight()
    {
        using var range = new Range((x, _) => x is >= -40 and < -30 ? new Cell(MaterialId.Water, MaterialId.Sand, 45, 0) : null);
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, x: -60);

        range.Step(8);

        var (_, p) = Assert.Single(range.Flying());
        Assert.Equal(MaterialId.None, p.Stats.Trail);
        Assert.Contains(range.Impacts, i => i.Kind == ImpactKind.Quench && i.X == -40);
        Assert.DoesNotContain(range.Layer.Cells(), c => c.Cell.Material == MaterialId.Fire && c.X >= -40);
    }

    [Fact]
    public void Fire_lights_a_projectile_that_flies_through_it()
    {
        using var range = new Range((x, _) => x is >= -20 and < -16 ? new Cell(MaterialId.Fire, MaterialId.Flagstone, 50, 24) : null);
        range.Launch(Range.Shot(BaseSpells.SparkBolt), x: -30);

        range.Step(6);

        var (_, p) = Assert.Single(range.Flying());
        Assert.Equal(MaterialId.Fire, p.Stats.Trail);
        Assert.Equal(new Impact(ImpactKind.Kindle, Range.Spell(BaseSpells.SparkBolt), -20, 0), Assert.Single(range.Impacts));
        Assert.Contains(range.Layer.Cells(), c => c.Cell.Material == MaterialId.Fire && c.X > -10);
        Assert.DoesNotContain(range.Layer.Cells(), c => c.Cell.Material == MaterialId.Fire && c.X < -20);
    }

    [Fact]
    public void A_brazier_lights_a_projectile_that_flies_through_its_flame()
    {
        using var range = new Range(braziers: [(-20, 1)]);
        range.Launch(Range.Shot(BaseSpells.SparkBolt), x: -30);

        range.Step(6);

        Assert.Equal(MaterialId.Fire, Assert.Single(range.Flying()).Projectile.Stats.Trail);
        Assert.Equal(new Impact(ImpactKind.Kindle, Range.Spell(BaseSpells.SparkBolt), -20 - ProjectileSystem.FlameReach, 0), Assert.Single(range.Impacts));
        Assert.Contains(range.Layer.Cells(), c => c.Cell.Material == MaterialId.Fire && c.X > -10);
    }

    [Fact]
    public void A_projectile_passing_clear_of_a_brazier_is_not_lit()
    {
        using var range = new Range(braziers: [(-20, ProjectileSystem.FlameReach + 1)]);
        range.Launch(Range.Shot(BaseSpells.SparkBolt), x: -30);

        range.Step(6);

        Assert.Equal(MaterialId.None, Assert.Single(range.Flying()).Projectile.Stats.Trail);
        Assert.Empty(range.Impacts);
    }

    [Fact]
    public void A_cast_is_not_lit_by_a_brazier_between_the_wizard_and_the_orb()
    {
        using var range = new Range(braziers: [(7, 0)]);
        range.Cast(Range.Shot(BaseSpells.SparkBolt), reach: 15);

        range.Step();

        Assert.Equal(MaterialId.None, Assert.Single(range.Flying()).Projectile.Stats.Trail);
    }

    [Fact]
    public void A_burning_projectile_flying_through_fire_is_not_lit_again()
    {
        using var range = new Range((x, _) => x is >= -20 and < -16 ? new Cell(MaterialId.Fire, MaterialId.Flagstone, 50, 24) : null);
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, x: -30);

        range.Step(6);

        Assert.DoesNotContain(range.Impacts, i => i.Kind == ImpactKind.Kindle);
    }

    [Fact]
    public void Fire_relights_a_trail_water_put_out()
    {
        using var range = new Range((x, _) => x switch
        {
            >= -40 and < -36 => new Cell(MaterialId.Water, MaterialId.Sand, 45, 0),
            >= -20 and < -16 => new Cell(MaterialId.Fire, MaterialId.Flagstone, 50, 24),
            _ => null,
        });
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, x: -50);

        range.Step(12);

        Assert.Equal(MaterialId.Fire, Assert.Single(range.Flying()).Projectile.Stats.Trail);
        Assert.Equal([ImpactKind.Quench, ImpactKind.Kindle], range.Impacts.Select(i => i.Kind));
    }

    [Fact]
    public void A_cast_is_not_lit_by_fire_between_the_wizard_and_the_orb()
    {
        using var range = new Range((x, _) => x is >= 5 and < 9 ? new Cell(MaterialId.Fire, MaterialId.Flagstone, 50, 24) : null);
        range.Cast(Range.Shot(BaseSpells.SparkBolt), reach: 15);

        range.Step();

        Assert.Equal(MaterialId.None, Assert.Single(range.Flying()).Projectile.Stats.Trail);
    }

    [Fact]
    public void A_projectile_launched_inside_a_wall_hits_it_at_once()
    {
        using var range = new Range();
        range.Launch(Range.Shot(BaseSpells.SparkBolt), x: Range.WallX + 2, angle: 3072);

        range.Step();

        Assert.Empty(range.Flying());
        Assert.Equal(ImpactKind.Wall, Assert.Single(range.Impacts).Kind);
    }

    [Fact]
    public void A_cast_leaves_from_the_orb_and_flies_on_from_it()
    {
        using var range = new Range();
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Cast(shot, reach: 15);

        range.Step();

        Assert.Equal(new Position((15 * Position.SubCells) + shot.Stats.Speed, 0), Assert.Single(range.Flying()).At);
    }

    [Fact]
    public void A_cast_hits_what_stands_between_the_wizard_and_the_orb()
    {
        using var range = new Range();
        var dummy = range.Dummy(6, 0);
        range.Cast(Range.Shot(BaseSpells.SparkBolt), reach: 15);

        range.Step();

        Assert.Empty(range.Flying());
        Assert.Equal(Range.Shot(BaseSpells.SparkBolt).Stats.Damage, range.World.Get<Dummy>(dummy).Taken);
    }

    [Fact]
    public void A_cast_never_leaves_through_a_wall_between_the_wizard_and_the_orb()
    {
        using var range = new Range((x, _) => x is >= 5 and < 15 ? Cell.Bare(MaterialId.Masonry, 90) : null);
        range.Cast(Range.Shot(BaseSpells.SparkBolt), reach: 18);

        range.Step();

        Assert.Empty(range.Flying());
        Assert.Equal([new Impact(ImpactKind.Wall, Range.Spell(BaseSpells.SparkBolt), 4, 0)], range.Impacts);
    }

    [Fact]
    public void A_burning_cast_leaves_no_fire_between_the_wizard_and_the_orb()
    {
        using var range = new Range();
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Cast(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, reach: 15);

        range.Step(2);

        var burning = range.Layer.Cells().Where(c => c.Cell.Material == MaterialId.Fire).ToList();
        Assert.NotEmpty(burning);
        Assert.All(burning, c => Assert.True(c.X > 15, $"Fire at {c.X} short of the orb."));
    }

    [Fact]
    public void A_fire_trail_passes_over_ice_and_leaves_it()
    {
        using var range = new Range((x, _) => x is >= -40 and < -30 ? new Cell(MaterialId.Ice, MaterialId.Flagstone, 50, 0) : null);
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, x: -60);

        range.Step(10);

        Assert.All(Enumerable.Range(-40, 10), x => Assert.NotEqual(MaterialId.Fire, range.Layer.At(x, 0).Material));
        Assert.Contains(range.Layer.Cells(), c => c.Cell.Material == MaterialId.Fire && c.X > -30);
    }

    [Fact]
    public void A_fire_trail_lights_oil()
    {
        using var range = new Range((x, y) => x is >= -20 and < 0 && Math.Abs(y) < 6 ? new Cell(MaterialId.Oil, MaterialId.Flagstone, 48, 0) : null);
        var shot = Range.Shot(BaseSpells.SparkBolt);
        range.Launch(shot with { Stats = shot.Stats with { Trail = MaterialId.Fire } }, x: -30);

        range.Step(60);

        Assert.True(range.Layer.Cells().Count(c => c.Cell.Material == MaterialId.Fire && Math.Abs(c.Y) >= 2) > 10);
    }
}
