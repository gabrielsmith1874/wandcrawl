using System.Runtime.CompilerServices;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The filmic curve every lit pixel goes through: straight up to a knee, so the palette keeps its
/// colors where light is ordinary, then a shoulder that rolls toward white without reaching it. A
/// lit color is rolled off by its brightest channel, all three scaled alike, so a burst of light
/// flares bright and keeps its hue instead of clipping to flat white; only the brightest bursts
/// pale a little toward white, as film does.
/// </summary>
public static class ToneCurve
{
    /// <summary>The brightest channel value the curve takes; brighter ones map as it does.</summary>
    public const int MaxInput = 4095;

    /// <summary>Values up to the knee pass unchanged.</summary>
    public const int Knee = 224;

    private const int Shoulder = 255 - Knee;

    private static readonly byte[] Table = Build();

    // Past the knee, per brightest channel: what it scales every channel by, out of 65536, and how far it pales them toward it, out of 256.
    private static readonly int[] Scales = [.. Enumerable.Range(0, MaxInput + 1).Select(v => v <= Knee ? 65536 : Table[v] * 65536 / v)];
    private static readonly int[] Pales = [.. Enumerable.Range(0, MaxInput + 1).Select(v => v <= Knee ? 0 : 64 * (v - Knee) / (v - Knee + 512))];

    /// <summary>The color (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>), each 0 upward, comes out as, rolled off by its brightest channel.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rgba32 Map(int r, int g, int b, byte a = 255)
    {
        var most = Math.Max(r, Math.Max(g, b));
        if (most <= Knee)
        {
            return new Rgba32((byte)r, (byte)g, (byte)b, a);
        }

        var (scale, pale, top) = most <= MaxInput ? (Scales[most], Pales[most], (int)Table[most]) : (Table[MaxInput] * 65536 / most, Pales[MaxInput], (int)Table[MaxInput]);
        return new Rgba32(Roll(r, scale, top, pale), Roll(g, scale, top, pale), Roll(b, scale, top, pale), a);
    }

    // A channel scaled as its brightest is, then moved pale/256 of the way to that brightest.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Roll(int value, int scale, int top, int pale)
    {
        var scaled = value * scale >> 16;
        return (byte)(scaled + ((top - scaled) * pale >> 8));
    }

    /// <summary>The curve as a table, for hot loops.</summary>
    internal static ReadOnlySpan<byte> Values => Table;

    private static byte[] Build()
    {
        var table = new byte[MaxInput + 1];
        for (var v = 0; v <= MaxInput; v++)
        {
            var over = v - Knee;
            table[v] = (byte)(over <= 0 ? v : Knee + (Shoulder * over / (over + Shoulder)));
        }

        return table;
    }
}
