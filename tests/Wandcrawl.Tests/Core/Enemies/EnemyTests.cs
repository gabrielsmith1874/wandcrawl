using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Enemies;

/// <summary>A flagstone yard walled in masonry from x = 60 east, the Wizard standing at the origin, and enemies fighting it there.</summary>
internal sealed class Arena : IDisposable
{
    public const int WallX = 60;

    public Arena(Func<int, int, Cell?>? cellAt = null, IReadOnlyList<(int X, int Y)>? braziers = null)
    {
        Layer = Layers.Create((x, y) => x >= WallX ? Cell.Bare(MaterialId.Masonry, 90) : cellAt?.Invoke(x, y) ?? Cell.Bare(MaterialId.Flagstone, 50));
        Run = new Run(1, Content.Base);
        Run.Register<Position>();
        Run.Register<Wizard>();
        Run.Register<Health>();
        Run.Register<Enemy>();
        Run.Register<Shot>();
        Run.Register<Lob>();
        Run.Register<Projectile>();
        TheWizard = World.Create(Position.FromCells(0, 0), default(Wizard), new Health(10, 10));
        Run.Add(new WizardSystem(TheWizard, Layer));
        Projectiles = new ProjectileSystem(Layer, braziers);
        Run.Add(Projectiles);
        Enemies = new EnemySystem(TheWizard, Layer, Run.Stream("enemies.brains"));
        Run.Add(Enemies);
        Shots = new ShotSystem(TheWizard, Layer);
        Bodies = new HealthSystem(TheWizard, Layer, braziers);
        Run.Add(Shots);
        Run.Add(new LobSystem(TheWizard, Layer));
        Run.Add(Bodies);
    }

    public MaterialLayer Layer { get; }

    public Run Run { get; }

    public World World => Run.World;

    public Entity TheWizard { get; }

    public EnemySystem Enemies { get; }

    public ShotSystem Shots { get; }

    public ProjectileSystem Projectiles { get; }

    public HealthSystem Bodies { get; }

    public ref Health WizardHealth => ref World.Get<Health>(TheWizard);

    public static EnemyKindId Kind(string key) => Content.Base.Enemies.HandleOf(NamespacedId.Of(key));

    /// <summary>An enemy of <paramref name="key"/> past its spawn Telegraph, or still spawning.</summary>
    public Entity Spawn(string key, int x, int y, bool spawning = false)
    {
        var kind = Content.Base.Enemies[Kind(key)];
        var enemy = new Enemy(Kind(key), 0) { Phase = spawning ? Enemy.Spawning : EnemyBrain.Start, Timer = spawning ? 60 : 0, Cooldown = 20 };
        return World.Create(Position.FromCells(x, y), new Health(kind.Health, kind.Health), enemy);
    }

    public void Step(int ticks = 1, TickInput input = default)
    {
        for (var i = 0; i < ticks; i++)
        {
            Run.Step(Run.Tick + 1, input);
            Layer.Step();
        }
    }

    public void Dispose()
    {
        Run.Dispose();
        Layer.Dispose();
    }
}

public class EnemyTests
{
    [Fact]
    public void Every_base_enemy_kind_is_drawn_with_a_named_enemy_sprite() =>
        Assert.All(Content.Base.Enemies.All, kind => Assert.Contains(kind.Sprite, SpriteNames.Enemies));

    [Fact]
    public void A_hit_lands_once_until_grace_runs_out_and_health_never_falls_below_zero()
    {
        var health = new Health(3, 10);

        Assert.True(health.Hurt(2, 5, 100, 0));
        Assert.False(health.Hurt(2, 5));
        health.Grace = 0;
        Assert.True(health.Hurt(5, 5));

        Assert.Equal((0, true, 100), (health.Points, health.Dead, health.KnockX));
        Assert.False(health.Hurt(1, 0));
    }

    [Fact]
    public void A_chaser_walks_to_the_wizard_and_its_touch_hurts_once_per_grace_and_knocks_it_away()
    {
        using var arena = new Arena();
        arena.Spawn(EnemyKind.Chaser, 40, 0);
        var ticks = 0;
        while (arena.WizardHealth.Points == 10)
        {
            Assert.True(++ticks < 300, "The chaser never reached the Wizard.");
            arena.Step();
        }

        Assert.Equal(9, arena.WizardHealth.Points);
        Assert.True(arena.WizardHealth.KnockX < 0, "The touch knocks the Wizard away from the chaser.");
        arena.Step(EnemySystem.WizardGrace - 2);
        Assert.Equal(9, arena.WizardHealth.Points);
    }

    [Fact]
    public void A_projectile_hurts_and_knocks_an_enemy_but_flies_past_one_still_spawning()
    {
        using var arena = new Arena();
        var spawning = arena.Spawn(EnemyKind.Chaser, 20, -30, spawning: true);
        var standing = arena.Spawn(EnemyKind.Chaser, 40, 30);
        var bolt = Content.Base.Spells[Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt))];
        var shot = new CastProjectile(Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt)), bolt.Projectile, 0, null);
        ProjectileSystem.Launch(arena.World, Position.FromCells(0, -30), 1024, shot);
        ProjectileSystem.Launch(arena.World, Position.FromCells(0, 30), 1024, shot);

        for (var i = 0; i < 20 && arena.World.Get<Health>(standing).Points == 18; i++)
        {
            arena.Step();
        }

        var hit = arena.World.Get<Health>(standing);
        Assert.Equal(18 - bolt.Projectile.Damage, hit.Points);
        Assert.True(hit.KnockX > 0 && hit.Flash > 0, "The bolt knocks the chaser along its way, and it flashes.");
        arena.Step(10);
        Assert.Equal(18, arena.World.Get<Health>(spawning).Points);
    }

    [Fact]
    public void A_payload_released_on_an_enemy_flies_on_through_it_and_hits_the_one_behind()
    {
        using var arena = new Arena();
        var front = arena.Spawn(EnemyKind.Chaser, 20, -30);
        var behind = arena.Spawn(EnemyKind.Chaser, 38, -30);
        var id = Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt));
        var bolt = new CastProjectile(id, Content.Base.Spells[id].Projectile, 0, null);
        ProjectileSystem.Launch(arena.World, Position.FromCells(0, -30), 1024, bolt with { Payload = [bolt] });

        arena.Step(12);

        Assert.Equal(18 - bolt.Stats.Damage, arena.World.Get<Health>(front).Points);
        Assert.Equal(18 - bolt.Stats.Damage, arena.World.Get<Health>(behind).Points);
    }

    [Fact]
    public void An_igniting_projectile_sets_the_enemy_it_hits_burning()
    {
        using var arena = new Arena();
        var enemy = arena.Spawn(EnemyKind.Chaser, 20, -30);
        var id = Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt));
        var bolt = new CastProjectile(id, Content.Base.Spells[id].Projectile with { Ignites = true }, 0, null);
        ProjectileSystem.Launch(arena.World, Position.FromCells(0, -30), 1024, bolt);

        arena.Step(8);

        Assert.True(arena.World.Get<Health>(enemy).Burning > 0);
    }

    [Fact]
    public void Blasts_chains_and_homing_pass_over_an_enemy_still_spawning()
    {
        using var arena = new Arena();
        var struck = arena.Spawn(EnemyKind.Chaser, 20, -30);
        var spawning = arena.Spawn(EnemyKind.Chaser, 22, -24, spawning: true);
        var id = Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt));
        var bolt = new CastProjectile(id, Content.Base.Spells[id].Projectile with { Blast = 12, Chains = 2, Homing = 200 }, 0, null);
        ProjectileSystem.Launch(arena.World, Position.FromCells(0, -30), 1024, bolt);

        arena.Step(8);

        Assert.True(arena.World.Get<Health>(struck).Points < 18);
        Assert.Equal(18, arena.World.Get<Health>(spawning).Points);
    }

    [Fact]
    public void A_cast_hits_an_enemy_pressed_against_the_wizard_though_the_wands_orb_floats_past_it()
    {
        using var arena = new Arena();
        var chaser = arena.Spawn(EnemyKind.Chaser, WizardSystem.Radius + 4, 0);
        var spark = Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt));
        var shot = new CastProjectile(spark, Content.Base.Spells[spark].Projectile, 0, null);
        var feet = arena.World.Get<Position>(arena.TheWizard);
        arena.Projectiles.Cast(arena.World, feet, WandSystem.Orb(feet, 1024), 1024, shot);

        arena.Step();

        Assert.Equal(18 - shot.Stats.Damage, arena.World.Get<Health>(chaser).Points);
    }

    [Fact]
    public void Fire_sets_an_enemy_burning_and_water_puts_it_out()
    {
        using var arena = new Arena((x, y) => x < -20 ? Cell.Bare(MaterialId.Water, 50) : null);
        var enemy = arena.Spawn(EnemyKind.Spitter, 10, 30);
        for (var d = -2; d <= 2; d++)
        {
            arena.Layer.Place(10 + d, 30, MaterialId.Fire);
            arena.Layer.Place(10, 30 + d, MaterialId.Fire);
        }

        arena.Step();
        Assert.True(arena.World.Get<Health>(enemy).Burning > 0);
        Assert.Contains(arena.Bodies.Events, e => e.What == BodyEvent.Ignited);
        arena.Step(HealthSystem.EnemyBurnEvery * 2);
        Assert.True(arena.World.Get<Health>(enemy).Points <= 14 - (2 * HealthSystem.EnemyBurnDamage));

        arena.World.Get<Position>(enemy) = Position.FromCells(-40, 30);
        arena.Step();
        Assert.Equal(0, arena.World.Get<Health>(enemy).Burning);
    }

    [Fact]
    public void A_brazier_sets_an_enemy_touching_it_burning_but_not_one_clear_of_it()
    {
        using var arena = new Arena(braziers: [(10, 30)]);
        var touching = arena.Spawn(EnemyKind.Chaser, 13, 30);
        var clear = arena.Spawn(EnemyKind.Chaser, 30, 30);

        arena.Step();

        Assert.True(arena.World.Get<Health>(touching).Burning > 0);
        Assert.Contains(arena.Bodies.Events, e => e.What == BodyEvent.Ignited);
        Assert.Equal(0, arena.World.Get<Health>(clear).Burning);
    }

    [Fact]
    public void A_brazier_never_sets_the_wizard_burning()
    {
        using var arena = new Arena(braziers: [(0, 0)]);

        arena.Step(10);

        Assert.Equal(0, arena.WizardHealth.Burning);
    }

    [Fact]
    public void Fire_sets_the_wizard_burning_but_never_hurts_it()
    {
        using var arena = new Arena();
        var burned = false;
        for (var i = 0; i < HealthSystem.WizardBurnTicks * 3; i++)
        {
            arena.Layer.Place(0, 0, MaterialId.Fire);
            arena.Step();
            ref var health = ref arena.WizardHealth;
            burned |= health.Burning > 0;
            Assert.Equal(10, health.Points);
            Assert.Equal(0, health.Grace);
            Assert.Equal(0, health.Flash);
        }

        Assert.True(burned, "Fire underfoot still sets the Wizard Burning.");
    }

    [Fact]
    public void Every_point_a_burning_enemy_loses_is_reported_where_it_stands()
    {
        using var arena = new Arena();
        var enemy = arena.Spawn(EnemyKind.Chaser, 30, 40);
        arena.World.Get<Health>(enemy).Burning = HealthSystem.EnemyBurnTicks;
        var start = arena.World.Get<Health>(enemy).Points;

        var reported = 0;
        for (var i = 0; i < HealthSystem.EnemyBurnTicks; i++)
        {
            arena.Step();
            var at = arena.World.Get<Position>(enemy);
            foreach (var (x, y, damage) in arena.Bodies.Wounds)
            {
                Assert.Equal((at.CellX, at.CellY), (x, y));
                reported += damage;
            }
        }

        Assert.True(reported > 0, "Burning hurts an enemy.");
        Assert.Equal(start - arena.World.Get<Health>(enemy).Points, reported);
    }

    [Fact]
    public void No_burn_is_reported_for_the_wizard_or_an_aflame_enemy_which_it_never_hurts()
    {
        using var arena = new Arena();
        var cinderling = arena.Spawn(EnemyKind.Cinderling, 30, 40);
        var (wizardBurned, cinderlingBurned) = (false, false);
        for (var i = 0; i < HealthSystem.EnemyBurnTicks; i++)
        {
            var at = arena.World.Get<Position>(arena.TheWizard);
            arena.Layer.Place(at.CellX, at.CellY, MaterialId.Fire);
            arena.Step();
            Assert.Empty(arena.Bodies.Wounds);
            wizardBurned |= arena.WizardHealth.Burning > 0;
            cinderlingBurned |= arena.World.Get<Health>(cinderling).Burning > 0;
        }

        Assert.True(wizardBurned && cinderlingBurned, "Both burn.");
    }

    [Fact]
    public void A_burning_enemy_sets_the_oil_under_it_alight()
    {
        using var arena = new Arena((x, y) => y > 20 ? Cell.Bare(MaterialId.Oil, 50) : null);
        var enemy = arena.Spawn(EnemyKind.Chaser, 20, 40);
        ref var health = ref arena.World.Get<Health>(enemy);
        health.Burning = HealthSystem.EnemyBurnTicks;

        var lit = false;
        for (var i = 0; i < 20 && !lit; i++)
        {
            arena.Step();
            var at = arena.World.Get<Position>(enemy);
            lit = Enumerable.Range(-6, 13).Any(d => arena.Layer.At(at.CellX + d, at.CellY).Material == MaterialId.Fire || arena.Layer.At(at.CellX, at.CellY + d).Material == MaterialId.Fire);
        }

        Assert.True(lit, "Oil under a burning enemy catches.");
    }

    [Fact]
    public void An_enemy_with_no_health_left_is_slain_and_leaves_the_world()
    {
        using var arena = new Arena();
        var enemy = arena.Spawn(EnemyKind.Runner, 40, 40);
        arena.World.Get<Health>(enemy).Points = 0;

        arena.Step();

        Assert.False(arena.World.IsAlive(enemy));
        Assert.Contains(arena.Bodies.Events, e => e.What == BodyEvent.Slain && e.Kind == Arena.Kind(EnemyKind.Runner));
    }

    [Fact]
    public void A_runner_crouches_still_through_its_telegraph_then_dashes_along_the_line_it_held()
    {
        using var arena = new Arena();
        var runner = arena.Spawn(EnemyKind.Runner, 0, 45);
        var brain = (DashBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.Runner)].Brain;
        var crouched = 0;
        var before = arena.World.Get<Position>(runner);
        while (arena.World.Get<Enemy>(runner).Phase != DashBrain.Dash)
        {
            Assert.True(arena.Run.Tick < 400, "The runner never dashed.");
            var enemy = arena.World.Get<Enemy>(runner);
            if (enemy.Phase == DashBrain.Crouch)
            {
                crouched++;
                Assert.True(brain.Telegraph(enemy) >= 0);
                Assert.Equal(before, arena.World.Get<Position>(runner));
            }

            before = arena.World.Get<Position>(runner);
            arena.Step();
        }

        Assert.Equal(brain.Windup, crouched);
        var aim = arena.World.Get<Enemy>(runner);
        var from = arena.World.Get<Position>(runner);
        arena.Step(4);
        var to = arena.World.Get<Position>(runner);
        Assert.True(((long)(to.X - from.X) * aim.AimX) + ((long)(to.Y - from.Y) * aim.AimY) > 0, "It dashes along the line it held.");
        Assert.True(Math.Abs(to.Y - from.Y) + Math.Abs(to.X - from.X) > 3 * Content.Base.Enemies[Arena.Kind(EnemyKind.Runner)].Speed * 4);
    }

    [Fact]
    public void A_spitter_swells_before_it_fires_a_shot_that_hurts_the_wizard()
    {
        using var arena = new Arena();
        var spitter = arena.Spawn(EnemyKind.Spitter, 50, 50);
        var swelled = 0;
        while (arena.World.CountEntities(new QueryDescription().WithAll<Shot>()) == 0)
        {
            Assert.True(arena.Run.Tick < 400, "The spitter never fired.");
            swelled += arena.World.Get<Enemy>(spitter).Phase == KeepBrain.Swell ? 1 : 0;
            arena.Step();
        }

        Assert.Equal(((KeepBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.Spitter)].Brain).Windup, swelled);
        for (var i = 0; i < 200 && arena.WizardHealth.Points == 10; i++)
        {
            arena.Step();
        }

        Assert.Equal(9, arena.WizardHealth.Points);
        Assert.Contains(arena.Shots.Ends, e => e.End == ShotEnd.Wizard);
    }

    [Fact]
    public void Steam_dissolves_a_shot_and_a_wall_stops_one()
    {
        using var arena = new Arena((x, y) => y == -20 && x == 20 ? Cell.Bare(MaterialId.Steam, 50) : null);
        arena.World.Create(Position.FromCells(0, -20), new Shot(Position.SubCells, 0, 1));
        arena.World.Create(Position.FromCells(40, 20), new Shot(Position.SubCells, 0, 1));
        var ends = new List<(ShotEnd End, int X, int Y)>();

        for (var i = 0; i < 40; i++)
        {
            arena.Layer.Place(20, -20, MaterialId.Steam);
            arena.Step();
            ends.AddRange(arena.Shots.Ends);
        }

        Assert.Equal([(ShotEnd.Wall, Arena.WallX, 20), (ShotEnd.Steam, 20, -20)], ends.OrderBy(e => e.End));
        Assert.Equal(10, arena.WizardHealth.Points);
    }

    [Fact]
    public void A_shot_flies_over_a_chasm_and_hits_the_wizard_beyond()
    {
        using var arena = new Arena((x, y) => x is >= 10 and < 20 ? Cell.Bare(MaterialId.Stone, 0) : null);
        arena.World.Create(Position.FromCells(30, 0), new Shot(-Position.SubCells, 0, 1));
        var ends = new List<(ShotEnd End, int X, int Y)>();

        for (var i = 0; i < 40; i++)
        {
            arena.Step();
            ends.AddRange(arena.Shots.Ends);
        }

        Assert.Equal(ShotEnd.Wizard, Assert.Single(ends).End);
        Assert.Equal(9, arena.WizardHealth.Points);
    }

    [Fact]
    public void Shots_and_touches_pass_the_wizard_while_it_vanishes_in_a_blink_but_land_once_it_is_back()
    {
        using var arena = new Arena();
        // Vanishing beside a chaser, in the way of a Shot flying west.
        arena.Spawn(EnemyKind.Chaser, 5, 0);
        arena.World.Create(Position.FromCells(10, 0), new Shot(-2 * Position.SubCells, 0, 1));

        arena.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 1024));
        arena.Step(WizardSystem.VanishTicks - 1);
        Assert.Equal(10, arena.WizardHealth.Points);
        Assert.Equal(1, arena.World.CountEntities(new QueryDescription().WithAll<Shot>()));

        for (var i = 0; arena.WizardHealth.Points == 10; i++)
        {
            Assert.True(i < 300, "The chaser's touch never landed once the Wizard was back.");
            arena.Step();
        }
    }

    [Fact]
    public void A_wizard_knocked_back_then_vanishing_in_a_blink_stays_where_it_vanished()
    {
        using var arena = new Arena();
        arena.Spawn(EnemyKind.Chaser, 40, 0);
        while (arena.WizardHealth.Points == 10)
        {
            arena.Step();
        }

        Assert.True(arena.WizardHealth.KnockX < 0);
        arena.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 1024));
        var vanished = arena.World.Get<Position>(arena.TheWizard);
        arena.Step(WizardSystem.VanishTicks - 1);

        Assert.True(arena.World.Get<Wizard>(arena.TheWizard).Vanished);
        Assert.Equal(vanished, arena.World.Get<Position>(arena.TheWizard));
    }

    [Fact]
    public void A_blink_vanishes_the_wizard_for_exactly_its_vanish_ticks()
    {
        using var arena = new Arena();
        var vanished = new List<bool>();

        arena.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, 1024));
        vanished.Add(arena.World.Get<Wizard>(arena.TheWizard).Vanished);
        for (var i = 1; i < WizardSystem.VanishTicks + 2; i++)
        {
            arena.Step();
            vanished.Add(arena.World.Get<Wizard>(arena.TheWizard).Vanished);
        }

        Assert.Equal(Enumerable.Range(0, vanished.Count).Select(i => i < WizardSystem.VanishTicks), vanished);
    }

    [Fact]
    public void A_shot_passes_the_wizard_in_grace()
    {
        using var arena = new Arena();
        arena.WizardHealth.Grace = 100;
        arena.World.Create(Position.FromCells(-20, 0), new Shot(Position.SubCells, 0, 1));

        arena.Step(30);

        Assert.Equal(10, arena.WizardHealth.Points);
        Assert.Equal(1, arena.World.CountEntities(new QueryDescription().WithAll<Shot>()));
    }
}
