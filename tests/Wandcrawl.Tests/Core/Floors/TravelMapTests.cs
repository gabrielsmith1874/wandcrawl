using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Floors;

public class TravelMapTests
{
    private static readonly TickInput Map = new(0, 0, 0, 0, InputActions.Map);

    [Fact]
    public void The_map_refuses_to_open_in_a_fight_and_takes_the_wizard_back_to_a_cleared_room_with_a_click()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var start = scene.Floor.Plan.Start;
        var pilot = new FloorPilot();
        while (!scene.Encounters.HasSpawned(Math.Max(0, scene.Floor.Current)) || scene.Floor.Current == start)
        {
            Assert.True(host.Tick < 20_000, "No fight began.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        var fight = scene.Floor.Current;
        host.Step(Map);
        Assert.False(scene.Map.IsOpen);
        Assert.True(scene.Map.RefusedTicks > 0);

        while (scene.Floor.IsGuarded(fight))
        {
            Assert.True(host.Tick < 20_000, $"Room {fight} was never cleared.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        host.Step(Map);
        Assert.True(scene.Map.IsOpen);
        Assert.Equal(-1, TravelMap.RoomUnder(scene.Floor, 0, 0));
        var stood = scene.WizardPosition;
        host.Run(30);
        Assert.Equal(stood, scene.WizardPosition);

        var (x, y) = TravelMap.OnScreen(scene.Floor, scene.Floor.Plan.ShapeOf(start).Inside).Center;
        Assert.Equal(start, TravelMap.RoomUnder(scene.Floor, x, y));
        host.Step(new TickInput(0, 0, (short)x, (short)y, InputActions.PointerPressed | InputActions.PointerHeld));

        Assert.False(scene.Map.IsOpen);
        Assert.Equal(start, scene.Floor.Current);
        Assert.Equal(start, scene.Floor.Plan.RoomAt(scene.WizardPosition.CellX, scene.WizardPosition.CellY));
        Assert.False(scene.Floor.Reached);
    }

    [Fact]
    public void Keys_step_the_highlight_to_a_room_that_way_and_confirm_travels_there_and_map_closes_it()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var plan = scene.Floor.Plan;
        var pilot = new FloorPilot();
        while (scene.Floor.Current < 0 || scene.Floor.Current == plan.Start || scene.Floor.IsGuarded(scene.Floor.Current) || !scene.Encounters.HasSpawned(scene.Floor.Current))
        {
            Assert.True(host.Tick < 20_000, "No Room was cleared.");
            host.Step(pilot.Next(scene.Floor, scene.World, scene.WizardPosition));
        }

        var cleared = scene.Floor.Current;
        host.Step(Map);
        host.Step(Map);
        Assert.False(scene.Map.IsOpen);

        host.Step(Map);
        var (fx, fy) = plan.ShapeOf(cleared).Center;
        var (sx, sy) = plan.ShapeOf(plan.Start).Center;
        var (dx, dy) = (Math.Sign(sx - fx), Math.Sign(sy - fy));
        var toward = Math.Abs(sx - fx) >= Math.Abs(sy - fy)
            ? new TickInput((sbyte)(dx * TickInput.MoveMax), 0, 0, 0, InputActions.None)
            : new TickInput(0, (sbyte)(dy * TickInput.MoveMax), 0, 0, InputActions.None);
        host.Step(toward);
        host.Step();
        Assert.Equal(plan.Start, scene.Map.Highlight);

        host.Step(new TickInput(0, 0, 0, 0, InputActions.Confirm));
        Assert.Equal(plan.Start, scene.Floor.Current);
    }

    [Fact]
    public void The_map_frames_the_rooms_found_on_screen_and_never_picks_a_guarded_one()
    {
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;
        var floor = scene.Floor;
        host.Step();

        // Only the start is found: it sits in the middle of the view, not where it lies on the Floor.
        var (sx, sy) = TravelMap.OnScreen(floor, floor.Plan.ShapeOf(floor.Plan.Start).Inside).Center;
        Assert.InRange(sx, (Framebuffer.WorldWidth / 2) - 3, (Framebuffer.WorldWidth / 2) + 3);
        Assert.InRange(sy, (Framebuffer.WorldHeight / 2) - 3, (Framebuffer.WorldHeight / 2) + 3);

        var pilot = new FloorPilot();
        var sawGuarded = false;
        while (floor.Plan.Rooms.Count(r => floor.IsDiscovered(r.Index)) < 5)
        {
            Assert.True(host.Tick < 20_000, "Five Rooms were never found.");
            host.Step(pilot.Next(floor, scene.World, scene.WizardPosition));
            foreach (var room in floor.Plan.Rooms.Where(r => floor.IsDiscovered(r.Index)))
            {
                var box = TravelMap.OnScreen(floor, room.Inside);
                Assert.True(box.Left >= 0 && box.Top >= 0 && box.Right < Framebuffer.WorldWidth && box.Bottom < Framebuffer.WorldHeight, $"Room {room.Index} is off screen at {box}.");
                if (floor.IsGuarded(room.Index))
                {
                    sawGuarded = true;
                    Assert.Equal(-1, TravelMap.RoomUnder(floor, box.Center.X, box.Center.Y));
                }
            }
        }

        Assert.True(sawGuarded);
    }

    [Fact]
    public void Travel_sounds_like_the_other_screens()
    {
        var map = new TravelMap();
        using var host = new SimulationHost(new FloorScene(1, Content.Base, deck: BaseSpells.StartingDeck));
        var scene = (FloorScene)host.Scene;

        map.Step(Map, scene.Floor, allowed: false);
        Assert.Equal(SoundCue.Refused, map.Sound);
        map.Step(default, scene.Floor, allowed: true);
        map.Step(Map, scene.Floor, allowed: true);
        Assert.Equal(SoundCue.MenuOpen, map.Sound);
    }
}
