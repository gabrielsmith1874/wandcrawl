using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Tests.Core.Rendering;

/// <summary>How a flame's light wavers: within bounds, smooth from tick to tick, the same every time, and out of step with other flames.</summary>
public class FlameLightTests
{
    private const int Ticks = 3600;

    [Fact]
    public void A_flame_wavers_widely_about_its_mean_and_stays_within_bounds()
    {
        var strengths = Enumerable.Range(0, Ticks).Select(t => FlameLight.Strength(7, t)).ToArray();

        Assert.All(strengths, s => Assert.InRange(s, FlameLight.Least, FlameLight.Most));
        Assert.InRange(strengths.Average(), 216, 296);
        Assert.True(strengths.Max() - strengths.Min() > 192, $"The flame wavers only from {strengths.Min()} to {strengths.Max()}.");
    }

    [Fact]
    public void A_flame_changes_smoothly_from_tick_to_tick()
    {
        for (var t = 1; t < Ticks; t++)
        {
            var step = Math.Abs(FlameLight.Strength(7, t) - FlameLight.Strength(7, t - 1));
            Assert.True(step <= 96, $"The flame jumps {step} at tick {t}.");
        }
    }

    [Fact]
    public void A_flame_wavers_the_same_every_time_and_out_of_step_with_another()
    {
        var steps = Enumerable.Range(0, Ticks).Select(t => (First: FlameLight.Strength(7, t), Again: FlameLight.Strength(7, t), Other: FlameLight.Strength(8, t))).ToArray();

        Assert.All(steps, s => Assert.Equal(s.First, s.Again));
        Assert.True(steps.Count(s => Math.Abs(s.First - s.Other) > 32) > Ticks / 2, "Two flames flicker in step.");
    }

    [Fact]
    public void A_flame_burns_deeper_as_it_dims_and_keeps_its_color_at_full()
    {
        var fire = new Rgba32(255, 150, 60);

        Assert.Equal(fire, FlameLight.Color(fire, 256));
        Assert.Equal(fire, FlameLight.Color(fire, FlameLight.Most));
        var dim = FlameLight.Color(fire, FlameLight.Least);
        Assert.Equal(fire.R, dim.R);
        Assert.True(dim.G < fire.G && dim.B < fire.B, $"A dimmed flame is {dim}.");
    }
}
