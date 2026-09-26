using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Scenes;

/// <summary>Re-simulates an Input Log from its scene and seed. Same log, same ticks: same state, bit for bit.</summary>
public static class Replay
{
    /// <summary>Returns a host that has run the first <paramref name="ticks"/> ticks of the log with <paramref name="content"/>, drawing from <paramref name="atlas"/> (placeholders when null).</summary>
    public static SimulationHost Simulate(Content content, InputLog log, int ticks, SpriteAtlas? atlas = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ticks, log.Inputs.Count);
        var host = new SimulationHost(content.CreateScene(log.Scene, log.Seed, atlas));
        for (var i = 0; i < ticks; i++)
        {
            host.Step(log.Inputs[i]);
        }

        return host;
    }

    public static SimulationHost Simulate(Content content, InputLog log) => Simulate(content, log, log.Inputs.Count);
}
