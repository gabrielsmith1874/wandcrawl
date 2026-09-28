using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Enemies;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Floors;

public class FloorSceneTests
{
    private static readonly QueryDescription Breakables = new QueryDescription().WithAll<Breakable, Position>();

    private static List<(int X, int Y)> Planned(FloorChunks chunks, int depth) =>
        [.. chunks.Structures(depth).OfType<RoomScript>().SelectMany(r => r.Breakables.Select(b => (b.X, b.Y)))];

    [Fact]
    public void The_wizard_starts_on_open_floor_in_the_middle_of_the_start_room()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        var at = scene.WizardPosition;

        Assert.True(Body.Fits(scene.Layer, at, WizardSystem.Radius));
        Assert.Equal(plan.Start, plan.RoomAt(at.CellX, at.CellY));
        Assert.True(plan.ShapeOf(plan.Start).Inside.Contains(at.CellX, at.CellY));
    }

    [Fact]
    public void The_wizard_has_haste_where_no_fight_is_on_loses_it_in_one_and_gets_it_back_once_the_room_is_cleared()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1));
        var scene = (FloorScene)host.Scene;
        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm));
        var east = new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.None);
        for (var i = 0; i < 10; i++)
        {
            host.Step(east);
        }

        var from = scene.WizardPosition.X;
        for (var i = 0; i < 10; i++)
        {
            host.Step(east);
        }

        Assert.True(scene.WizardPosition.X - from > 10 * WizardSystem.Speed, $"{scene.WizardPosition.X - from} sub-Cells in 10 ticks.");
        Assert.True(scene.Hasted);

        var pilot = new FloorPilot();
        while (!scene.Encounters.HasSpawned(scene.Floor.Current < 0 ? 0 : scene.Floor.Current) || scene.Floor.Current == scene.Floor.Plan.Start)
        {
            Assert.True(host.Tick < 20_000, "No fight began.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        Assert.False(scene.Hasted);

        var room = scene.Floor.Current;
        while (scene.Floor.IsGuarded(room))
        {
            Assert.True(host.Tick < 20_000, $"Room {room} was never cleared.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        Assert.True(scene.Hasted);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void Fighting_through_to_the_exit_stairs_clears_the_floor_and_the_next_floor_starts_in_its_start_room(ulong seed)
    {
        using var host = new SimulationHost(new FloorScene(seed, Content.Base, deck: TestDecks.Fighting));
        var scene = (FloorScene)host.Scene;
        var first = scene.Floor.Plan;
        var pilot = new FloorPilot();

        while (scene.Cleared == 0)
        {
            Assert.True(host.Tick < 20_000, $"The run to the exit stuck at {scene.WizardPosition}.");
            Assert.False(scene.Over, $"The Wizard died in Room {scene.Floor.Current} after {host.Tick} ticks.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        var rooms = FloorRoute.Between(first, first.Start, first.Exit).Points.Select(p => first.RoomAt(p.X, p.Y)).Where(r => r >= 0).Distinct().ToList();
        Assert.All(rooms, r => Assert.True(scene.Floor.IsDiscovered(r) && !scene.Floor.IsGuarded(r)));
        Assert.True(scene.Slain >= 3 * (rooms.Count - 2), $"{scene.Slain} slain in {rooms.Count} Rooms.");
        var stood = scene.WizardPosition;
        scene.World.Get<Purse>(EncounterTests.Wizard(scene.World)) = new Purse(77);
        host.Run(FloorScene.ClearedTicks - 1);
        Assert.Equal(1, scene.Floor.Depth);
        Assert.Equal(stood, scene.WizardPosition);

        host.Step();
        var next = scene.Floor.Plan;
        var at = scene.WizardPosition;
        Assert.Equal((2, 0), (scene.Floor.Depth, scene.Cleared));
        Assert.NotEqual(first.Seed, next.Seed);
        Assert.Equal(next.Start, next.RoomAt(at.CellX, at.CellY));
        Assert.True(Body.Fits(scene.Layer, at, WizardSystem.Radius));
        Assert.Equal(FloorScene.WizardHealth, scene.Health.Points);
        Assert.Equal(Planned(new FloorChunks(seed, Content.Base), 2).Count, scene.World.CountEntities(Breakables));

        // Gold is kept for the run; the Coins left lying stay behind on the Floor above.
        Assert.Equal(77, scene.Gold);
        Assert.Equal(0, scene.World.CountEntities(CoinSystem.Lying));
    }

    [Fact]
    public void A_floor_stands_the_breakables_its_rooms_place_and_none_in_the_boss_room()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        var standing = new List<(int X, int Y)>();
        scene.World.Query(Breakables, (ref Position at) => standing.Add((at.CellX, at.CellY)));

        Assert.Equal(Planned(new FloorChunks(1, Content.Base), 1).Order(), standing.Order());
        Assert.True(standing.Select(b => plan.RoomAt(b.X, b.Y)).Distinct().Count() >= plan.Rooms.Count / 2);
        Assert.DoesNotContain(standing, b => plan.RoomAt(b.X, b.Y) == plan.Exit);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(2UL)]
    [InlineData(3UL)]
    public void Fighting_down_to_the_foot_of_the_last_floors_stairs_wins_the_run_and_a_press_asks_for_the_next(ulong seed)
    {
        using var host = new SimulationHost(new FloorScene(seed, Content.Base, deck: TestDecks.Fighting));
        var scene = (FloorScene)host.Scene;
        var pilot = new FloorPilot(kinds: Content.Base.Enemies);

        while (!scene.Over)
        {
            Assert.True(host.Tick < 50_000, $"The run stuck on Floor {scene.Floor.Depth} at {scene.WizardPosition}.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        Assert.True(scene.Won, $"The Wizard died in Room {scene.Floor.Current} of Floor {scene.Floor.Depth}.");
        Assert.Equal((Content.Base.LastFloor, 0), (scene.Floor.Depth, scene.Cleared));

        var at = scene.WizardPosition;
        var press = new TickInput(0, 0, 0, 0, InputActions.Confirm);
        for (var i = 0; i < FloorScene.GameOverTicks; i++)
        {
            host.Step(press);
        }

        Assert.Equal(HubScene.Name, scene.NextScene);
        Assert.Equal((Content.Base.LastFloor, at), (scene.Floor.Depth, scene.WizardPosition));
    }

    [Fact]
    public void In_a_room_the_camera_follows_the_wizard_and_never_stops_at_its_walls()
    {
        using var host = new SimulationHost(new FloorScene(3, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var frame = Framebuffer.CreateWorld();
        for (var i = 0; i < 180; i++)
        {
            host.Step(TickInput.Idle with { MoveX = -TickInput.MoveMax, MoveY = -TickInput.MoveMax });
        }

        host.Render(frame);

        Assert.True(scene.Floor.Plan.RoomAt(scene.WizardPosition.CellX, scene.WizardPosition.CellY) >= 0);
        Assert.Equal((scene.WizardPosition.CellX - (frame.Width / 2), scene.WizardPosition.CellY - (frame.Height / 2)), (scene.View.Left, scene.View.Top));
    }

    [Fact]
    public void In_a_passage_the_camera_follows_the_wizard()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        var route = FloorRoute.Between(plan, plan.Start, plan.Beyond(plan.Rooms[plan.Start].Doors[0]));
        var frame = Framebuffer.CreateWorld();
        while (plan.RoomAt(scene.WizardPosition.CellX, scene.WizardPosition.CellY) >= 0 || host.Tick < 10)
        {
            host.Step(route.Next(scene.WizardPosition));
        }

        host.Render(frame);

        Assert.Equal((scene.WizardPosition.CellX - (frame.Width / 2), scene.WizardPosition.CellY - (frame.Height / 2)), (scene.View.Left, scene.View.Top));
    }

    [Fact]
    public void Presenting_a_frame_marks_the_minimap_the_hearts_and_the_wands_corner_still_and_changes_no_state()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(FloorScene.Name, 1, TestArt.Atlas));
        var scene = (FloorScene)host.Scene;
        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm));

        // The interface shows once the view has opened on the Arrival.
        host.Run(StairsView.OpenTicks);
        host.Step(new TickInput(TickInput.MoveMax, 0, 0, 0, InputActions.None));
        var hash = host.StateHash();
        var frame = Framebuffer.CreateWorld();

        scene.Present(frame, 0, 0, 128);

        Assert.Equal(hash, host.StateHash());
        Assert.Equal(255, frame[frame.Width - 10, 10].A);
        Assert.Equal(255, frame[10, 10].A);
        Assert.Equal(255, frame[10, frame.Height - 10].A);
        Assert.Equal(0, frame[frame.Width / 2, frame.Height - 10].A);
        Assert.Equal(0, frame[frame.Width - 10, frame.Height - 10].A);
    }

    [Fact]
    public void The_same_seed_and_inputs_give_the_same_floor_on_any_worker_count()
    {
        using var one = new SimulationHost(new FloorScene(4, Content.Base, workers: 1, deck: BaseSpells.StartingDeck));
        using var four = new SimulationHost(new FloorScene(4, Content.Base, workers: 4, deck: BaseSpells.StartingDeck));
        for (var i = 0; i < 240; i++)
        {
            var input = new TickInput((sbyte)((i * 53 % 255) - 127), (sbyte)((i * 29 % 255) - 127), 0, 0, InputActions.None);
            one.Step(input);
            four.Step(input);
            Assert.Equal(one.StateHash(), four.StateHash());
        }
    }
}
