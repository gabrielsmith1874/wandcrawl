using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Tests.Core.Scenes;

public class StairsViewTests
{
    private static readonly Box Stairs = new(100, 200, 139, 231);

    [Fact]
    public void On_the_descent_the_wizard_walks_from_where_it_stood_to_the_middle_under_the_front_rim_and_stays_there()
    {
        var path = Enumerable.Range(0, StairsView.WalkTicks + 10).Select(t => StairsView.Walked(t, 104, 228, Stairs)).ToList();

        Assert.Equal((104, 228), path[0]);
        Assert.Equal((120, Stairs.Bottom + StairsView.WalkBeyond), path[StairsView.WalkTicks]);
        Assert.Equal(path[StairsView.WalkTicks], path[^1]);
        Assert.Equal(path.Select(p => p.Y).Order(), path.Select(p => p.Y));
    }

    [Fact]
    public void The_view_closes_over_the_descent_and_opens_over_the_arrival()
    {
        var closing = Enumerable.Range(0, StairsView.DescentTicks + 10).Select(StairsView.Closing).ToList();
        var opening = Enumerable.Range(0, StairsView.OpenTicks + 10).Select(t => StairsView.Opening(t)).ToList();

        Assert.Equal(256, closing[StairsView.CloseFrom]);
        Assert.Equal(0, closing[StairsView.DescentTicks]);
        Assert.Equal(closing.OrderDescending(), closing);
        Assert.Equal(0, opening[0]);
        Assert.Equal(256, opening[StairsView.OpenTicks]);
        Assert.Equal(opening.Order(), opening);
        Assert.Equal(256, StairsView.Opening(long.MaxValue / 2));
    }

    [Fact]
    public void On_the_arrival_the_wizard_falls_ever_faster_and_lands_on_the_last_tick_of_its_drop()
    {
        var heights = Enumerable.Range(0, StairsView.DropTicks + 1).Select(t => StairsView.Drop(t)).ToList();
        var falls = heights.Zip(heights.Skip(1), (a, b) => a - b).ToList();

        Assert.Equal(StairsView.DropHeight, heights[0]);
        Assert.Equal(0, heights[^1]);
        Assert.All(heights[..^1], h => Assert.True(h > 0));
        Assert.Equal(falls.Order(), falls);
        Assert.Equal(0, StairsView.Drop(long.MaxValue / 2));
    }

    [Fact]
    public void Closing_the_view_blacks_out_all_but_a_circle_round_its_middle_and_nothing_when_open()
    {
        var frame = new Framebuffer(40, 30);
        frame.Clear(Rgba32.White);

        StairsView.CloseView(frame, 20, 15, 256);
        Assert.All(frame.Pixels.ToArray(), p => Assert.Equal(Rgba32.White, p));

        StairsView.CloseView(frame, 20, 15, 256 * 10 / StairsView.OpenRadius);
        Assert.Equal(Rgba32.White, frame[20, 15]);
        Assert.Equal(Rgba32.White, frame[25, 15]);
        Assert.Equal(Rgba32.Black, frame[31, 15]);
        Assert.Equal(Rgba32.Black, frame[0, 0]);

        StairsView.CloseView(frame, 20, 15, 0);
        Assert.All(frame.Pixels.ToArray(), p => Assert.Equal(Rgba32.Black, p));
    }

    [Fact]
    public void The_wizard_lands_once_on_the_last_tick_of_its_drop()
    {
        var floor = new Floor(new FloorChunks(1, Content.Base).Plan(1), 1);
        var view = new StairsView(PlaceholderAtlas.Create(), new Effects(1));

        var landed = Enumerable.Range(0, StairsView.DropTicks * 3).Where(t => view.Step(floor, t, 50, 50)).ToList();

        Assert.Equal([StairsView.DropTicks], landed);
    }

    [Fact]
    public void The_ward_shatters_only_as_the_stairs_of_the_floor_followed_unseal()
    {
        var plan = new FloorChunks(1, Content.Base).Plan(1);
        var floor = new Floor(plan, 1);
        var effects = new Effects(1);
        var view = new StairsView(PlaceholderAtlas.Create(), effects);
        const long Landed = StairsView.DropTicks * 10;

        view.Step(floor, Landed, 0, 0);
        floor.Guard(plan.Exit);
        view.Step(floor, Landed, 0, 0);
        view.Step(floor, Landed, 0, 0);
        Assert.Equal(0, effects.Count);

        floor.Clear(plan.Exit);
        view.Step(floor, Landed, 0, 0);
        Assert.True(effects.Count > 0);

        var next = new Floor(new FloorChunks(1, Content.Base).Plan(2), 2);
        var before = effects.Count;
        view.Step(next, Landed, 0, 0);
        Assert.Equal(before, effects.Count);
    }

    [Fact]
    public void The_steps_show_through_the_stairwell_under_fire_or_once_a_quarter_is_covered_but_not_for_a_few_splashes()
    {
        var steps = new Cell[40];
        Array.Fill(steps, Cell.Bare(MaterialId.Flagstone, 100));
        Assert.False(StairsView.Covered(steps));

        steps.AsSpan(0, 9).Fill(new Cell(MaterialId.Oil, MaterialId.Flagstone, 100, 0));
        Assert.False(StairsView.Covered(steps));

        steps[9] = new Cell(MaterialId.Oil, MaterialId.Flagstone, 100, 0);
        Assert.True(StairsView.Covered(steps));

        Array.Fill(steps, Cell.Bare(MaterialId.Flagstone, 100));
        steps[20] = new Cell(MaterialId.Fire, MaterialId.Flagstone, 100, 0);
        Assert.True(StairsView.Covered(steps));
    }
}
