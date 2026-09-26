namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Screen shake by trauma (presentation only, never hashed): blows add trauma up to 1, it decays a
/// little every tick, and the view moves by the square of it, so small blows barely stir it and big
/// ones shake hard. The movement is smooth noise of the time, in whole Cells, so the pixel grid holds.
/// </summary>
public sealed class ScreenShake
{
    /// <summary>The farthest the view moves at full trauma and a shake Setting of 100%, in Cells.</summary>
    public const int MaxCells = 4;

    /// <summary>Trauma lost per tick: full trauma settles in about three quarters of a second.</summary>
    public const float DecayPerTick = 0.022f;

    // Knots of the noise are this many 1/Motion.Full ticks apart: a shake of about 30 Hz.
    private const int Knot = 2 * Motion.Full;

    public float Trauma { get; private set; }

    public void Add(float trauma) => Trauma = Math.Clamp(Trauma + trauma, 0, 1);

    public void Step() => Trauma = Math.Max(0, Trauma - DecayPerTick);

    public void Clear() => Trauma = 0;

    /// <summary>How far the view moves at <paramref name="time"/> (in 1/<see cref="Motion.Full"/> ticks), in whole Cells, at <paramref name="percent"/> of full shake.</summary>
    public (int X, int Y) Offset(long time, int percent)
    {
        var amplitude = Trauma * Trauma * MaxCells * Math.Clamp(percent, 0, 100) / 100f;
        return amplitude <= 0 ? (0, 0) : ((int)MathF.Round(amplitude * Wobble(time, 0)), (int)MathF.Round(amplitude * Wobble(time, 1)));
    }

    // Value noise in [-1, 1], eased between knots.
    private static float Wobble(long time, int axis)
    {
        var knot = Math.DivRem(time, Knot, out var into);
        if (into < 0)
        {
            (knot, into) = (knot - 1, into + Knot);
        }

        var t = (float)into / Knot;
        var (a, b) = (Hash(knot, axis), Hash(knot + 1, axis));
        return a + ((b - a) * t * t * (3 - (2 * t)));
    }

    private static float Hash(long knot, int axis)
    {
        var h = ((ulong)knot * 0x9E3779B97F4A7C15UL) ^ ((ulong)(axis + 1) * 0xC2B2AE3D27D4EB4FUL);
        h ^= h >> 31;
        h *= 0xBF58476D1CE4E5B9UL;
        h ^= h >> 29;
        return ((h >> 40) * (2f / (1 << 24))) - 1;
    }
}
