using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core.Enemies;

public class StormFoundryTests
{
    [Fact]
    public void Floor_fives_enemy_kinds_share_no_kind_or_sprite_with_a_shallower_floors()
    {
        var all = Content.Base.Enemies.All;
        var shallower = all.Where(k => k.Floor < 5).ToList();
        var five = all.Where(k => k.Floor == 5).ToList();

        Assert.Equal([EnemyKind.SparkMite, EnemyKind.CoilSentry, EnemyKind.LodestoneBrute, EnemyKind.TempestEngine], five.Select(k => k.Id.Key));
        Assert.Empty(shallower.Select(k => k.Sprite).Intersect(five.Select(k => k.Sprite)));
    }

    [Fact]
    public void A_run_goes_down_only_through_floors_with_room_kinds_and_reaches_floor_five()
    {
        var content = Content.Base;

        Assert.All(Enumerable.Range(1, content.LastFloor), d => Assert.True(content.HasFloor(d)));
        Assert.False(content.HasFloor(content.LastFloor + 1));
        Assert.True(content.LastFloor >= 5);
    }

    [Fact]
    public void A_run_stops_above_a_floor_with_no_room_kinds_and_builds_its_stretch_as_rock()
    {
        var content = new ContentBuilder().Add("no-floor-four", new NoFloor(4)).Build();

        Assert.Equal(3, content.LastFloor);
        Assert.True(content.HasFloor(5));
        Assert.Throws<InvalidOperationException>(() => new FloorChunks(1, content).Plan(4));
        Assert.Equal(5, new FloorChunks(1, content).Plan(5).Rooms.Select(r => content.RoomKinds[r.Kind].Floor).Where(f => f != 1).Distinct().Single());
    }

    /// <summary>The base game with every Room kind of Floor <paramref name="depth"/> excluded.</summary>
    private sealed class NoFloor(int depth) : IMod
    {
        public void Register(ModBuilder builder)
        {
            var kinds = builder.Content.RoomKinds;
            foreach (var kind in kinds.All.Where(k => k.Floor == depth).ToList())
            {
                kinds.Exclude(kind.Id);
            }
        }
    }

    [Fact]
    public void A_spark_mite_hops_at_the_wizard_to_one_side_then_the_other_trailing_sparks()
    {
        using var arena = new Arena();
        var brain = (HopBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.SparkMite)].Brain;
        var wizard = Position.FromCells(50, 0);
        var mite = arena.Spawn(EnemyKind.SparkMite, -60, 0);
        arena.World.Get<Enemy>(mite).Cooldown = 1;
        var asides = new List<int>();
        var sparked = false;
        var hopping = false;
        for (var i = 0; i < 400 && asides.Count < 2; i++)
        {
            arena.World.Get<Position>(arena.TheWizard) = wizard;
            arena.Step();
            var enemy = arena.World.Get<Enemy>(mite);
            if (enemy.Phase == HopBrain.Hop && !hopping)
            {
                var at = arena.World.Get<Position>(mite);
                var toward = IntMath.Angle(wizard.X - at.X, wizard.Y - at.Y);
                asides.Add(Signed(IntMath.Angle(enemy.AimX, enemy.AimY) - toward));
            }

            hopping = enemy.Phase == HopBrain.Hop;
            sparked |= hopping && arena.Layer.CountActive(MaterialId.Spark) > 0;
        }

        Assert.Equal(2, asides.Count);
        Assert.All(asides, a => Assert.InRange(Math.Abs(a), (Turns.Whole / 8) - 200, (Turns.Whole / 8) + 200));
        Assert.True(Math.Sign(asides[0]) == -Math.Sign(asides[1]), "Its second hop went to the same side as its first.");
        Assert.True(sparked, "It left no sparks as it hopped.");
        Assert.True(brain.HopSpeed > WizardSystem.Speed * 3, "A hop is no faster than the Wizard walks.");
    }

    [Fact]
    public void A_coil_sentry_draws_its_fan_then_sweeps_a_stream_of_shots_across_it()
    {
        using var arena = new Arena();
        var brain = (SweepBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.CoilSentry)].Brain;
        var sentry = arena.Spawn(EnemyKind.CoilSentry, -50, 0);
        arena.World.Get<Enemy>(sentry).Cooldown = 1;

        arena.Step();
        Assert.Equal(SweepBrain.Charge, arena.World.Get<Enemy>(sentry).Phase);
        var fan = brain.RingAhead(arena.World.Get<Enemy>(sentry))!.Value.Angles().ToList();
        Assert.True(fan.Count >= 3, "The fan it draws has too few spokes.");
        Assert.All(fan, a => Assert.InRange(Math.Abs(Signed(a - (Turns.Whole / 4))), 0, (brain.Arc / 2) + 16));

        arena.Step(brain.Windup);
        var angles = new List<int>();
        for (var t = 0; t < brain.SweepTicks; t++)
        {
            arena.WizardHealth.Points = 10;
            arena.WizardHealth.Grace = 1000;
            arena.World.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) =>
            {
                if (s.Age == 1)
                {
                    angles.Add(IntMath.Angle(s.Vx, s.Vy));
                }
            });
            arena.Step();
        }

        Assert.Equal(brain.SweepTicks / brain.Every, angles.Count);
        var steps = angles.Zip(angles.Skip(1), (a, b) => Signed(b - a)).ToList();
        Assert.True(steps.All(s => s > 0) || steps.All(s => s < 0), "The sweep turned back on itself.");
        Assert.InRange(Math.Abs(Signed(angles[^1] - angles[0])), brain.Arc * 3 / 4, brain.Arc);
        Assert.Equal(SweepBrain.Plant, arena.World.Get<Enemy>(sentry).Phase);
    }

    [Fact]
    public void A_lodestone_brute_drags_the_wizard_in_as_it_charges_then_discharges_a_ring_and_sparks_that_charge_the_water()
    {
        // A pool of shallow water round the brute's feet.
        using var arena = new Arena((x, y) => x is >= -60 and <= -40 && Math.Abs(y) <= 10 ? new Cell(MaterialId.Water, MaterialId.Flagstone, 48, 0) : null);
        var brain = (PullBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.LodestoneBrute)].Brain;
        var brute = arena.Spawn(EnemyKind.LodestoneBrute, -50, 0);
        arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(20, 0);
        arena.World.Get<Enemy>(brute).Cooldown = 1;

        arena.Step();
        Assert.Equal(PullBrain.Charge, arena.World.Get<Enemy>(brute).Phase);
        arena.Step(brain.Windup - brain.PullTicks);
        var before = arena.World.Get<Position>(arena.TheWizard).X;
        arena.Step(brain.PullTicks / 2);
        var pulled = before - arena.World.Get<Position>(arena.TheWizard).X;

        Assert.InRange(pulled, brain.PullSpeed * ((brain.PullTicks / 2) - 2), brain.PullSpeed * brain.PullTicks / 2);
        Assert.True(brain.PullSpeed < WizardSystem.Speed, "The Wizard cannot walk out of its pull.");

        arena.Step((brain.PullTicks / 2) + 1);
        var shots = 0;
        arena.World.Query(new QueryDescription().WithAll<Shot>(), (ref Shot _) => shots++);
        Assert.Equal(brain.Shots, shots);
        Assert.True(arena.Layer.CountActive(MaterialId.ChargedWater) > 50, "Its discharge did not charge the water round it.");
    }

    [Fact]
    public void A_lodestone_brute_never_drags_a_wizard_vanished_in_a_blink()
    {
        using var arena = new Arena();
        var brain = (PullBrain)Content.Base.Enemies[Arena.Kind(EnemyKind.LodestoneBrute)].Brain;
        var brute = arena.Spawn(EnemyKind.LodestoneBrute, -50, 0);
        arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(20, 0);
        ref var enemy = ref arena.World.Get<Enemy>(brute);
        (enemy.Phase, enemy.Timer) = (PullBrain.Charge, brain.PullTicks);

        arena.Step(1, new TickInput(0, 0, 0, 0, InputActions.Dodge, Turns.Whole / 4));
        var vanished = arena.World.Get<Position>(arena.TheWizard);
        arena.Step(WizardSystem.VanishTicks - 1);

        Assert.True(arena.World.Get<Wizard>(arena.TheWizard).Vanished);
        Assert.Equal(vanished, arena.World.Get<Position>(arena.TheWizard));
    }

    [Fact]
    public void Charged_water_shocks_an_enemy_standing_in_it_on_every_beat_and_never_the_wizard()
    {
        using var arena = new Arena();
        var mite = arena.Spawn(EnemyKind.SparkMite, -40, 0);
        arena.World.Get<Enemy>(mite).Cooldown = 100_000;
        var health = arena.World.Get<Health>(mite).Points;
        var shocks = 0;
        for (var t = 0; t < HealthSystem.ShockEvery * 3; t++)
        {
            Charge(arena.Layer, -40, 0);
            Charge(arena.Layer, 0, 0);
            arena.Step();
            shocks += arena.Bodies.Events.Count(e => e.What == BodyEvent.Shocked);
        }

        Assert.Equal(3, shocks);
        Assert.Equal(health - (3 * HealthSystem.ShockDamage), arena.World.Get<Health>(mite).Points);
        Assert.Equal(10, arena.WizardHealth.Points);
    }

    [Fact]
    public void An_enemy_on_dry_ground_is_never_shocked()
    {
        using var arena = new Arena();
        var mite = arena.Spawn(EnemyKind.SparkMite, -40, 0);
        arena.World.Get<Enemy>(mite).Cooldown = 100_000;
        var health = arena.World.Get<Health>(mite).Points;

        arena.Step(HealthSystem.ShockEvery * 3);

        Assert.Equal(health, arena.World.Get<Health>(mite).Points);
    }

    /// <summary>Charges the ground round world Cell (x, y) as water charged by a spark would be.</summary>
    private static void Charge(MaterialLayer layer, int x, int y)
    {
        for (var dy = -4; dy <= 4; dy++)
        {
            for (var dx = -4; dx <= 4; dx++)
            {
                layer.Place(x + dx, y + dy, MaterialId.ChargedWater);
            }
        }
    }

    /// <summary>An angle difference in <see cref="Turns.Whole"/> units, turned into the half turn either side of 0.</summary>
    private static int Signed(int turn) => ((((turn % Turns.Whole) + Turns.Whole + (Turns.Whole / 2)) % Turns.Whole) - (Turns.Whole / 2));
}
