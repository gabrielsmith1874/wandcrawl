using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core.Rendering;

public class MotionTests
{
    private static readonly Position Start = Position.FromCells(10, 20);
    private static readonly Position End = Position.FromCells(14, 18);

    [Fact]
    public void An_entity_is_drawn_part_of_the_way_from_before_the_tick_to_now()
    {
        using var run = new Run(1, Content.Base);
        var entity = run.World.Create(Start);
        var motion = new Motion();
        motion.Capture(run.World);
        run.World.Set(entity, End);

        Assert.Equal(Start, motion.At(entity, End, 0));
        Assert.Equal(Position.FromCells(12, 19), motion.At(entity, End, Motion.Full / 2));
        Assert.Equal(End, motion.At(entity, End, Motion.Full));
    }

    [Fact]
    public void Blending_stays_between_the_two_positions_and_never_goes_back()
    {
        using var run = new Run(1, Content.Base);
        var entity = run.World.Create(Start);
        var motion = new Motion();
        motion.Capture(run.World);

        var xs = Enumerable.Range(0, Motion.Full + 1).Select(b => motion.At(entity, End, b).X).ToList();

        Assert.All(xs, x => Assert.InRange(x, Start.X, End.X));
        Assert.Equal(xs.Order(), xs);
    }

    [Fact]
    public void An_entity_holding_still_through_a_tick_is_drawn_still()
    {
        using var run = new Run(1, Content.Base);
        var entity = run.World.Create(Start);
        var motion = new Motion();
        motion.Capture(run.World);
        run.World.Set(entity, End);
        motion.Capture(run.World);

        Assert.Equal(End, motion.At(entity, End, 0));
    }

    [Fact]
    public void New_entities_and_jumps_are_drawn_where_they_are()
    {
        using var run = new Run(1, Content.Base);
        var jumper = run.World.Create(Start);
        var motion = new Motion();
        motion.Capture(run.World);
        var born = run.World.Create(End);
        var far = Position.FromCells(10 + Motion.MaxBlendCells + 1, 20);

        Assert.Equal(End, motion.At(born, End, 0));
        Assert.Equal(far, motion.At(jumper, far, 0));
    }

    [Fact]
    public void A_recycled_entity_id_does_not_blend_from_the_one_before()
    {
        using var run = new Run(1, Content.Base);
        var gone = run.World.Create(Start);
        var motion = new Motion();
        motion.Capture(run.World);
        run.World.Destroy(gone);
        var reborn = run.World.Create(End);

        Assert.Equal(gone.Id, reborn.Id);
        Assert.Equal(End, motion.At(reborn, End, 0));
    }
}
