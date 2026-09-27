using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Enemies;

public class SunkenTombsTests
{
    [Fact]
    public void Floor_fours_enemy_kinds_share_no_kind_or_sprite_with_a_shallower_floors()
    {
        var all = Content.Base.Enemies.All;
        var shallower = all.Where(k => k.Floor < 4).ToList();
        var four = all.Where(k => k.Floor == 4).ToList();

        Assert.Equal([EnemyKind.TombShroud, EnemyKind.DuneLurker, EnemyKind.SandSeer, EnemyKind.HollowPharaoh], four.Select(k => k.Id.Key));
        Assert.Empty(shallower.Select(k => k.Sprite).Intersect(four.Select(k => k.Sprite)));
        Assert.Equal(EnemyKind.HollowPharaoh, Assert.Single(four, k => k.IsBoss).Id.Key);
    }

    [Fact]
    public void A_wall_of_shots_is_evenly_spaced_about_its_middle_and_leaves_its_gap_open()
    {
        var wall = new WallOfShots(Count: 9, Spacing: 8, Angle: 0, Gap: 3, GapWidth: 2, Speed: 100, Damage: 1);

        Assert.Equal([-32, -24, -16, 8, 16, 24, 32], wall.Offsets());
    }

    [Fact]
    public void A_dune_lurker_buried_in_sand_swims_at_the_wizard_out_of_reach_of_its_spells()
    {
        using var arena = new Arena((x, y) => Cell.Bare(MaterialId.Sand, 50));
        var lurker = arena.Spawn(EnemyKind.DuneLurker, 50, 0);
        var brain = Content.Base.Enemies[Arena.Kind(EnemyKind.DuneLurker)].Brain;

        arena.Step();
        Assert.Equal(BurrowBrain.Dive, arena.World.Get<Enemy>(lurker).Phase);
        arena.Step(((BurrowBrain)brain).DiveTicks);
        Assert.True(brain.Buried(arena.World.Get<Enemy>(lurker)) && brain.Untouchable(arena.World.Get<Enemy>(lurker)));

        var from = arena.World.Get<Position>(lurker).CellX;
        Fire(arena, 0);
        arena.Step(6);
        Assert.True(arena.World.Get<Position>(lurker).CellX < from, "It did not swim toward the Wizard.");
        Assert.Equal(Content.Base.Enemies[Arena.Kind(EnemyKind.DuneLurker)].Health, arena.World.Get<Health>(lurker).Points);
    }

    [Fact]
    public void A_dune_lurker_cannot_swim_through_anything_but_sand_and_surfaces_where_it_is_stopped()
    {
        // A band of glass between it and the Wizard.
        using var arena = new Arena((x, y) => Cell.Bare(x is >= 20 and < 30 ? MaterialId.Glass : MaterialId.Sand, 50));
        var lurker = arena.Spawn(EnemyKind.DuneLurker, 50, 0);
        var brain = (BurrowBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.DuneLurker)].Brain;

        var surfaced = false;
        for (var i = 0; i < 200 && !surfaced; i++)
        {
            arena.Step();
            var enemy = arena.World.Get<Enemy>(lurker);
            Assert.False(brain.Buried(enemy) && arena.World.Get<Position>(lurker).CellX < 30, "It swam onto the glass.");
            surfaced = enemy.Phase == BurrowBrain.Rise;
        }

        Assert.True(surfaced, "It never surfaced at the glass.");
        Assert.InRange(arena.World.Get<Position>(lurker).CellX, 30, 34);
    }

    [Fact]
    public void A_dune_lurker_near_the_wizard_surfaces_behind_its_telegraph_then_lunges_open_to_its_spells()
    {
        using var arena = new Arena((x, y) => Cell.Bare(MaterialId.Sand, 50));
        var lurker = arena.Spawn(EnemyKind.DuneLurker, 60 - 4, 0);
        var brain = (BurrowBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.DuneLurker)].Brain;

        var ticks = 0;
        while (arena.World.Get<Enemy>(lurker).Phase != BurrowBrain.Rise)
        {
            Assert.True(++ticks < 200, "It never surfaced.");
            arena.Step();
        }

        Assert.True(brain.Telegraph(arena.World.Get<Enemy>(lurker)) >= 0);
        Assert.False(brain.Untouchable(arena.World.Get<Enemy>(lurker)));
        arena.Step(brain.Windup);
        Assert.Equal(BurrowBrain.Lunge, arena.World.Get<Enemy>(lurker).Phase);
    }

    [Fact]
    public void A_tomb_shroud_falls_into_its_wrappings_once_and_rises_again_with_half_its_health()
    {
        using var arena = new Arena();
        var shroud = arena.Spawn(EnemyKind.TombShroud, 40, 0);
        var brain = (ShroudBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.TombShroud)].Brain;
        var max = arena.World.Get<Health>(shroud).Max;
        arena.World.Get<Health>(shroud).Points = 0;

        arena.Step();
        Assert.True(arena.World.IsAlive(shroud));
        Assert.Contains(arena.Bodies.Events, e => e.What == BodyEvent.Downed);
        Assert.DoesNotContain(arena.Bodies.Events, e => e.What == BodyEvent.Slain);
        Assert.True(brain.Downed(arena.World.Get<Enemy>(shroud)) && brain.Untouchable(arena.World.Get<Enemy>(shroud)));
        Assert.Equal(max / 2, arena.World.Get<Health>(shroud).Points);

        arena.Step(brain.DownTicks);
        Assert.Equal(ShroudBrain.Shamble, arena.World.Get<Enemy>(shroud).Phase);

        arena.World.Get<Health>(shroud).Points = 0;
        arena.Step();
        Assert.False(arena.World.IsAlive(shroud));
    }

    [Fact]
    public void A_tomb_shroud_slain_while_burning_never_rises()
    {
        using var arena = new Arena();
        var shroud = arena.Spawn(EnemyKind.TombShroud, 40, 0);
        ref var health = ref arena.World.Get<Health>(shroud);
        (health.Points, health.Burning) = (0, HealthSystem.EnemyBurnTicks);

        arena.Step();

        Assert.False(arena.World.IsAlive(shroud));
    }

    [Fact]
    public void Fire_catching_a_fallen_tomb_shroud_slays_it_for_good()
    {
        using var arena = new Arena();
        var shroud = arena.Spawn(EnemyKind.TombShroud, 40, 0);
        arena.World.Get<Health>(shroud).Points = 0;
        arena.Step();
        Assert.True(arena.World.IsAlive(shroud));

        var at = arena.World.Get<Position>(shroud);
        arena.Layer.Place(at.CellX, at.CellY, MaterialId.Fire);
        arena.Step(2);

        Assert.False(arena.World.IsAlive(shroud));
    }

    [Fact]
    public void A_tomb_shroud_slain_with_its_boss_never_rises()
    {
        var brain = (ShroudBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.TombShroud)].Brain;
        var spent = new Enemy(Arena.Kind(EnemyKind.TombShroud), 0) { Phase = ShroudBrain.Shamble, Stage = Enemy.Spent };

        Assert.Equal(0, brain.Fall(ref spent, new Health(0, 20)));
    }

    [Fact]
    public void A_sand_seer_channels_then_fires_a_wall_at_the_wizard_and_vanishes_to_move_elsewhere()
    {
        using var arena = new Arena();
        var seer = arena.Spawn(EnemyKind.SandSeer, -50, 0);
        var brain = (SeerBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.SandSeer)].Brain;
        arena.World.Get<Enemy>(seer).Cooldown = 1;

        arena.Step();
        Assert.Equal(SeerBrain.Channel, arena.World.Get<Enemy>(seer).Phase);
        Assert.NotNull(brain.WallAhead(arena.World.Get<Enemy>(seer)));

        arena.Step(brain.Windup);
        var shots = Shots(arena.World);
        Assert.Equal(brain.Shots - brain.GapWidth, shots.Count);
        Assert.All(shots, s => Assert.True(s.Vx > 0 && s.Vy == 0, "The Wall does not fly at the Wizard."));

        var relocated = false;
        for (var i = 0; i < brain.FadeTicks + 2 && !relocated; i++)
        {
            arena.Step();
            relocated = arena.Enemies.Relocations.Any(r => r.Enemy == seer);
        }

        Assert.True(relocated, "It never asked to move.");
        Assert.True(brain.Hidden(arena.World.Get<Enemy>(seer)) && brain.Untouchable(arena.World.Get<Enemy>(seer)));
        arena.Step(brain.GoneTicks);
        Assert.Equal(SeerBrain.Hover, arena.World.Get<Enemy>(seer).Phase);
    }

    [Fact]
    public void The_hollow_pharaoh_is_unbound_at_half_its_health()
    {
        using var arena = new Arena((x, y) => Cell.Bare(MaterialId.Sand, 50));
        var pharaoh = arena.Spawn(EnemyKind.HollowPharaoh, -50, 0);
        var brain = (PharaohBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.HollowPharaoh)].Brain;
        ref var health = ref arena.World.Get<Health>(pharaoh);
        health.Points = health.Max / 2;

        arena.Step();

        var enemy = arena.World.Get<Enemy>(pharaoh);
        Assert.Equal((PharaohBrain.Unbind, 1), (enemy.Phase, enemy.Stage));
        Assert.True(brain.Untouchable(enemy));
        arena.Step(brain.UnbindTicks);
        Assert.Equal(PharaohBrain.Stalk, arena.World.Get<Enemy>(pharaoh).Phase);
    }

    [Fact]
    public void The_hollow_pharaoh_sinks_moves_to_the_sand_nearest_the_wizard_and_erupts_in_a_ring()
    {
        using var arena = new Arena((x, y) => Cell.Bare(MaterialId.Sand, 50));
        var pharaoh = arena.Spawn(EnemyKind.HollowPharaoh, -50, 0);
        var brain = (PharaohBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.HollowPharaoh)].Brain;
        ref var enemy = ref arena.World.Get<Enemy>(pharaoh);
        (enemy.Round, enemy.Cooldown) = (1, 1);

        // In Grace, so the eruption's Shots all fly on past the Wizard it surfaces by.
        arena.WizardHealth.Grace = 10_000;

        arena.Step();
        Assert.Equal(PharaohBrain.Sink, arena.World.Get<Enemy>(pharaoh).Phase);
        arena.Step(brain.SinkTicks);
        Assert.True(brain.Buried(arena.World.Get<Enemy>(pharaoh)) && brain.Untouchable(arena.World.Get<Enemy>(pharaoh)));

        Relocation? asked = null;
        for (var i = 0; i < brain.SwimTicks && asked is null; i++)
        {
            arena.Step();
            asked = arena.Enemies.Relocations.Where(r => r.Enemy == pharaoh).Select(r => (Relocation?)r.Move).FirstOrDefault();
        }

        Assert.Equal(new Relocation(0, int.MaxValue / 2, Sand: true, Nearest: true), asked);
        arena.Step(brain.Lock);
        Assert.Equal(brain.EruptShots, Shots(arena.World).Count);
        Assert.Equal(PharaohBrain.Stalk, arena.World.Get<Enemy>(pharaoh).Phase);
    }

    [Fact]
    public void A_projectile_passes_over_an_enemy_out_of_reach()
    {
        using var arena = new Arena();
        var shroud = arena.Spawn(EnemyKind.TombShroud, 30, 0);
        arena.World.Get<Health>(shroud).Points = 0;
        arena.Step();
        var down = arena.World.Get<Health>(shroud).Points;

        Fire(arena, 0);
        arena.Step(8);

        Assert.Equal(down, arena.World.Get<Health>(shroud).Points);
    }

    private static void Fire(Arena arena, int y)
    {
        var id = Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.SparkBolt));
        ProjectileSystem.Launch(arena.World, Position.FromCells(0, y), 1024, new CastProjectile(id, Content.Base.Spells[id].Projectile, 0, null));
    }

    private static List<Shot> Shots(World world)
    {
        var all = new List<Shot>();
        world.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => all.Add(s));
        return all;
    }
}
