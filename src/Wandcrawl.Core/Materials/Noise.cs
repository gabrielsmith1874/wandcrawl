namespace Wandcrawl.Core.Materials;

/// <summary>Integer-only hash and value noise over world Cells, identical on every machine.</summary>
public static class Noise
{
    /// <summary>A well-mixed 32-bit hash of a seed and a Cell position.</summary>
    public static uint Hash(ulong seed, int x, int y)
    {
        var h = seed ^ ((ulong)(uint)x * 0x9E3779B97F4A7C15) ^ ((ulong)(uint)y * 0xC2B2AE3D27D4EB4F);
        h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9;
        h = (h ^ (h >> 27)) * 0x94D049BB133111EB;
        return (uint)(h ^ (h >> 31));
    }

    /// <summary>Smooth value noise in [0, 255] with random lattice values every 2^<paramref name="shift"/> Cells.</summary>
    public static int Value(ulong seed, int x, int y, int shift)
    {
        var ix = x >> shift;
        var iy = y >> shift;
        var mask = (1 << shift) - 1;
        var sx = Smooth(((x & mask) << 8) >> shift);
        var sy = Smooth(((y & mask) << 8) >> shift);
        var a = (int)(Hash(seed, ix, iy) & 255);
        var b = (int)(Hash(seed, ix + 1, iy) & 255);
        var c = (int)(Hash(seed, ix, iy + 1) & 255);
        var d = (int)(Hash(seed, ix + 1, iy + 1) & 255);
        var top = (a << 8) + ((b - a) * sx);
        var bottom = (c << 8) + ((d - c) * sx);
        return ((top << 8) + ((bottom - top) * sy)) >> 16;
    }

    // Smoothstep 3t^2 - 2t^3 with t and the result in 1/256 steps.
    private static int Smooth(int t) => t * t * (768 - (2 * t)) >> 16;
}
