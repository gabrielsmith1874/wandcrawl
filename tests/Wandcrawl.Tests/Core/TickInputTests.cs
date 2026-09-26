using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core;

public class TickInputTests
{
    [Fact]
    public void WithoutEdges_keeps_held_state_movement_and_pointer()
    {
        var input = new TickInput(-127, 64, 300, 12, InputActions.Confirm | InputActions.Pause | InputActions.PointerPressed | InputActions.PointerReleased | InputActions.PointerHeld);

        Assert.Equal(new TickInput(-127, 64, 300, 12, InputActions.PointerHeld), input.WithoutEdges());
    }

    [Fact]
    public void Has_requires_every_named_action()
    {
        var input = new TickInput(0, 0, 0, 0, InputActions.PointerHeld);

        Assert.True(input.Has(InputActions.PointerHeld));
        Assert.False(input.Has(InputActions.PointerHeld | InputActions.PointerPressed));
        Assert.False(default(TickInput).Has(InputActions.Confirm));
    }

    [Fact]
    public void Time_scale_rejects_negative_percent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TimeScale(-1));
        Assert.True(TimeScale.Slowed.Percent < TimeScale.Normal.Percent);
    }
}
