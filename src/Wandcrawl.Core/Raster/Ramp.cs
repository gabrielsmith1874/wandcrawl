namespace Wandcrawl.Core.Raster;

/// <summary>
/// An ordered run of palette colors, darkest or earliest first. Positions between two colors are
/// ordered-dithered, so a smooth value becomes a pattern of palette pixels instead of new colors.
/// </summary>
public sealed class Ramp
{
    /// <summary>Positions run from 0 to <see cref="Max"/>.</summary>
    public const int Max = 255;

    private const int SeamStart = 85;

    private readonly Rgba32[] _colors;

    // Every (position, Bayer threshold) pair resolved up front, so a lookup costs no division.
    // A pixel rounds up when the fraction of a step beats its threshold, so over any 4x4 block
    // the share of next-color pixels matches the fraction to 1/16.
    private readonly Rgba32[] _dithered = new Rgba32[(Max + 1) * Bayer.Thresholds];
    private readonly Rgba32[] _banded = new Rgba32[(Max + 1) * Bayer.Thresholds];

    public Ramp(params Rgba32[] colors)
    {
        ArgumentOutOfRangeException.ThrowIfZero(colors.Length);
        _colors = [.. colors];
        for (var position = 0; position <= Max; position++)
        {
            var scaled = position * (_colors.Length - 1);
            var index = scaled / Max;
            var fraction = scaled % Max * 256 / Max;
            // Banded: the middle third of each step is dithered, the rest snaps to the nearer color.
            var seam = Math.Clamp((fraction - SeamStart) * 256 / (256 - (2 * SeamStart)), 0, 256);
            for (var threshold = 0; threshold < Bayer.Thresholds; threshold++)
            {
                _dithered[(position << 4) | threshold] = this[fraction > (threshold << 4) + 8 ? index + 1 : index];
                _banded[(position << 4) | threshold] = this[seam > (threshold << 4) + 8 ? index + 1 : index];
            }
        }
    }

    public int Count => _colors.Length;

    /// <summary>The color at <paramref name="index"/>, clamped to the ramp.</summary>
    public Rgba32 this[int index] => _colors[Math.Clamp(index, 0, _colors.Length - 1)];

    /// <summary>A ramp from 0xRRGGBB values.</summary>
    public static Ramp Of(params uint[] colors) => new(Array.ConvertAll(colors, Rgba32.FromRgb));

    /// <summary>The color at <paramref name="position"/> (clamped to 0..<see cref="Max"/>), dithered at pixel (<paramref name="x"/>, <paramref name="y"/>).</summary>
    public Rgba32 At(int position, int x, int y) => _dithered[(Math.Clamp(position, 0, Max) << 4) | Bayer.Threshold(x, y)];

    /// <summary>
    /// Like <see cref="At"/>, but in solid bands of each color with a narrow dithered seam between
    /// them, so large areas read as clusters instead of an even checker.
    /// </summary>
    public Rgba32 Banded(int position, int x, int y) => _banded[(Math.Clamp(position, 0, Max) << 4) | Bayer.Threshold(x, y)];
}
