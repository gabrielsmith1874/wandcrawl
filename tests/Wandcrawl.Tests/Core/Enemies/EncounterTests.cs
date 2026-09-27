using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Materials;

namespace Wandcrawl.Tests.Core.Enemies;

public class EncounterTests
{
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void The_start_room_and_the_shop_are_safe_the_exit_room_holds_the_boss_and_every_other_room_holds_an_encounter(ulong seed)
    {
        using var scene = new FloorScene(seed, Content.Base, deck: BaseSpells.StartingDeck);
        var plan = scene.Floor.Plan;

        foreach (var room in plan.Rooms.Where(r => r.Index != plan.Exit))
        {
            var safe = room.Index == plan.Start || room.Index == plan.Shop;
            Assert.Equal(!safe, scene.Floor.IsGuarded(room.Index));
            Assert.InRange(scene.Encounters.Roster(room.Index).Count, safe ? 0 : 3, safe ? 0 : 8);
        }

        Assert.True(scene.Floor.IsGuarded(plan.Exit));
        Assert.True(Content.Base.Enemies[Assert.Single(scene.Encounters.Roster(plan.Exit))].IsBoss);
    }

    [Fact]
    public void Entering_a_guarded_room_locks_its_doors_and_spawns_its_enemies_behind_a_telegraph_at_open_cells_away_from_the_wizard()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var room = WalkIntoFirstGuardedRoom(host, scene);
        var plan = scene.Floor.Plan;

        Assert.All(plan.Rooms[room].Doors, d => Assert.Equal(DoorState.Locked, scene.Floor.DoorAt(d)));
        var spawned = Bodies(scene.World);
        Assert.Equal(scene.Encounters.Roster(room).Select(k => k.Index).Order(), spawned.Select(b => b.Enemy.Kind.Index).Order());
        var wizard = scene.WizardPosition;
        foreach (var (at, enemy) in spawned)
        {
            Assert.False(enemy.Active);
            Assert.Equal(room, enemy.Room);
            Assert.True(plan.Rooms[room].Inside.Contains(at.CellX, at.CellY));
            Assert.True(Body.Fits(scene.Layer, at, Content.Base.Enemies[enemy.Kind].Radius));
            Assert.False(Near(at, wizard, EncounterSystem.Clearance - 4), $"An enemy spawned at {at}, too near the Wizard at {wizard}.");
            Assert.True(scene.Layer.TryGetCell(at.CellX, at.CellY, out var cell) && FootingCatalog.Of(cell).SpeedPercent == 100 && cell.Material != MaterialId.Fire);
        }

        host.Run(EncounterSystem.SpawnTicks);
        Assert.All(Bodies(scene.World), b => Assert.True(b.Enemy.Active));
    }

    [Fact]
    public void Slaying_the_last_enemy_opens_the_doors_gives_back_health_and_the_room_stays_cleared()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var room = WalkIntoFirstGuardedRoom(host, scene);
        host.Run(EncounterSystem.SpawnTicks);
        ref var health = ref scene.World.Get<Health>(Wizard(scene.World));
        health.Points = 5;
        foreach (ref var chunk in scene.World.Query(Enemies))
        {
            foreach (ref var body in chunk.GetSpan<Health>()[..chunk.Count])
            {
                body.Points = 0;
            }
        }

        host.Step();

        Assert.Equal(scene.Encounters.Roster(room).Count, scene.Slain);
        Assert.False(scene.Floor.IsGuarded(room));
        Assert.All(scene.Floor.Plan.Rooms[room].Doors, d => Assert.Equal(DoorState.Open, scene.Floor.DoorAt(d)));
        Assert.Equal(5 + EncounterSystem.ClearHeal, scene.Health.Points);

        // Out through the Door it came in by, and back to the middle: nothing spawns again.
        var plan = scene.Floor.Plan;
        var back = FloorRoute.Between(plan, room, plan.Start);
        for (var i = 0; i < 400; i++)
        {
            host.Step(back.Next(scene.WizardPosition));
        }

        var again = FloorRoute.Between(plan, plan.Start, room);
        while (!again.Done)
        {
            Assert.True(host.Tick < 5000, "The walk back into the Room stuck.");
            host.Step(again.Next(scene.WizardPosition));
        }

        Assert.Empty(Bodies(scene.World));
        Assert.All(plan.Rooms[room].Doors, d => Assert.NotEqual(DoorState.Locked, scene.Floor.DoorAt(d)));
    }

    [Fact]
    public void When_the_wizard_dies_the_world_holds_still_and_a_press_after_the_game_over_screen_asks_for_the_next_run()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        host.Step();
        scene.World.Get<Health>(Wizard(scene.World)).Points = 0;
        host.Step();
        Assert.True(scene.Over);

        var (at, hash) = (scene.WizardPosition, scene.Layer.Hash());
        var press = new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.Confirm);
        for (var i = 0; i < FloorScene.GameOverTicks - 2; i++)
        {
            host.Step(press);
            Assert.False(scene.RestartRequested);
        }

        host.Step(new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.Cast));
        Assert.False(scene.RestartRequested);
        host.Step(press);
        Assert.True(scene.RestartRequested);
        Assert.Equal((at, hash), (scene.WizardPosition, scene.Layer.Hash()));
    }

    [Fact]
    public void Space_mashed_to_dodge_does_not_restart_from_the_game_over_screen_but_enter_does()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        host.Step();
        scene.World.Get<Health>(Wizard(scene.World)).Points = 0;
        host.Step();
        host.Run(FloorScene.GameOverTicks);

        // Space sends both a confirm and a dodge.
        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm | InputActions.Dodge));
        Assert.False(scene.RestartRequested);
        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm));
        Assert.True(scene.RestartRequested);
    }

    [Fact]
    public void The_session_starts_the_next_run_on_a_new_seed_when_the_scene_asks()
    {
        using var session = new PlaySession(new MemorySettingsStore(), new Settings(), FloorScene.Name, 7, Content.Base);
        session.AdvanceFrame(new TickInput(0, 0, 0, 0, InputActions.Confirm));
        var scene = (FloorScene)session.Scene;
        scene.World.Get<Health>(Wizard(scene.World)).Points = 0;
        for (var i = 0; i <= FloorScene.GameOverTicks; i++)
        {
            session.AdvanceFrame(default);
        }

        Assert.Same(scene, session.Scene);
        session.AdvanceFrame(new TickInput(0, 0, 0, 0, InputActions.PointerPressed));

        Assert.Equal(8UL, session.Seed);
        Assert.NotSame(scene, session.Scene);
        Assert.False(((FloorScene)session.Scene).Over);
        Assert.True(((FloorScene)session.Scene).Choice.IsOpen);
    }

    [Fact]
    public void A_fight_is_the_same_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(2, Content.Base, workers: 1, deck: BaseSpells.StartingDeck));
        using var four = new SimulationHost(new FloorScene(2, Content.Base, workers: 4, deck: BaseSpells.StartingDeck));
        var (a, b) = ((FloorScene)one.Scene, (FloorScene)four.Scene);
        var (pilotA, pilotB) = (new FloorPilot(), new FloorPilot());
        for (var i = 0; i < 1500; i++)
        {
            one.Step(pilotA.Next(a.Floor, a.World, a.WizardPosition));
            four.Step(pilotB.Next(b.Floor, b.World, b.WizardPosition));
            if (i % 50 == 0)
            {
                Assert.Equal(one.StateHash(), four.StateHash());
            }
        }

        Assert.True(a.Slain > 0, "The run reached a fight.");
        Assert.Equal(one.StateHash(), four.StateHash());
    }

    /// <summary>Walks from the start Room into its first neighbor, not fighting, until that Room's enemies spawn; returns the Room.</summary>
    internal static int WalkIntoFirstGuardedRoom(SimulationHost host, FloorScene scene)
    {
        var plan = scene.Floor.Plan;
        var room = FirstGuarded(scene.Floor);
        var route = FloorRoute.Between(plan, plan.Start, room);
        while (!scene.Encounters.HasSpawned(room))
        {
            Assert.True(host.Tick < 3000, $"No enemies spawned in Room {room}.");
            host.Step(route.Next(scene.WizardPosition));
        }

        return room;
    }

    private static List<(Position At, Enemy Enemy)> Bodies(World world)
    {
        var all = new List<(Position, Enemy)>();
        world.Query(Enemies, (ref Position at, ref Enemy enemy) => all.Add((at, enemy)));
        return all;
    }

    /// <summary>The guarded Room, not the exit, found first going out from the start through Rooms that are not guarded, such as the shop.</summary>
    private static int FirstGuarded(Floor floor)
    {
        var plan = floor.Plan;
        var seen = new HashSet<int> { plan.Start };
        var queue = new Queue<int>([plan.Start]);
        while (queue.TryDequeue(out var at))
        {
            foreach (var next in plan.Rooms[at].Doors.Select(plan.Beyond).Where(seen.Add))
            {
                if (floor.IsGuarded(next) && next != plan.Exit)
                {
                    return next;
                }

                if (!floor.IsGuarded(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        throw new InvalidOperationException("No guarded Room is reachable through Rooms that are not.");
    }

    internal static Entity Wizard(World world)
    {
        var found = new List<Entity>();
        world.Query(new QueryDescription().WithAll<Wizard>(), entity => found.Add(entity));
        return Assert.Single(found);
    }

    private static bool Near(Position a, Position b, int cells)
    {
        long dx = a.CellX - b.CellX, dy = a.CellY - b.CellY;
        return (dx * dx) + (dy * dy) < (long)cells * cells;
    }
}
