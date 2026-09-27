using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core.Enemies;

public class RimeHollowsTests
{
    [Fact]
    public void Floor_threes_enemy_kinds_share_no_kind_or_sprite_with_a_shallower_floors()
    {
        var all = Content.Base.Enemies.All;
        var shallower = all.Where(k => k.Floor < 3).ToList();
        var three = all.Where(k => k.Floor == 3).ToList();

        Assert.Equal([EnemyKind.Shardling, EnemyKind.FrostWisp, EnemyKind.RimeHurler, EnemyKind.RimeLich], three.Select(k => k.Id.Key));
        Assert.Empty(shallower.Select(k => k.Sprite).Intersect(three.Select(k => k.Sprite)));
    }

    [Fact]
    public void A_shardling_skates_past_the_wizard_on_its_momentum_then_curves_back()
    {
        using var arena = new Arena();
        var shardling = arena.Spawn(EnemyKind.Shardling, -50, 0);
        var xs = new List<int>();
        for (var i = 0; i < 150; i++)
        {
            arena.Step();
            arena.WizardHealth.Points = 10;
            arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(0, 0);
            xs.Add(arena.World.Get<Position>(shardling).CellX);
        }

        var far = xs.IndexOf(xs.Max());
        Assert.True(xs[far] > 12, $"It never skated past the Wizard: x reached {xs[far]}.");
        Assert.True(xs.Skip(far).Min() < xs[far] - 12, "It never curved back.");
    }

    [Fact]
    public void A_shardling_that_skates_into_a_wall_is_thrown_back_off_it()
    {
        using var arena = new Arena();
        arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(-40, 0);
        var shardling = arena.Spawn(EnemyKind.Shardling, Arena.WallX - 12, 0);
        arena.World.Get<Enemy>(shardling).AimX = Content.Base.Enemies[Arena.Kind(EnemyKind.Shardling)].Speed;

        var ticks = 0;
        while (arena.World.Get<Enemy>(shardling).AimX > 0)
        {
            Assert.True(++ticks < 60, "It skated on into the wall.");
            arena.Step();
        }

        Assert.True(arena.World.Get<Position>(shardling).CellX >= Arena.WallX - 12, "It turned before it met the wall.");
    }

    [Fact]
    public void A_frost_wisp_circles_the_wizard_at_its_orbit()
    {
        using var arena = new Arena();
        var brain = (OrbitBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.FrostWisp)].Brain;
        // The yard is walled at x = 60 and ends at x = -64, so the Wizard stands a little west to leave the orbit room.
        arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(-4, 0);
        var wisp = arena.Spawn(EnemyKind.FrostWisp, -4 - brain.Orbit, 0);
        arena.World.Get<Enemy>(wisp).Cooldown = 10_000;
        var angles = new List<int>();
        for (var i = 0; i < 240; i++)
        {
            arena.Step();
            var at = arena.World.Get<Position>(wisp);
            Assert.InRange(Steering.Length(at.CellX + 4, at.CellY), brain.Orbit - 24, brain.Orbit + 24);
            angles.Add(IntMath.Angle(at.X + (4 * Position.SubCells), at.Y));
        }

        var swept = angles.Zip(angles.Skip(1), (a, b) => ((b - a + (Turns.Whole * 3 / 2)) % Turns.Whole) - (Turns.Whole / 2)).Sum();
        Assert.True(Math.Abs(swept) > Turns.Whole / 4, $"It swept only {swept} of a turn round the Wizard.");
    }

    [Fact]
    public void A_frost_wisp_glows_behind_its_telegraph_then_fires_its_shots_along_one_held_line()
    {
        using var arena = new Arena();
        var brain = (OrbitBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.FrostWisp)].Brain;
        var wisp = arena.Spawn(EnemyKind.FrostWisp, -50, 0);
        arena.World.Get<Enemy>(wisp).Cooldown = 1;

        arena.Step();
        Assert.Equal(OrbitBrain.Glow, arena.World.Get<Enemy>(wisp).Phase);
        Assert.True(brain.Telegraph(arena.World.Get<Enemy>(wisp)) >= 0);

        arena.Step(brain.Windup);
        Assert.Empty(Shots(arena.World));
        arena.Step(brain.Shots * brain.Gap);

        var shots = Shots(arena.World);
        Assert.Equal(brain.Shots, shots.Count);
        Assert.Single(shots.Select(s => (s.Vx, s.Vy)).Distinct());
        Assert.All(shots, s => Assert.True(s.Vx > 0 && Math.Abs(s.Vy) * 8 < s.Vx, "A Shot flew wide of the Wizard."));
        Assert.Equal(OrbitBrain.Circle, arena.World.Get<Enemy>(wisp).Phase);
    }

    [Fact]
    public void A_rime_hurler_heaves_behind_its_telegraph_then_lobs_ice_that_hurts_the_wizard_and_freezes_the_floor()
    {
        using var arena = new Arena();
        var hurler = arena.Spawn(EnemyKind.RimeHurler, -50, 0);
        var brain = (LobBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.RimeHurler)].Brain;
        arena.World.Get<Enemy>(hurler).Cooldown = 1;

        arena.Step();
        Assert.Equal(LobBrain.Heave, arena.World.Get<Enemy>(hurler).Phase);

        arena.Step(brain.Windup);
        var lobs = new List<Lob>();
        arena.World.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => lobs.Add(l));
        Assert.Equal(brain.Count, lobs.Count);
        Assert.All(lobs, l => Assert.Equal(MaterialId.Ice, l.Material));

        arena.Step(brain.Flight);
        Assert.True(arena.WizardHealth.Points < 10, "The ice landing on the Wizard did not hurt it.");
        Assert.True(arena.Layer.CountActive(MaterialId.Ice) > brain.Amount, "Too little ice was laid.");
        Assert.True(FootingCatalog.At(arena.Layer, 0, 0).SpeedPercent < 100, "The ice under the Wizard does not slow it.");
    }

    private static List<Shot> Shots(World world)
    {
        var all = new List<Shot>();
        world.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => all.Add(s));
        return all;
    }
}
