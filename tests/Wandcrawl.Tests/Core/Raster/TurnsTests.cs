using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core.Raster;

public class TurnsTests
{
    [Fact]
    public void Sine_and_cosine_match_the_library_closely_all_the_way_round()
    {
        for (var angle = -Turns.Whole; angle <= 2 * Turns.Whole; angle += 7)
        {
            var radians = angle * 2 * Math.PI / Turns.Whole;
            var (sin, cos) = Turns.SinCos(angle);
            Assert.Equal(Math.Sin(radians), sin, 1e-6);
            Assert.Equal(Math.Cos(radians), cos, 1e-6);
        }
    }

    [Fact]
    public void Angles_start_straight_up_and_grow_clockwise()
    {
        Assert.Equal((10, 0), Turns.Around(10, 10, 10, 0));
        Assert.Equal((20, 10), Turns.Around(10, 10, 10, Turns.Whole / 4));
        Assert.Equal((10, 20), Turns.Around(10, 10, 10, Turns.Whole / 2));
        Assert.Equal((0, 10), Turns.Around(10, 10, 10, -Turns.Whole / 4));
    }
}
