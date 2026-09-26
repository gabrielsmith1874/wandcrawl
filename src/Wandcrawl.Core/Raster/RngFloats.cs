using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Raster;

/// <summary>Floating-point draws for presentation: Art Scripts, sound synthesis and the Mixer. Simulation code never uses them (ADR 0002).</summary>
public static class RngFloats
{
    /// <summary>Uniform float in [0, 1) with 24 bits of precision.</summary>
    public static float NextFloat(this Rng rng) => (rng.NextUInt64() >> 40) * (1f / (1 << 24));
}
