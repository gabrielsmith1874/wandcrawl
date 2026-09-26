using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core;

public class RoomSceneTests
{
    private static readonly TickInput East = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);

    [Fact]
    public void The_test_room_is_walled_in_with_a_doorway_north_and_its_props_on_open_floor()
    {
        var room = new TestRoomScript();
        var inside = TestRoomScript.Inside;
        var bounds = TestRoomScript.Bounds;
        var rock = Cell.Bare(MaterialId.Stone, RockChunks.Height);

        for (var x = bounds.Left; x <= bounds.Right; x++)
        {
            var doorway = Math.Abs(x) < TestRoomScript.DoorHalf;
            Assert.Equal(doorway, !FootingCatalog.Of(room.CellAt(x, bounds.Top, rock)).Impassable);
            Assert.True(FootingCatalog.Of(room.CellAt(x, bounds.Bottom, rock)).Impassable);
        }

        for (var y = bounds.Top; y <= bounds.Bottom; y++)
        {
            Assert.True(FootingCatalog.Of(room.CellAt(bounds.Left, y, rock)).Impassable);
            Assert.True(FootingCatalog.Of(room.CellAt(bounds.Right, y, rock)).Impassable);
        }

        Assert.All(TestRoomScript.Fixtures, p => Assert.True(inside.Contains(p.X, p.Y), $"{p} stands outside the floor."));
        Assert.Contains(TestRoomScript.Fixtures, p => p.Kind == PropKind.Brazier);
    }

    [Fact]
    public void The_wizard_starts_on_open_floor_and_walks_where_it_is_told()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var start = room.WizardPosition;

        Assert.True(Body.Fits(room.Layer, start, WizardSystem.Radius));
        for (var i = 0; i < 30; i++)
        {
            host.Step(East);
        }

        Assert.True(room.WizardPosition.X > start.X);
        Assert.Equal(start.Y, room.WizardPosition.Y);
    }

    [Fact]
    public void The_wizard_never_leaves_the_room_however_long_it_walks()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var inside = TestRoomScript.Inside;

        foreach (var (x, y) in new (sbyte, sbyte)[] { (127, 0), (0, 127), (-127, 0), (0, -127), (127, 127) })
        {
            for (var i = 0; i < 700; i++)
            {
                host.Step(new TickInput(x, y, 0, 0, InputActions.None));
            }

            var at = room.WizardPosition;
            Assert.True(inside.Contains(at.CellX, at.CellY) || Math.Abs(at.CellX) < TestRoomScript.DoorHalf, $"The Wizard left the room at ({at.CellX}, {at.CellY}).");
        }
    }

    [Fact]
    public void The_oil_burns_and_the_fire_goes_out_again()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var layer = ((RoomScene)host.Scene).Layer;
        var oil = layer.CountActive(MaterialId.Oil);

        host.Run(300);

        Assert.True(layer.CountActive(MaterialId.Oil) < oil, "No oil burned.");
        host.Run(3000);
        Assert.Equal(0, layer.CountActive(MaterialId.Fire));
    }

    [Fact]
    public void Walking_raises_footsteps_and_the_burning_oil_raises_its_sounds()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var heard = new List<CueEvent>();
        for (var i = 0; i < 120; i++)
        {
            host.Step(East);
            room.Cues.TakeInto(heard);
        }

        Assert.Contains(heard, e => e.Cue is SoundCue.FootstepHard or SoundCue.FootstepSoft or SoundCue.FootstepWet);
        Assert.Contains(heard, e => e.Cue == SoundCue.Ignite);
    }

    [Fact]
    public void Presenting_a_frame_marks_the_wizard_still_and_changes_no_state()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1, TestArt.Atlas));
        var room = (RoomScene)host.Scene;
        host.Step(East);
        var hash = host.StateHash();
        var frame = Framebuffer.CreateWorld();

        room.Present(frame, 0, 0, 128);

        Assert.Equal(hash, host.StateHash());
        Assert.Contains(frame.Pixels.ToArray(), p => p.A == 255);
        Assert.Contains(frame.Pixels.ToArray(), p => p.A == 0);
    }

    [Fact]
    public void The_same_seed_and_inputs_give_the_same_room_on_any_worker_count()
    {
        using var one = new SimulationHost(new RoomScene(4, Content.Base, workers: 1));
        using var four = new SimulationHost(new RoomScene(4, Content.Base, workers: 4));
        for (var i = 0; i < 240; i++)
        {
            var input = new TickInput((sbyte)((i * 53 % 255) - 127), (sbyte)((i * 29 % 255) - 127), 0, 0, InputActions.None);
            one.Step(input);
            four.Step(input);
            Assert.Equal(one.StateHash(), four.StateHash());
        }
    }
}
