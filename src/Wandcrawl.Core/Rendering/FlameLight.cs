using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The waver of a flame's light: a slow breath, a quicker flutter and now and then a gutter, each
/// smooth from tick to tick, the flame burning deeper as it dims. Presentation only, worked out from
/// the tick and the flame's seed alone, so flames with different seeds never flicker in step.
/// </summary>
public static class FlameLight
{
    /// <summary>Least and most strength of a flame, out of 256 of its mean.</summary>
    public const int Least = 48;

    public const int Most = 448;

    // Ticks between the noise's knots, as shifts: the breath, the flutter and the gutters.
    private const int BreathShift = 5;
    private const int FlutterShift = 3;
    private const int GutterShift = 4;

    // Above this the gutter noise dips the flame, twice as fast as it rises past it.
    private const int GutterFrom = 190;

    /// <summary>The strength of flame <paramref name="seed"/> at <paramref name="tick"/>, out of 256 of its mean.</summary>
    public static int Strength(int seed, long tick)
    {
        var (s, t) = ((ulong)(uint)seed, (int)tick);
        var breath = Noise.Value(s, t, 0, BreathShift) - 128;
        var flutter = Noise.Value(s + 1, t, 0, FlutterShift) - 128;
        var gutter = Math.Max(0, Noise.Value(s + 2, t, 0, GutterShift) - GutterFrom);
        return Math.Clamp(256 + breath + (flutter * 3 / 4) - (2 * gutter), Least, Most);
    }

    /// <summary><paramref name="color"/> as a flame of it burns at <paramref name="strength"/>: itself at its mean and above, deeper toward its ember below.</summary>
    public static Rgba32 Color(Rgba32 color, int strength)
    {
        var ember = new Rgba32(color.R, (byte)(color.G * 5 / 8), (byte)(color.B / 2));
        return Rgba32.Lerp(ember, color, Math.Clamp(strength, 0, 256));
    }
}
