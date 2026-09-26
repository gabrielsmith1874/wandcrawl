using System.Runtime.CompilerServices;

namespace Wandcrawl.Core.Raster;

/// <summary>The 4x4 ordered-dither matrix. Thresholds tile the plane, so dithered fills line up across draws.</summary>
public static class Bayer
{
    public const int Thresholds = 16;

    private static readonly byte[] Matrix = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

    /// <summary>The threshold at a pixel, 0 to 15.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Threshold(int x, int y) => Matrix[((y & 3) << 2) | (x & 3)];
}
