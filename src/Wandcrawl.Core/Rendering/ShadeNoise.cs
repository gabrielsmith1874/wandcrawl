using System.Runtime.CompilerServices;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Noise for shading, precomputed once into tables that tile every <see cref="Size"/> Cells, so
/// the per-pixel cost is a lookup instead of several hashes. Values are 0 to 255.
/// </summary>
internal static class ShadeNoise
{
    public const int Size = 512;

    private const int Mask = Size - 1;
    private const int Shift = 9;

    private static readonly byte[] GrainTable = Build(p => (int)(Noise.Hash(0, p.X, p.Y) & 255));
    private static readonly byte[] MottleTable = Build(p => 128 + ((Smooth(3, p.X, p.Y, 1) - 128) / 7) + ((int)(Noise.Hash(0, p.X, p.Y) & 255) >> 4) - 8 + ((Smooth(1, p.X, p.Y, 3) - 128) / 5));
    private static readonly byte[] TuftTable = Build(p => TuftAt(p.X, p.Y));
    private static readonly byte[] FineTable = Build(p => Smooth(1, p.X, p.Y, 3));
    private static readonly byte[] CoarseTable = Build(p => Smooth(2, p.X, p.Y, 4));

    /// <summary>Independent per-Cell noise.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Grain(int x, int y) => GrainTable[((y & Mask) << Shift) | (x & Mask)];

    /// <summary>
    /// Ground mottling around 0, about -50 to 50: mostly clusters about 2 Cells across over broad
    /// patches like <see cref="Fine"/>, with a little <see cref="Grain"/> to break up dither.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Mottle(int x, int y) => MottleTable[((y & Mask) << Shift) | (x & Mask)] - 128;

    /// <summary>Where tufts of blades grow: <see cref="TuftRoot"/>, <see cref="TuftBlade"/> or 0. Sparse, denser in clumps.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Tuft(int x, int y) => TuftTable[((y & Mask) << Shift) | (x & Mask)];

    /// <summary>Smooth noise with features about 8 Cells across.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Fine(int x, int y) => FineTable[((y & Mask) << Shift) | (x & Mask)];

    /// <summary>Smooth noise with features about 16 Cells across.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Coarse(int x, int y) => CoarseTable[((y & Mask) << Shift) | (x & Mask)];

    public const int TuftRoot = 1;
    public const int TuftBlade = 2;

    // A root with one blade above it and two splayed above those.
    private static int TuftAt(int x, int y)
    {
        bool IsRoot(int rx, int ry) => (Noise.Hash(0, (rx + 13) & Mask, ry & Mask) & 255) < (Smooth(2, (rx + 91) & Mask, (ry + 43) & Mask, 4) > 150 ? 12 : 3);
        return IsRoot(x, y) ? TuftRoot : IsRoot(x, y + 1) || IsRoot(x - 1, y + 2) || IsRoot(x + 1, y + 2) ? TuftBlade : 0;
    }

    /// <summary>Value noise like <see cref="Noise.Value"/>, but with the lattice wrapped so the table tiles without a seam.</summary>
    private static int Smooth(ulong seed, int x, int y, int shift)
    {
        var cells = Size >> shift;
        var ix = x >> shift;
        var iy = y >> shift;
        var mask = (1 << shift) - 1;
        var sx = Ease(((x & mask) << 8) >> shift);
        var sy = Ease(((y & mask) << 8) >> shift);
        int At(int i, int j) => (int)(Noise.Hash(seed, i % cells, j % cells) & 255);
        var top = (At(ix, iy) << 8) + ((At(ix + 1, iy) - At(ix, iy)) * sx);
        var bottom = (At(ix, iy + 1) << 8) + ((At(ix + 1, iy + 1) - At(ix, iy + 1)) * sx);
        return ((top << 8) + ((bottom - top) * sy)) >> 16;
    }

    // Smoothstep 3t^2 - 2t^3 with t and the result in 1/256 steps.
    private static int Ease(int t) => t * t * (768 - (2 * t)) >> 16;

    private static byte[] Build(Func<(int X, int Y), int> value)
    {
        var table = new byte[Size * Size];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                table[(y << Shift) | x] = (byte)value((x, y));
            }
        }

        return table;
    }
}
