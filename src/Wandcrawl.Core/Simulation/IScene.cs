using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Simulation;

/// <summary>
/// A named, seeded setup that can run headless. A scene is created from its seed and owns its
/// Rng streams, so the same seed and the same Tick Inputs always give the same state and pixels.
/// </summary>
public interface IScene
{
    /// <summary>How fast the scene wants to run now. Read by the host between ticks; never affects a tick itself.</summary>
    TimeScale TimeScale => TimeScale.Normal;

    /// <summary>Advances the scene by one tick. <paramref name="tick"/> is the index of the tick being run.</summary>
    void Step(long tick, in TickInput input);

    /// <summary>Draws the current state. Must not change state.</summary>
    void Render(Framebuffer target);

    /// <summary>Feeds all state that affects future ticks into the hasher, in a fixed order.</summary>
    void HashState(StateHasher hasher);

    /// <summary>Writes a human-readable summary of the state.</summary>
    void DumpState(TextWriter writer);
}
