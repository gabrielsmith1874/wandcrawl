using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core;

public class IntMathTests
{
    [Fact]
    public void Sqrt_is_the_floor_of_the_root_for_every_small_number()
    {
        for (long n = 0; n <= 200_000; n++)
        {
            AssertFloorRoot(n, IntMath.Sqrt(n));
        }
    }

    [Theory]
    [InlineData(46_340L)]
    [InlineData(65_536L)]
    [InlineData(1L << 26)]
    [InlineData(3_037_000_499L)]
    public void Sqrt_is_exact_on_either_side_of_a_square(long root)
    {
        foreach (var n in new[] { (root * root) - 1, root * root, (root * root) + 1 })
        {
            AssertFloorRoot(n, IntMath.Sqrt(n));
        }

        AssertFloorRoot(long.MaxValue, IntMath.Sqrt(long.MaxValue));
    }

    // Below 2^52 a double holds n exactly and its correctly rounded root floors to the same whole,
    // so replacing Math.Sqrt keeps every State Hash.
    [Fact]
    public void Sqrt_agrees_with_the_double_root_over_the_simulation_range()
    {
        var rng = new Rng(7);
        for (var i = 0; i < 100_000; i++)
        {
            var n = (long)(rng.NextUInt64() >> (12 + (i % 40)));
            Assert.Equal((long)Math.Sqrt(n), IntMath.Sqrt(n));
        }
    }

    [Fact]
    public void Sqrt_rejects_a_negative_number()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => IntMath.Sqrt(-1));
    }

    [Fact]
    public void FloorDiv_rounds_toward_negative_infinity_for_every_sign()
    {
        for (var a = -50; a <= 50; a++)
        {
            foreach (var b in new[] { -7, -6, -1, 1, 6, 7 })
            {
                Assert.Equal((int)Math.Floor((double)a / b), IntMath.FloorDiv(a, b));
            }
        }
    }

    [Fact]
    public void Sine_and_cosine_are_within_a_4096th_of_the_library_at_every_angle()
    {
        for (var angle = -Turns.Whole; angle <= 2 * Turns.Whole; angle++)
        {
            var radians = angle * 2 * Math.PI / Turns.Whole;
            var (sin, cos) = IntMath.SinCos(angle);
            Assert.Equal(Math.Sin(radians), (double)sin / IntMath.One, 1.0 / 4096);
            Assert.Equal(Math.Cos(radians), (double)cos / IntMath.One, 1.0 / 4096);
        }
    }

    [Fact]
    public void Sine_is_exact_at_the_quarter_turns()
    {
        Assert.Equal((0, IntMath.One), IntMath.SinCos(0));
        Assert.Equal((IntMath.One, 0), IntMath.SinCos(Turns.Whole / 4));
        Assert.Equal((0, -IntMath.One), IntMath.SinCos(Turns.Whole / 2));
        Assert.Equal((-IntMath.One, 0), IntMath.SinCos(-Turns.Whole / 4));
    }

    // Circles built from the table, such as a body's rim, stay symmetric under quarter turns and mirroring.
    [Fact]
    public void A_quarter_turn_rotates_and_a_negated_angle_mirrors_exactly()
    {
        for (var angle = 0; angle < Turns.Whole; angle++)
        {
            var (sin, cos) = IntMath.SinCos(angle);
            Assert.Equal((cos, -sin), IntMath.SinCos(angle + (Turns.Whole / 4)));
            Assert.Equal((-sin, cos), IntMath.SinCos(-angle));
        }
    }

    [Fact]
    public void Around_starts_straight_up_and_grows_clockwise()
    {
        Assert.Equal((10, 0), IntMath.Around(10, 10, 10, 0));
        Assert.Equal((20, 10), IntMath.Around(10, 10, 10, Turns.Whole / 4));
        Assert.Equal((10, 20), IntMath.Around(10, 10, 10, Turns.Whole / 2));
        Assert.Equal((0, 10), IntMath.Around(10, 10, 10, -Turns.Whole / 4));
    }

    [Theory]
    [InlineData(3L * IntMath.One / 2, 2L)]
    [InlineData(-3L * IntMath.One / 2, -2L)]
    [InlineData((IntMath.One / 2) - 1, 0L)]
    [InlineData(-(IntMath.One / 2) + 1, 0L)]
    public void Unscale_rounds_to_nearest_with_halves_away_from_zero(long value, long expected)
    {
        Assert.Equal(expected, IntMath.Unscale(value));
    }

    [Theory]
    [InlineData(0, -5, 0)]
    [InlineData(5, -5, 512)]
    [InlineData(7, 0, 1024)]
    [InlineData(0, 3, 2048)]
    [InlineData(-9, 0, 3072)]
    [InlineData(-4, -4, 3584)]
    [InlineData(0, 0, 0)]
    public void Angle_measures_from_straight_up_clockwise(int dx, int dy, int expected)
    {
        Assert.Equal(expected, IntMath.Angle(dx, dy));
    }

    [Fact]
    public void Angle_inverts_sin_cos_all_the_way_round()
    {
        for (var angle = 0; angle < Turns.Whole; angle++)
        {
            var (sin, cos) = IntMath.SinCos(angle);

            Assert.Equal(angle, IntMath.Angle(sin, -cos));
        }
    }

    private static void AssertFloorRoot(long n, long root)
    {
        var r = (ulong)root;
        Assert.True(r * r <= (ulong)n && (r + 1) * (r + 1) > (ulong)n, $"Sqrt({n}) gave {root}");
    }
}
