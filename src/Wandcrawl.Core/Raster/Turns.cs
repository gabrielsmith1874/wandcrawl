namespace Wandcrawl.Core.Raster;

/// <summary>
/// Angles as parts of a turn and points around a circle, in floating point for presentation: Art
/// Scripts and drawing. Only IEEE basic arithmetic is used (no library sine), so every machine
/// places the same pixels. Simulation code uses <see cref="Determinism.IntMath"/> (ADR 0002).
/// </summary>
public static class Turns
{
    /// <summary>Angle units in one whole turn.</summary>
    public const int Whole = 4096;

    private const int Quarter = Whole / 4;

    /// <summary>The sine and cosine of <paramref name="angle"/>, in 1/<see cref="Whole"/> of a turn.</summary>
    public static (double Sin, double Cos) SinCos(int angle)
    {
        var a = ((angle % Whole) + Whole) % Whole;
        var x = a % Quarter * (Math.PI / 2) / Quarter;
        var (s, c) = (Sine(x), Sine((Math.PI / 2) - x));
        return (a / Quarter) switch
        {
            0 => (s, c),
            1 => (c, -s),
            2 => (-s, -c),
            _ => (-c, s),
        };
    }

    /// <summary>The pixel <paramref name="radius"/> from (<paramref name="cx"/>, <paramref name="cy"/>) at <paramref name="angle"/>: 0 straight up, growing clockwise.</summary>
    public static (int X, int Y) Around(int cx, int cy, int radius, int angle)
    {
        var (s, c) = SinCos(angle);
        return (cx + (int)Math.Round(radius * s), cy - (int)Math.Round(radius * c));
    }

    // Taylor series to x^11, within 1e-7 on [0, pi/2].
    private static double Sine(double x)
    {
        var x2 = x * x;
        return x * (1 - (x2 / 6 * (1 - (x2 / 20 * (1 - (x2 / 42 * (1 - (x2 / 72 * (1 - (x2 / 110))))))))));
    }
}
