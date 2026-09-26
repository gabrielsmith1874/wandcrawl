using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Materials;

/// <summary>Sizes and limits of a <see cref="MaterialLayer"/>. Distances count whole chunks beyond the Active Chunks.</summary>
public sealed record MaterialLayerOptions
{
    /// <summary>Width in Cells of the window around the focus; every chunk it touches is active. Default: three screens.</summary>
    public int ActiveWidth { get; init; } = 3 * Framebuffer.WorldWidth;

    /// <summary>Height in Cells of the window around the focus; every chunk it touches is active. Default: three screens.</summary>
    public int ActiveHeight { get; init; } = 3 * Framebuffer.WorldHeight;

    /// <summary>Left-behind chunks at most this far away stay Near (frozen in full).</summary>
    public int NearDistance { get; init; } = 4;

    /// <summary>Left-behind chunks at most this far away stay Far (kept as a diff); beyond that they are pruned.</summary>
    public int FarDistance { get; init; } = 32;

    /// <summary>Ticks after leaving before a Near chunk is reduced to a diff.</summary>
    public int NearTicks { get; init; } = 60 * SimulationHost.TicksPerSecond;

    /// <summary>Ticks after leaving before a chunk is pruned whatever its distance.</summary>
    public int FarTicks { get; init; } = 10 * 60 * SimulationHost.TicksPerSecond;

    /// <summary>Most Reactions reported per tick. Beyond it a deterministic sample of this size is kept.</summary>
    public int ReactionCap { get; init; } = 64;

    /// <summary>Chunk workers the game plays with and the bench measures by default.</summary>
    public const int PlayWorkers = 4;

    /// <summary>Threads that update chunks. Any count gives the same result (ADR 0002).</summary>
    public int Workers { get; init; } = 1;
}
