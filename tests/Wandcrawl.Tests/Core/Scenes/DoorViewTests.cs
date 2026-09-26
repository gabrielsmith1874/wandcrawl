using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Tests.Core.Scenes;

public class DoorViewTests
{
    private const int Gone = SpriteNames.GateFrames;

    [Fact]
    public void A_gate_slides_open_from_the_tick_its_slab_goes_and_then_is_gone()
    {
        var frames = Enumerable.Range(0, DoorView.SlideTicks + 1).Select(age => DoorView.Frame(open: true, age)).ToList();

        Assert.InRange(frames[0], 1, Gone - 1);
        Assert.Equal(frames.Order(), frames);
        Assert.Equal(Gone, frames[^1]);
        Assert.Equal(Gone - 1, frames.Distinct().Count(f => f < Gone));
        Assert.Equal(Gone, DoorView.Frame(open: true, long.MaxValue / 2));
    }

    [Fact]
    public void A_gate_slides_shut_from_the_tick_its_slab_comes_and_rests_shut()
    {
        var frames = Enumerable.Range(0, DoorView.SlideTicks + 1).Select(age => DoorView.Frame(open: false, age)).ToList();

        Assert.InRange(frames[0], 1, Gone - 1);
        Assert.Equal(frames.OrderDescending(), frames);
        Assert.Equal(0, frames[^1]);
        Assert.All(frames[..^1], f => Assert.NotEqual(0, f));
        Assert.Equal(0, DoorView.Frame(open: false, long.MaxValue / 2));
    }

    [Theory]
    [InlineData(DoorState.Closed, DoorState.Open, true)]
    [InlineData(DoorState.Open, DoorState.Locked, true)]
    [InlineData(DoorState.Locked, DoorState.Open, true)]
    [InlineData(DoorState.Closed, DoorState.Locked, false)]
    [InlineData(DoorState.Open, DoorState.Open, false)]
    public void Only_a_door_whose_slab_moves_slides(DoorState before, DoorState now, bool moves) =>
        Assert.Equal(moves, DoorView.Moves(before, now));

    [Fact]
    public void A_door_slides_open_as_the_wizard_comes_up_and_shut_under_the_lock_with_dust_each_way()
    {
        var chunks = new FloorChunks(1, Content.Base);
        var plan = chunks.Plan(1);
        using var layer = new MaterialLayer(1, new MaterialLayerOptions { ActiveWidth = 1024, ActiveHeight = 768 }, chunks);
        var (x, y) = plan.ShapeOf(plan.Start).Center;
        layer.SetFocus(x, y);
        var floor = new Floor(plan, 1);
        floor.Update(layer, x, y);
        var effects = new Effects(1);
        var view = new DoorView(PlaceholderAtlas.Create(), effects);
        var doors = plan.Rooms[plan.Start].Doors;
        var door = doors[0];
        DoorState[] Now() => [.. Enumerable.Range(0, plan.Doors.Count).Select(floor.DoorAt)];

        Assert.All(doors, d => Assert.Equal(0, view.FrameOf(floor, d, 0)));

        var before = Now();
        var (dx, dy) = plan.Doors[door].Center;
        floor.Update(layer, dx, dy);
        view.Step(floor, before, 10);

        Assert.Equal(DoorState.Open, floor.DoorAt(door));
        Assert.InRange(view.FrameOf(floor, door, 10), 1, Gone - 1);
        Assert.True(effects.Count > 0, "no dust where the leaves went into the walls");
        Assert.Equal(Gone, view.FrameOf(floor, door, 10 + DoorView.SlideTicks));

        effects.Clear();
        floor.Guard(plan.Start);
        before = Now();
        floor.Update(layer, x, y);
        view.Step(floor, before, 30);

        Assert.All(doors, d => Assert.Equal(DoorState.Locked, floor.DoorAt(d)));
        Assert.InRange(view.FrameOf(floor, door, 30), 1, Gone - 1);
        Assert.All(doors.Where(d => d != door), d => Assert.Equal(0, view.FrameOf(floor, d, 30)));
        Assert.Equal(0, effects.Count);

        view.Step(floor, Now(), 30 + DoorView.SlideTicks);
        Assert.Equal(0, view.FrameOf(floor, door, 30 + DoorView.SlideTicks));
        Assert.True(effects.Count > 0, "no dust where the leaves met");

        Assert.Equal(0, view.FrameOf(new Floor(plan, 1), door, 30));
    }
}
