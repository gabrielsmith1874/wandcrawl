using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Enemies;

public class ColossusTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    private static EnemyKindId Colossus => Arena.Kind(EnemyKind.CinderColossus);

    private static ColossusBrain Brain => (ColossusBrain)Content.Base.Enemies[Colossus].Brain;

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void The_exit_room_of_floor_2_is_the_crucible_guarded_by_the_cinder_colossus_alone(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck, depth: 2);
        var plan = scene.Floor.Plan;

        Assert.Equal(2, scene.Floor.Depth);
        Assert.Equal([Colossus], scene.Encounters.Roster(plan.Exit));
        Assert.Equal(RoomKind.Crucible, Content.Base.RoomKinds[plan.Rooms[plan.Exit].Kind].Id.Key);
        Assert.True(scene.Floor.IsGuarded(plan.Exit));
        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Exit))
        {
            Assert.DoesNotContain(scene.Encounters.Roster(room.Index), k => Content.Base.Enemies[k].IsBoss);
        }
    }

    [Fact]
    public void The_colossus_braces_then_charges_its_line_into_a_wall_bursts_a_ring_and_stands_stunned()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.CinderColossus, -30, 0);
        MoveTo(arena, 20, 0);
        Opening(arena, boss, round: 0);
        Assert.Equal(ColossusBrain.Brace, Phase(arena, boss));

        arena.Step(Brain.BraceTicks);
        Assert.Equal(ColossusBrain.Charge, Phase(arena, boss));
        var ticks = 0;
        while (Phase(arena, boss) == ColossusBrain.Charge)
        {
            Assert.True(++ticks < Brain.ChargeTicks, "The charge never met the wall.");
            arena.Step();
        }

        var at = arena.World.Get<Position>(boss);
        Assert.Equal(ColossusBrain.Stagger, Phase(arena, boss));
        Assert.Contains(arena.Enemies.Events, e => e.What == EnemyEvent.Impact);
        Assert.True(at.CellX + Content.Base.Enemies[Colossus].Radius >= Arena.WallX - 3, $"It stopped at {at.CellX}, short of the wall.");
        Assert.Equal(Brain.ImpactShots, Shots(arena.World).Count(s => s.Age == 1));
        Assert.True(Brain.Stunned(arena.World.Get<Enemy>(boss)));

        arena.Step(Brain.StaggerTicks - 1);
        Assert.Equal((ColossusBrain.Stagger, at), (Phase(arena, boss), arena.World.Get<Position>(boss)));
        arena.Step();
        Assert.Equal(ColossusBrain.Stalk, Phase(arena, boss));
    }

    [Fact]
    public void The_charge_follows_the_wizard_while_it_braces_then_holds_its_line()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.CinderColossus, -30, 0);
        MoveTo(arena, 20, 0);
        Opening(arena, boss, round: 0);
        arena.Step(2);
        var east = Aim(arena, boss);

        MoveTo(arena, -30, 40);
        arena.Step();
        var south = Aim(arena, boss);
        Assert.NotEqual(east, south);

        arena.Step(Brain.BraceTicks - Brain.Lock - 3);
        var line = Aim(arena, boss);
        MoveTo(arena, 20, -40);
        arena.Step(Brain.Lock - 1);

        Assert.Equal(ColossusBrain.Brace, Phase(arena, boss));
        Assert.Equal(line, Aim(arena, boss));
    }

    [Fact]
    public void The_colossus_rears_then_fires_fans_of_shots_at_the_wizard()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.CinderColossus, -30, 0);
        MoveTo(arena, 30, 0);
        Opening(arena, boss, round: 1);
        Assert.Equal(ColossusBrain.Rear, Phase(arena, boss));

        var waves = new List<List<Shot>>();
        for (var t = 0; t < Brain.RearTicks + (Brain.Waves * Brain.WaveTicks) + 2; t++)
        {
            arena.Step();
            var fresh = Shots(arena.World).Where(s => s.Age == 1).ToList();
            if (fresh.Count > 0)
            {
                waves.Add(fresh);
            }
        }

        var toWizard = Turns.Whole / 4;
        var spoke = Turns.Whole / Brain.Spokes;
        Assert.Equal(Brain.Waves, waves.Count);
        foreach (var wave in waves)
        {
            Assert.InRange(wave.Count, Brain.FanShots, Brain.FanShots + 1);
            Assert.All(wave, s => Assert.True(Apart(IntMath.Angle(s.Vx, s.Vy), toWizard) <= (Brain.FanShots / 2 * spoke) + (spoke / 2) + 2, "A Shot flew wide of the fan."));
        }

        Assert.NotEqual(waves[0].Count, waves[1].Count);
    }

    [Fact]
    public void The_colossus_stokes_then_lobs_burning_oil_round_the_wizard_that_hurts_it_and_burns()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.CinderColossus, -40, 0);
        MoveTo(arena, 20, 0);
        Opening(arena, boss, round: 3);
        Assert.Equal(ColossusBrain.Stoke, Phase(arena, boss));

        arena.Step(Brain.StokeTicks);
        var lobs = new List<Lob>();
        arena.World.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => lobs.Add(l));
        Assert.Equal(Brain.LobCount, lobs.Count);
        Assert.All(lobs, l => Assert.Equal(Brain.LobAlight, l.AlightEvery));
        var wizard = arena.World.Get<Position>(arena.TheWizard);
        Assert.Contains(lobs, l => (l.ToX, l.ToY) == (wizard.X, wizard.Y));
        var health = arena.WizardHealth.Points;

        arena.Step(Brain.LobFlight);

        Assert.True(arena.WizardHealth.Points < health, "A Lob landing on the Wizard did not hurt it.");
        var (oil, fire) = (0, 0);
        for (var y = -60; y < 60; y++)
        {
            for (var x = -60; x < Arena.WallX; x++)
            {
                Assert.True(arena.Layer.TryGetCell(x, y, out var cell));
                oil += cell.Material == MaterialId.Oil ? 1 : 0;
                fire += cell.Material == MaterialId.Fire ? 1 : 0;
            }
        }

        Assert.True(oil > Brain.LobOil, $"Only {oil} Cells of oil were splashed.");
        Assert.True(fire > 0, "The oil landed unlit.");
    }

    [Fact]
    public void The_same_seed_charges_fans_and_lobs_the_same()
    {
        static List<(int, int, int, int)> Fight()
        {
            using var arena = new Arena();
            var boss = arena.Spawn(EnemyKind.CinderColossus, -30, 0);
            MoveTo(arena, 20, 0);
            var seen = new List<(int, int, int, int)>();
            for (var round = 0; round < 4; round++)
            {
                Opening(arena, boss, round);
                for (var t = 0; t < 200; t++)
                {
                    arena.Step();
                    arena.WizardHealth.Points = 10;
                    var at = arena.World.Get<Position>(boss);
                    seen.Add((at.X, at.Y, Phase(arena, boss), 0));
                    arena.World.Query(new QueryDescription().WithAll<Shot, Position>(), (ref Shot s, ref Position p) => seen.Add((s.Vx, s.Vy, p.X, p.Y)));
                    arena.World.Query(new QueryDescription().WithAll<Lob, Position>(), (ref Lob l, ref Position p) => seen.Add((l.ToX, l.ToY, p.X, p.Y)));
                }
            }

            return seen;
        }

        var first = Fight();

        Assert.Contains(first, s => s.Item3 == ColossusBrain.Stagger);
        Assert.Equal(first, Fight());
    }

    [Fact]
    public void Wand_casts_slay_the_colossus_and_the_crucible_opens()
    {
        using var host = new SimulationHost(new FloorScene(2, Content.Base, deck: BaseSpells.StartingDeck, depth: 2));
        var scene = (FloorScene)host.Scene;
        var exit = scene.Floor.Plan.Exit;
        BossTests.IntoBossRoom(host, scene);
        host.Run(Content.Base.Enemies[Colossus].RiseTicks);
        var heard = new List<CueEvent>();
        scene.Cues.TakeInto(heard);
        heard.Clear();
        var boss = Entities(scene.World).Single(e => scene.World.Get<Enemy>(e).Kind == Colossus);
        var stunned = false;

        while (scene.World.IsAlive(boss))
        {
            Assert.True(host.Tick < 20_000, "The Cinder Colossus outlived the Wand.");
            ref var health = ref scene.World.Get<Health>(Wizard(scene.World));
            health.Points = health.Max;
            var at = scene.World.Get<Position>(boss);
            var feet = scene.WizardPosition;
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Cast, (short)IntMath.Angle(at.X - feet.X, at.Y - feet.Y)));
            stunned |= scene.World.IsAlive(boss) && Brain.Stunned(scene.World.Get<Enemy>(boss));
            scene.Cues.TakeInto(heard);
        }

        host.Run(EncounterSystem.BossFallTicks + (2 * FloorScene.KillHitstop) + 2);
        scene.Cues.TakeInto(heard);

        Assert.True(stunned, "The Cinder Colossus never slammed into a wall.");
        Assert.False(scene.Floor.IsGuarded(exit));
        Assert.All(scene.Floor.Plan.Rooms[exit].Doors, d => Assert.Equal(DoorState.Open, scene.Floor.DoorAt(d)));
        Assert.Contains(heard, e => e.Cue == SoundCue.ColossusRoar);
        Assert.Contains(heard, e => e.Cue == SoundCue.Slam);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossSlain);
    }

    [Fact]
    public void A_fight_in_the_crucible_is_the_same_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(3, Content.Base, workers: 1, deck: BaseSpells.StartingDeck, depth: 2));
        using var four = new SimulationHost(new FloorScene(3, Content.Base, workers: 4, deck: BaseSpells.StartingDeck, depth: 2));
        var (a, b) = ((FloorScene)one.Scene, (FloorScene)four.Scene);
        BossTests.IntoBossRoom(one, a);
        BossTests.IntoBossRoom(four, b);
        var (pilotA, pilotB) = (new FloorPilot(), new FloorPilot());
        for (var i = 0; i < 900; i++)
        {
            one.Step(pilotA.Next(a.Floor, a.World, a.WizardPosition));
            four.Step(pilotB.Next(b.Floor, b.World, b.WizardPosition));
            if (i % 50 == 0)
            {
                Assert.Equal(one.StateHash(), four.StateHash());
            }
        }

        Assert.Equal(one.StateHash(), four.StateHash());
    }

    /// <summary>Puts the Boss in the arena past its Opening, about to start attack <paramref name="round"/> of its turn.</summary>
    private static void Opening(Arena arena, Entity boss, int round)
    {
        ref var enemy = ref arena.World.Get<Enemy>(boss);
        (enemy.Phase, enemy.Round, enemy.Cooldown) = (ColossusBrain.Stalk, round, 1);
        arena.Step();
    }

    private static byte Phase(Arena arena, Entity boss) => arena.World.Get<Enemy>(boss).Phase;

    private static (int X, int Y) Aim(Arena arena, Entity boss) => (arena.World.Get<Enemy>(boss).AimX, arena.World.Get<Enemy>(boss).AimY);

    private static void MoveTo(Arena arena, int x, int y) => arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(x, y);

    private static int Apart(int a, int b)
    {
        var off = Math.Abs(a - b) % Turns.Whole;
        return Math.Min(off, Turns.Whole - off);
    }

    private static List<Entity> Entities(World world)
    {
        var all = new List<Entity>();
        world.Query(Enemies, entity => all.Add(entity));
        return all;
    }

    private static List<Shot> Shots(World world)
    {
        var all = new List<Shot>();
        world.Query(new QueryDescription().WithAll<Shot>(), (ref Shot s) => all.Add(s));
        return all;
    }

    private static Entity Wizard(World world)
    {
        var found = new List<Entity>();
        world.Query(new QueryDescription().WithAll<Wizard>(), entity => found.Add(entity));
        return Assert.Single(found);
    }
}
