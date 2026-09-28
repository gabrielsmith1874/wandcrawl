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

public class EngineTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    private static EnemyKindId Engine => Arena.Kind(EnemyKind.TempestEngine);

    private static EngineBrain Brain => (EngineBrain)Content.Base.Enemies[Engine].Brain;

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void The_exit_room_of_floor_5_is_the_dynamo_hall_guarded_by_the_tempest_engine_alone(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck, depth: 5);
        var plan = scene.Floor.Plan;

        Assert.Equal([Engine], scene.Encounters.Roster(plan.Exit));
        Assert.Equal(RoomKind.DynamoHall, Content.Base.RoomKinds[plan.Rooms[plan.Exit].Kind].Id.Key);
        Assert.True(scene.Floor.IsGuarded(plan.Exit));
        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Exit))
        {
            Assert.DoesNotContain(scene.Encounters.Roster(room.Index), k => Content.Base.Enemies[k].IsBoss);
            Assert.All(scene.Encounters.Roster(room.Index), k => Assert.Equal(5, Content.Base.Enemies[k].Floor));
        }
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void The_dynamo_hall_has_pillars_to_shelter_behind_and_a_circuit_of_water_its_coils_charge(ulong seed)
    {
        var hall = new FloorChunks(seed, Content.Base).Structures(5).OfType<DynamoHallScript>().Single();
        var inside = hall.Shape.Inside;
        var cells = Enumerable.Range(inside.Top, inside.Height).SelectMany(y => Enumerable.Range(inside.Left, inside.Width).Select(x => hall.CellAt(x, y, default))).ToList();

        Assert.True(cells.Count(c => c.Material == MaterialId.Water) >= 3000, "The hall has too little water.");
        Assert.True(cells.Count(c => FootingCatalog.Of(c).Impassable) >= 1000, "The hall has too few pillars.");
        Assert.True(hall.Vents.Count(v => v.Material == MaterialId.Spark) >= 4, "Too few coils charge the circuit.");
        Assert.Equal(4, hall.Vents.Count(v => v.Material == MaterialId.Water));
        Assert.Equal(hall.Vents.Where(v => v.Material == MaterialId.Spark).Select(v => v.Phase).Distinct().Count(), hall.Vents.Count(v => v.Material == MaterialId.Spark));
    }

    public static TheoryData<ulong> Seeds => [1UL, 2UL, 3UL];

    [Fact]
    public void The_engine_spins_up_then_wheels_two_opposite_streams_of_shots_round_it()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.TempestEngine, -40, 0);
        Opening(arena, boss, round: 0);
        Assert.Equal(EngineBrain.SpinUp, Phase(arena, boss));
        Assert.Equal(2, Brain.RingAhead(arena.World.Get<Enemy>(boss))?.Angles().Count());

        arena.Step(Brain.SpinUpTicks - 1);
        Assert.Empty(Shots(arena.World));

        var turns = new List<List<Shot>>();
        for (var t = 0; t < Brain.WheelTicks + 1; t++)
        {
            arena.Step();
            arena.WizardHealth.Points = 10;
            var fresh = Shots(arena.World).Where(s => s.Age == 1).ToList();
            if (fresh.Count > 0)
            {
                turns.Add(fresh);
            }
        }

        Assert.Equal(Brain.WheelTicks / Brain.WheelEvery, turns.Count);
        Assert.All(turns, v =>
        {
            Assert.Equal(2, v.Count);
            Assert.InRange(Apart(IntMath.Angle(v[0].Vx, v[0].Vy), IntMath.Angle(v[1].Vx, v[1].Vy)), (Turns.Whole / 2) - 8, Turns.Whole / 2);
        });

        // The first turn flies at the Wizard (and away from it), and the wheel turns its arc over the rest.
        Assert.Contains(turns[0], s => Apart(IntMath.Angle(s.Vx, s.Vy), Turns.Whole / 4) <= 8);
        var turned = Apart(IntMath.Angle(turns[^1][0].Vx, turns[^1][0].Vy), IntMath.Angle(turns[0][0].Vx, turns[0][0].Vy));
        Assert.InRange(turned, Brain.WheelArc * 3 / 4, Brain.WheelArc);
        Assert.Equal(EngineBrain.Stalk, Phase(arena, boss));
    }

    [Fact]
    public void The_engine_raises_its_coils_then_calls_down_bolts_round_the_wizard_that_hurt_it_and_set_sparks()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.TempestEngine, -40, 0);
        Opening(arena, boss, round: 1);
        Assert.Equal(EngineBrain.Raise, Phase(arena, boss));

        arena.Step(Brain.StrikeTicks);
        var lobs = new List<Lob>();
        arena.World.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => lobs.Add(l));
        Assert.Equal(Brain.Strikes, lobs.Count);
        Assert.All(lobs, l => Assert.Equal(MaterialId.Spark, l.Material));
        var health = arena.WizardHealth.Points;

        arena.Step(Brain.StrikeFall);

        Assert.True(arena.WizardHealth.Points < health, "A bolt striking the Wizard did not hurt it.");
        Assert.True(arena.Layer.CountActive(MaterialId.Spark) > Brain.StrikeSparks, "Too few sparks were set.");
    }

    [Fact]
    public void The_engine_overloads_dragging_the_wizard_in_then_bursts_rings_turned_half_a_spoke_apart()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.TempestEngine, -40, 0);
        arena.World.Get<Position>(arena.TheWizard) = Position.FromCells(30, 0);
        Opening(arena, boss, round: 2);
        Assert.Equal(EngineBrain.Overload, Phase(arena, boss));

        arena.Step(Brain.OverloadTicks - Brain.PullTicks);
        var before = arena.World.Get<Position>(arena.TheWizard).X;
        arena.Step(Brain.PullTicks / 2);
        Assert.True(arena.World.Get<Position>(arena.TheWizard).X < before - (Brain.PullSpeed * 10), "The overload did not drag the Wizard in.");
        arena.Step(Brain.PullTicks - (Brain.PullTicks / 2) - 1);

        var rings = new List<List<Shot>>();
        for (var t = 0; t < (Brain.Rings * Brain.RingGap) + 1; t++)
        {
            arena.Step();
            arena.WizardHealth.Points = 10;
            arena.WizardHealth.Grace = 1000;
            var fresh = Shots(arena.World).Where(s => s.Age == 1).ToList();
            if (fresh.Count > 0)
            {
                rings.Add(fresh);
            }
        }

        Assert.Equal(Brain.Rings, rings.Count);
        Assert.All(rings, r => Assert.Equal(Brain.RingShots, r.Count));
        var spoke = Turns.Whole / Brain.RingShots;
        var offset = (rings[1].Min(s => IntMath.Angle(s.Vx, s.Vy) % spoke) - rings[0].Min(s => IntMath.Angle(s.Vx, s.Vy) % spoke) + spoke) % spoke;
        Assert.InRange(offset, (spoke / 2) - 40, (spoke / 2) + 40);
        Assert.Equal(EngineBrain.Stalk, Phase(arena, boss));
    }

    [Fact]
    public void The_engine_calls_behind_its_telegraph_then_summons_its_adds()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.TempestEngine, -40, 0);
        Opening(arena, boss, round: 3);
        Assert.Equal(EngineBrain.Call, Phase(arena, boss));

        arena.Step(Brain.CallTicks - 1);
        Assert.Empty(arena.Enemies.Summons);
        arena.Step();

        var (_, _, summon) = Assert.Single(arena.Enemies.Summons);
        Assert.Equal([EnemyKind.SparkMite, EnemyKind.CoilSentry], summon.Kinds.Select(k => k.Key));
        Assert.Equal(Brain.MostAdds, summon.Most);
    }

    [Fact]
    public void The_same_seed_wheels_strikes_overloads_and_calls_the_same()
    {
        static List<(int, int, int, int)> Fight()
        {
            using var arena = new Arena();
            var boss = arena.Spawn(EnemyKind.TempestEngine, -40, 0);
            var seen = new List<(int, int, int, int)>();
            for (var round = 0; round < 4; round++)
            {
                Opening(arena, boss, round);
                for (var t = 0; t < 220; t++)
                {
                    arena.Step();
                    arena.WizardHealth.Points = 10;
                    var at = arena.World.Get<Position>(boss);
                    seen.Add((at.X, at.Y, Phase(arena, boss), arena.World.Get<Enemy>(boss).AimX));
                    arena.World.Query(new QueryDescription().WithAll<Shot, Position>(), (ref Shot s, ref Position p) => seen.Add((s.Vx, s.Vy, p.X, p.Y)));
                    arena.World.Query(new QueryDescription().WithAll<Lob, Position>(), (ref Lob l, ref Position p) => seen.Add((l.ToX, l.ToY, p.X, p.Y)));
                }
            }

            return seen;
        }

        var first = Fight();

        Assert.Contains(first, s => s.Item3 == EngineBrain.Wheel);
        Assert.Equal(first, Fight());
    }

    [Fact]
    public void Wand_casts_slay_the_engine_and_the_hall_opens()
    {
        using var host = new SimulationHost(new FloorScene(2, Content.Base, deck: BaseSpells.StartingDeck, depth: 5));
        var scene = (FloorScene)host.Scene;
        var exit = scene.Floor.Plan.Exit;
        BossTests.IntoBossRoom(host, scene);
        var heard = new List<CueEvent>();
        host.Run(Content.Base.Enemies[Engine].RiseTicks);
        scene.Cues.TakeInto(heard);
        var boss = Entities(scene.World).Single(e => scene.World.Get<Enemy>(e).Kind == Engine);
        var wheeled = false;

        while (scene.World.IsAlive(boss))
        {
            Assert.True(host.Tick < 20_000, "The Tempest Engine outlived the Wand.");
            ref var health = ref scene.World.Get<Health>(Wizard(scene.World));
            health.Points = health.Max;
            var at = scene.World.Get<Position>(boss);
            var feet = scene.WizardPosition;
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Cast, (short)IntMath.Angle(at.X - feet.X, at.Y - feet.Y)));
            wheeled |= scene.World.IsAlive(boss) && scene.World.Get<Enemy>(boss).Phase == EngineBrain.Wheel;
            scene.Cues.TakeInto(heard);
        }

        var falling = 0;
        while (scene.Floor.IsGuarded(exit))
        {
            Assert.True(++falling < EncounterSystem.BossFallTicks + 60, "The hall stayed shut after the Tempest Engine fell.");
            host.Step();
        }

        scene.Cues.TakeInto(heard);

        Assert.True(wheeled, "The Tempest Engine never wheeled its streams.");
        Assert.All(scene.Floor.Plan.Rooms[exit].Doors, d => Assert.Equal(DoorState.Open, scene.Floor.DoorAt(d)));
        Assert.Contains(heard, e => e.Cue == SoundCue.BossLand);
        Assert.Contains(heard, e => e.Cue == SoundCue.EngineWhine);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossSlain);
    }

    [Fact]
    public void A_fight_in_the_hall_is_the_same_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(3, Content.Base, workers: 1, deck: BaseSpells.StartingDeck, depth: 5));
        using var four = new SimulationHost(new FloorScene(3, Content.Base, workers: 4, deck: BaseSpells.StartingDeck, depth: 5));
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
        (enemy.Phase, enemy.Round, enemy.Cooldown) = (EngineBrain.Stalk, round, 1);
        arena.Step();
    }

    private static byte Phase(Arena arena, Entity boss) => arena.World.Get<Enemy>(boss).Phase;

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
