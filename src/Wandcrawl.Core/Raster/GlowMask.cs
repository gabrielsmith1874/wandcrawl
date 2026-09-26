namespace Wandcrawl.Core.Raster;

/// <summary>
/// An elliptical light falloff (<see cref="Falloff"/>) quantized to <see cref="Steps"/> ordered-dithered
/// steps. Added to a frame it reads as a smooth glow but stays on the pixel grid. Independent of color,
/// so one mask serves every light of its size.
/// </summary>
public sealed class GlowMask
{
    public const int Steps = 12;

    // How fast light falls off with distance before the window closes it at the radius.
    private const double Spread = 9;

    private const int SquareSteps = 4096;
    private static readonly float[] BySquare = [.. Enumerable.Range(0, SquareSteps + 1).Select(i => (float)Falloff(Math.Sqrt((double)i / SquareSteps)))];

    private readonly byte[] _steps;
    private readonly (int Start, int End)[] _lit;

    /// <param name="radiusX">Half width in pixels, at least 1.</param>
    /// <param name="radiusY">Half height in pixels, at least 1.</param>
    public GlowMask(int radiusX, int radiusY)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radiusX);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(radiusY);
        RadiusX = radiusX;
        RadiusY = radiusY;
        Width = (2 * radiusX) + 1;
        Height = (2 * radiusY) + 1;
        _steps = new byte[Width * Height];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                // Only +, -, *, / and Sqrt, which IEEE 754 rounds exactly, so every machine builds the same mask.
                var dx = (double)(x - radiusX) / radiusX;
                var dy = (double)(y - radiusY) / radiusY;
                var distance = Math.Sqrt((dx * dx) + (dy * dy));
                if (distance >= 1)
                {
                    continue;
                }

                var step = (int)((Falloff(distance) * Steps) + ((Bayer.Threshold(x, y) + 0.5) / Bayer.Thresholds));
                _steps[(y * Width) + x] = (byte)Math.Min(step, Steps);
            }
        }

        _lit = new (int, int)[Height];
        for (var y = 0; y < Height; y++)
        {
            var row = Row(y);
            var start = row.IndexOfAnyExcept((byte)0);
            _lit[y] = start < 0 ? (0, 0) : (start, row.LastIndexOfAnyExcept((byte)0) + 1);
        }
    }

    /// <summary>
    /// A light's strength at <paramref name="distance"/> out of its radius, 1 at its center: inverse
    /// square, windowed so it reaches exactly 0 at the radius. Only IEEE-exact arithmetic, so every machine agrees.
    /// </summary>
    public static double Falloff(double distance)
    {
        var squared = distance * distance;
        var window = 1 - (squared * squared);
        return distance >= 1 ? 0 : window * window / (1 + (Spread * squared));
    }

    /// <summary><see cref="Falloff"/> at the distance whose square is <paramref name="squared"/> out of <paramref name="radiusSquared"/>, looked up in 4096 steps of the squared distance.</summary>
    public static float FalloffOfSquare(int squared, int radiusSquared) =>
        squared >= radiusSquared ? 0 : BySquare[(int)((long)squared * SquareSteps / radiusSquared)];

    public int RadiusX { get; }

    public int RadiusY { get; }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The step at mask pixel (<paramref name="x"/>, <paramref name="y"/>), 0 to <see cref="Steps"/>.</summary>
    public int this[int x, int y] => _steps[(y * Width) + x];

    /// <summary>The steps of mask row <paramref name="y"/>.</summary>
    public ReadOnlySpan<byte> Row(int y) => _steps.AsSpan(y * Width, Width);

    /// <summary>The columns [Start, End) of mask row <paramref name="y"/> between its first and last step above 0; none are lit outside them.</summary>
    public (int Start, int End) Lit(int y) => _lit[y];
}
