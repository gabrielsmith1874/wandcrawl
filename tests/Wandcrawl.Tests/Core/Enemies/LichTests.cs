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

public class LichTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    private static EnemyKindId Lich => Arena.Kind(EnemyKind.RimeLich);

    private static LichBrain Brain => (LichBrain)Content.Base.Enemies[Lich].Brain;

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void The_exit_room_of_floor_3_is_the_rime_sanctum_guarded_by_the_rime_lich_alone(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck, depth: 3);
        var plan = scene.Floor.Plan;

        Assert.Equal(3, scene.Floor.Depth);
        Assert.Equal([Lich], scene.Encounters.Roster(plan.Exit));
        Assert.Equal(RoomKind.RimeSanctum, Content.Base.RoomKinds[plan.Rooms[plan.Exit].Kind].Id.Key);
        Assert.True(scene.Floor.IsGuarded(plan.Exit));
        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Exit))
        {
            Assert.DoesNotContain(scene.Encounters.Roster(room.Index), k => Content.Base.Enemies[k].IsBoss);
        }
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, -1)]
    public void The_lich_channels_then_spins_a_spiral_of_shots_turning_one_way_then_the_other(int round, int turn)
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.RimeLich, -40, 0);
        Opening(arena, boss, round);
        Assert.Equal(LichBrain.Channel, Phase(arena, boss));
        Assert.Equal(Brain.Arms, Brain.RingAhead(arena.World.Get<Enemy>(boss))?.Angles().Count());

        arena.Step(Brain.ChannelTicks - 1);
        Assert.Empty(Shots(arena.World));

        var turns = new List<List<Shot>>();
        for (var t = 0; t < Brain.SpinTicks + 1; t++)
        {
            arena.Step();
            arena.WizardHealth.Points = 10;
            var fresh = Shots(arena.World).Where(s => s.Age == 1).ToList();
            if (fresh.Count > 0)
            {
                turns.Add(fresh);
            }
        }

        Assert.Equal(Brain.SpinTicks / Brain.SpinEvery, turns.Count);
        Assert.All(turns, v => Assert.Equal(Brain.Arms, v.Count));

        // The first arm of the first turn flies at the Wizard, and each turns on from the last.
        var arm = Turns.Whole / Brain.Arms;
        Assert.Contains(turns[0], s => Apart(IntMath.Angle(s.Vx, s.Vy), Turns.Whole / 4) <= 8);
        var bases = turns.Select(v => v.Min(s => (IntMath.Angle(s.Vx, s.Vy) + Turns.Whole) % arm)).ToList();
        for (var i = 1; i < bases.Count; i++)
        {
            var step = ((bases[i] - bases[i - 1]) % arm + arm + (arm / 2)) % arm - (arm / 2);
            Assert.InRange(step * turn, Brain.Twist - 8, Brain.Twist + 8);
        }

        Assert.Equal(LichBrain.Drift, Phase(arena, boss));
    }

    [Fact]
    public void The_lich_raises_its_hands_then_lobs_ice_round_the_wizard_that_hurts_it_and_freezes_the_floor()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.RimeLich, -40, 0);
        Opening(arena, boss, round: 1);
        Assert.Equal(LichBrain.Hail, Phase(arena, boss));

        arena.Step(Brain.HailTicks);
        var lobs = new List<Lob>();
        arena.World.Query(new QueryDescription().WithAll<Lob>(), (ref Lob l) => lobs.Add(l));
        Assert.Equal(Brain.HailCount, lobs.Count);
        Assert.All(lobs, l => Assert.Equal(MaterialId.Ice, l.Material));
        var health = arena.WizardHealth.Points;

        arena.Step(Brain.HailFlight);

        Assert.True(arena.WizardHealth.Points < health, "A shard landing on the Wizard did not hurt it.");
        Assert.True(arena.Layer.CountActive(MaterialId.Ice) > Brain.HailIce * 2, "Too little ice was laid.");
    }

    [Fact]
    public void The_lich_calls_behind_its_telegraph_then_summons_its_adds()
    {
        using var arena = new Arena();
        var boss = arena.Spawn(EnemyKind.RimeLich, -40, 0);
        Opening(arena, boss, round: 3);
        Assert.Equal(LichBrain.Call, Phase(arena, boss));

        arena.Step(Brain.CallTicks - 1);
        Assert.Empty(arena.Enemies.Summons);
        arena.Step();

        var (_, _, summon) = Assert.Single(arena.Enemies.Summons);
        Assert.Equal([EnemyKind.Shardling, EnemyKind.FrostWisp], summon.Kinds.Select(k => k.Key));
        Assert.Equal(Brain.MostAdds, summon.Most);
        Assert.Contains(arena.Enemies.Events, e => e.What == EnemyEvent.Summoned);
    }

    [Fact]
    public void The_same_seed_spins_hails_and_calls_the_same()
    {
        static List<(int, int, int, int)> Fight()
        {
            using var arena = new Arena();
            var boss = arena.Spawn(EnemyKind.RimeLich, -40, 0);
            var seen = new List<(int, int, int, int)>();
            for (var round = 0; round < 4; round++)
            {
                Opening(arena, boss, round);
                for (var t = 0; t < 200; t++)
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

        Assert.Contains(first, s => s.Item3 == LichBrain.Spin);
        Assert.Equal(first, Fight());
    }

    [Fact]
    public void Wand_casts_slay_the_lich_and_the_sanctum_opens()
    {
        using var host = new SimulationHost(new FloorScene(2, Content.Base, deck: BaseSpells.StartingDeck, depth: 3));
        var scene = (FloorScene)host.Scene;
        var exit = scene.Floor.Plan.Exit;
        BossTests.IntoBossRoom(host, scene);
        var heard = new List<CueEvent>();
        host.Run(Content.Base.Enemies[Lich].RiseTicks);
        scene.Cues.TakeInto(heard);
        var boss = Entities(scene.World).Single(e => scene.World.Get<Enemy>(e).Kind == Lich);
        var spun = false;

        while (scene.World.IsAlive(boss))
        {
            Assert.True(host.Tick < 20_000, "The Rime Lich outlived the Wand.");
            ref var health = ref scene.World.Get<Health>(Wizard(scene.World));
            health.Points = health.Max;
            var at = scene.World.Get<Position>(boss);
            var feet = scene.WizardPosition;
            host.Step(new TickInput(0, 0, 0, 0, InputActions.Cast, (short)IntMath.Angle(at.X - feet.X, at.Y - feet.Y)));
            spun |= scene.World.IsAlive(boss) && scene.World.Get<Enemy>(boss).Phase == LichBrain.Spin;
            scene.Cues.TakeInto(heard);
        }

        // Its spiral's last Shots may still hurt the Wizard as it falls, holding the world a few ticks more.
        var falling = 0;
        while (scene.Floor.IsGuarded(exit))
        {
            Assert.True(++falling < EncounterSystem.BossFallTicks + 60, "The sanctum stayed shut after the Rime Lich fell.");
            host.Step();
        }

        scene.Cues.TakeInto(heard);

        Assert.True(spun, "The Rime Lich never spun a spiral.");
        Assert.True(falling >= EncounterSystem.BossFallTicks, "The sanctum opened before the Rime Lich had fallen.");
        Assert.All(scene.Floor.Plan.Rooms[exit].Doors, d => Assert.Equal(DoorState.Open, scene.Floor.DoorAt(d)));
        Assert.Contains(heard, e => e.Cue == SoundCue.BossLand);
        Assert.Contains(heard, e => e.Cue == SoundCue.LichWail);
        Assert.Contains(heard, e => e.Cue == SoundCue.BossSlain);
    }

    [Fact]
    public void A_fight_in_the_sanctum_is_the_same_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(3, Content.Base, workers: 1, deck: BaseSpells.StartingDeck, depth: 3));
        using var four = new SimulationHost(new FloorScene(3, Content.Base, workers: 4, deck: BaseSpells.StartingDeck, depth: 3));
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
        (enemy.Phase, enemy.Round, enemy.Cooldown) = (LichBrain.Drift, round, 1);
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
