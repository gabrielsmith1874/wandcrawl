using System.Numerics;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Determinism;

/// <summary>
/// Integer math for simulation code, which uses no floating point (ADR 0002), so every machine
/// computes it bit for bit alike.
/// </summary>
public static class IntMath
{
    /// <summary>The fixed-point unit of <see cref="SinCos"/> and <see cref="Scale"/>: a sine of one is <c>One</c>.</summary>
    public const int One = 1 << 16;

    private const int Quarter = Turns.Whole / 4;

    // The sine of every angle of the first quarter turn, both ends included.
    private static readonly int[] QuarterSine = BuildQuarterSine();

    /// <summary>The sine and cosine of <paramref name="angle"/>, in 1/<see cref="Turns.Whole"/> of a turn, in 1/<see cref="One"/>.</summary>
    public static (int Sin, int Cos) SinCos(int angle)
    {
        var a = ((angle % Turns.Whole) + Turns.Whole) % Turns.Whole;
        var q = a % Quarter;
        var (s, c) = (QuarterSine[q], QuarterSine[Quarter - q]);
        return (a / Quarter) switch
        {
            0 => (s, c),
            1 => (c, -s),
            2 => (-s, -c),
            _ => (-c, s),
        };
    }

    /// <summary>The Cell <paramref name="radius"/> from (<paramref name="cx"/>, <paramref name="cy"/>) at <paramref name="angle"/>: 0 straight up, growing clockwise.</summary>
    public static (int X, int Y) Around(int cx, int cy, int radius, int angle)
    {
        var (s, c) = SinCos(angle);
        return (cx + (int)Scale(radius, s), cy - (int)Scale(radius, c));
    }

    /// <summary>
    /// The angle of (<paramref name="dx"/>, <paramref name="dy"/>), y down, in 1/<see cref="Turns.Whole"/> of
    /// a turn: 0 straight up, growing clockwise, the nearest whole unit; 0 for no direction. The inverse of <see cref="SinCos"/>.
    /// </summary>
    public static int Angle(int dx, int dy)
    {
        if (dx == 0 && dy == 0)
        {
            return 0;
        }

        // Turn a quarter back at a time until the direction lies in the first quarter: right of up, not past east.
        long x = dx, up = -(long)dy;
        var quarters = 0;
        while (x < 0 || up <= 0)
        {
            (x, up) = (-up, x);
            quarters++;
        }

        // The last angle whose tangent is at most x / up, then the nearer of it and the next.
        int low = 0, high = Quarter;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (Miss(mid, x, up) <= 0)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        var angle = low < Quarter && Math.Abs(Miss(low + 1, x, up)) < Math.Abs(Miss(low, x, up)) ? low + 1 : low;
        return (angle + (quarters * Quarter)) % Turns.Whole;

        static long Miss(int a, long x, long up) => (QuarterSine[a] * up) - (QuarterSine[Quarter - a] * x);
    }

    /// <summary><paramref name="value"/> times <paramref name="fraction"/>/<see cref="One"/>, rounded to the nearest whole.</summary>
    public static long Scale(long value, int fraction) => Unscale(value * fraction);

    /// <summary><paramref name="value"/>/<see cref="One"/> rounded to the nearest whole, halves away from zero, so it is symmetric about zero.</summary>
    public static long Unscale(long value) => value >= 0 ? (value + (One / 2)) >> 16 : -((-value + (One / 2)) >> 16);

    /// <summary>The largest whole number whose square is at most <paramref name="n"/>.</summary>
    public static long Sqrt(long n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        if (n < 2)
        {
            return n;
        }

        // Newton's method from a power of two above the root falls monotonically to its floor.
        var x = 1L << ((BitOperations.Log2((ulong)n) >> 1) + 1);
        while (true)
        {
            var next = (x + (n / x)) >> 1;
            if (next >= x)
            {
                return x;
            }

            x = next;
        }
    }

    /// <summary><paramref name="a"/> / <paramref name="b"/> rounded toward negative infinity.</summary>
    public static int FloorDiv(int a, int b)
    {
        var q = a / b;
        return a % b != 0 && (a < 0) != (b < 0) ? q - 1 : q;
    }

    // Taylor series in 2^-30 fixed point, integer only, so the table is the same on every machine.
    private static int[] BuildQuarterSine()
    {
        const long HalfPi = 1_686_629_713; // pi / 2 in 2^-30
        var table = new int[Quarter + 1];
        for (var i = 0; i <= Quarter; i++)
        {
            var x = HalfPi * i / Quarter;
            var x2 = (x * x) >> 30;
            var (term, sum) = (x, x);
            for (var n = 2; term != 0; n += 2)
            {
                term = -((term * x2) >> 30) / (n * (n + 1));
                sum += term;
            }

            table[i] = (int)((sum + (1 << 13)) >> 14);
        }

        return table;
    }
}
