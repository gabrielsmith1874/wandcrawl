using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Enemies;

public class CalamityTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health>();
    private static readonly QueryDescription Lobs = new QueryDescription().WithAll<Lob, Position>();

    [Fact]
    public void Calamities_are_rare_strike_only_guarded_rooms_below_a_boss_and_come_the_same_from_the_same_seed()
    {
        var (rooms, struck) = (0, 0);
        for (var seed = 1UL; seed <= 30; seed++)
        {
            foreach (var depth in Content.Base.Floors)
            {
                var (floor, encounters) = Begin(seed, Content.Base, depth);
                var again = Begin(seed, Content.Base, depth).Encounters;
                var plan = floor.Plan;
                foreach (var room in plan.Rooms)
                {
                    Assert.Equal(encounters.StruckBy(room.Index), again.StruckBy(room.Index));
                    if (room.Index == plan.Start || room.Index == plan.Exit)
                    {
                        Assert.Null(encounters.StruckBy(room.Index));
                        continue;
                    }

                    rooms++;
                    struck += encounters.StruckBy(room.Index) is null ? 0 : 1;
                }
            }
        }

        Assert.InRange(struck, 1, rooms / 12);
    }

    [Theory]
    [InlineData(Calamity.Horde)]
    [InlineData(Calamity.Frenzy)]
    [InlineData(Calamity.RainOfFire)]
    public void A_calamity_sure_to_strike_strikes_every_guarded_room_but_the_boss_room_and_never_the_shop_and_holds_no_more_than_an_encounter_may(string name)
    {
        var content = Only(name);
        var (floor, encounters) = Begin(1, content, 1);
        var plan = floor.Plan;
        Assert.Null(encounters.StruckBy(plan.Shop));
        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Start && r.Index != plan.Exit && r.Index != plan.Shop))
        {
            Assert.Equal(name, content.Calamities[encounters.StruckBy(room.Index)!.Value].Id.Name);
            Assert.InRange(encounters.Roster(room.Index).Count, 3, EncounterSystem.MostEnemies);
        }

        Assert.True(content.Enemies[Assert.Single(encounters.Roster(plan.Exit))].IsBoss);
    }

    [Fact]
    public void A_frenzy_fills_the_room_with_the_most_enemies_an_encounter_holds_with_half_again_their_health()
    {
        var content = Only(Calamity.Frenzy);
        using var host = new SimulationHost(new FloorScene(1, content, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var room = WalkIntoFirstGuardedRoom(host, scene);

        Assert.Equal(EncounterSystem.MostEnemies, scene.Encounters.Roster(room).Count);
        var bodies = Bodies(scene.World);
        Assert.Equal(EncounterSystem.MostEnemies, bodies.Count);
        Assert.All(bodies, b => Assert.Equal(content.Enemies[b.Enemy.Kind].Health * 3 / 2, b.Health.Max));
    }

    [Fact]
    public void An_incursion_draws_its_enemies_from_the_floor_below_and_never_strikes_the_last_floor()
    {
        var content = Only(Calamity.Incursion);
        var (floor, encounters) = Begin(1, content, 1);
        var plan = floor.Plan;
        var guarded = plan.Rooms.Where(r => r.Index != plan.Start && r.Index != plan.Exit && r.Index != plan.Shop).ToList();
        Assert.All(guarded, r => Assert.All(encounters.Roster(r.Index), k => Assert.Equal(2, content.Enemies[k].Floor)));

        // Past a Floor not yet built, from the next Floor of the run.
        var (three, onThree) = Begin(1, content, 3);
        var below = three.Plan.Rooms.Where(r => r.Index != three.Plan.Start && r.Index != three.Plan.Exit).ToList();
        Assert.All(below, r => Assert.All(onThree.Roster(r.Index), k => Assert.Equal(content.NextFloor(3), content.Enemies[k].Floor)));
        Assert.Contains(below, r => onThree.Roster(r.Index).Count > 0);

        var (_, last) = Begin(1, content, content.LastFloor);
        Assert.All(plan.Rooms, r => Assert.Null(last.StruckBy(r.Index)));

        // With the Health of the Floor they come from: a quarter more.
        using var host = new SimulationHost(new FloorScene(1, content, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        WalkIntoFirstGuardedRoom(host, scene);
        Assert.All(Bodies(scene.World), b => Assert.Equal(content.Enemies[b.Enemy.Kind].Health * 125 / 100, b.Health.Max));
    }

    [Fact]
    public void The_horde_sends_two_more_waves_as_each_is_slain_and_only_then_opens_the_room()
    {
        using var host = new SimulationHost(new FloorScene(1, Only(Calamity.Horde), deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var room = WalkIntoFirstGuardedRoom(host, scene);
        host.Run(EncounterSystem.SpawnTicks);

        for (var wave = 2; wave >= 0; wave--)
        {
            Assert.Equal(wave, scene.Encounters.WavesLeft(room));
            Assert.InRange(Bodies(scene.World).Count, 3, EncounterSystem.MostEnemies);
            SlayAll(scene.World);
            host.Step();
            Assert.Equal(wave > 0, scene.Floor.IsGuarded(room));
            if (wave > 0)
            {
                Assert.All(scene.Floor.Plan.Rooms[room].Doors, d => Assert.Equal(DoorState.Locked, scene.Floor.DoorAt(d)));
                Assert.Equal(scene.Encounters.Roster(room).Count, Bodies(scene.World).Count);
                Assert.All(Bodies(scene.World), b => Assert.False(b.Enemy.Active));
                host.Run(EncounterSystem.SpawnTicks);
            }
        }

        Assert.Empty(Bodies(scene.World));
    }

    [Fact]
    public void Rain_of_fire_throws_burning_oil_at_the_wizards_feet_while_the_fight_lasts()
    {
        var content = Only(Calamity.RainOfFire);
        var rain = content.Calamities.Get(new NamespacedId(NamespacedId.Base, Calamity.RainOfFire));
        using var host = new SimulationHost(new FloorScene(1, content, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        WalkIntoFirstGuardedRoom(host, scene);
        host.Run(rain.BarrageEvery - 2);
        Assert.Empty(Thrown(scene.World));

        host.Step();
        var thrown = Thrown(scene.World);
        Assert.Equal(rain.Barrage!.Value.Count, thrown.Count);
        Assert.Contains(thrown, lob => (lob.ToX, lob.ToY) == (scene.WizardPosition.X, scene.WizardPosition.Y));
        Assert.All(thrown, lob => Assert.Equal((MaterialId.Oil, rain.Barrage.Value.Damage), (lob.Material, lob.Damage)));

        host.Run(EncounterSystem.SpawnTicks);
        SlayAll(scene.World);
        host.Run(rain.Barrage.Value.Flight + 1);
        Assert.Empty(Thrown(scene.World));
        host.Run(rain.BarrageEvery * 2);
        Assert.Empty(Thrown(scene.World));
    }

    [Fact]
    public void A_floor_fought_through_a_calamity_is_the_same_on_any_worker_count()
    {
        var content = Only(Calamity.RainOfFire);
        using var one = new SimulationHost(new FloorScene(2, content, workers: 1, deck: BaseSpells.StartingDeck));
        using var four = new SimulationHost(new FloorScene(2, content, workers: 4, deck: BaseSpells.StartingDeck));
        var (a, b) = ((FloorScene)one.Scene, (FloorScene)four.Scene);
        var (pilotA, pilotB) = (new FloorPilot(), new FloorPilot());
        for (var i = 0; i < 1500; i++)
        {
            one.Step(pilotA.Next(a.Floor, a.World, a.WizardPosition));
            four.Step(pilotB.Next(b.Floor, b.World, b.WizardPosition));
        }

        Assert.True(a.Slain > 0, "The run reached a fight.");
        Assert.Equal(one.StateHash(), four.StateHash());
    }

    /// <summary>The base game with <paramref name="name"/> the only Calamity, sure to strike wherever it may.</summary>
    private static Content Only(string name) => new ContentBuilder().Add("only-calamity", new OnlyCalamity(name)).Build();

    private static (Floor Floor, EncounterSystem Encounters) Begin(ulong seed, Content content, int depth)
    {
        var floor = new Floor(FloorPlan.Generate(seed, content, depth), depth);
        using var layer = new MaterialLayer(1);
        var encounters = new EncounterSystem(default, layer, Rng.Stream(seed, "enemies.encounters"), calamities: Rng.Stream(seed, "enemies.calamities"));
        encounters.Begin(floor, content);
        return (floor, encounters);
    }

    /// <summary>Walks from the start Room into its first neighbor, not fighting, until that Room's enemies spawn; returns the Room.</summary>
    private static int WalkIntoFirstGuardedRoom(SimulationHost host, FloorScene scene)
    {
        var plan = scene.Floor.Plan;
        var room = plan.Beyond(plan.Rooms[plan.Start].Doors[0]);
        var route = FloorRoute.Between(plan, plan.Start, room);
        while (!scene.Encounters.HasSpawned(room))
        {
            Assert.True(host.Tick < 3000, $"No enemies spawned in Room {room}.");
            host.Step(route.Next(scene.WizardPosition));
        }

        return room;
    }

    private static void SlayAll(World world)
    {
        foreach (ref var chunk in world.Query(Enemies))
        {
            var healths = chunk.GetSpan<Health>();
            var enemies = chunk.GetSpan<Enemy>();
            for (var i = 0; i < chunk.Count; i++)
            {
                // Past its spawn Telegraph, so the Health System slays it on the next tick.
                healths[i].Points = 0;
                enemies[i].Phase = Math.Max(enemies[i].Phase, EnemyBrain.Start);
            }
        }
    }

    private static List<(Enemy Enemy, Health Health)> Bodies(World world)
    {
        var all = new List<(Enemy, Health)>();
        world.Query(Enemies, (ref Enemy enemy, ref Health health) => all.Add((enemy, health)));
        return all;
    }

    private static List<Lob> Thrown(World world)
    {
        var all = new List<Lob>();
        world.Query(Lobs, (ref Lob lob) => all.Add(lob));
        return all;
    }

    private sealed class OnlyCalamity(string name) : IMod
    {
        public void Register(ModBuilder builder)
        {
            var calamities = builder.Content.Calamities;
            foreach (var calamity in calamities.All.ToList())
            {
                if (calamity.Id.Name == name)
                {
                    calamities.Replace(calamity with { Odds = 1000 });
                }
                else
                {
                    calamities.Exclude(calamity.Id);
                }
            }
        }
    }
}
