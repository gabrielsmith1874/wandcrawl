using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Simulation;

/// <summary>
/// Runs a scene on the fixed 60 Hz tick (ADR 0002) and records every Tick Input it steps with.
/// Callers decide when to step; the host never reads a clock, so headless runs, replays and the
/// game advance the same way. Disposing the host disposes the scene.
/// </summary>
public sealed class SimulationHost(IScene scene) : IDisposable
{
    public const int TicksPerSecond = 60;

    private readonly List<TickInput> _inputs = [];

    // Frame pacing only; not simulation state, so it is neither hashed nor replayed (ADR 0006).
    private int _frameCredit;
    private InputActions _pendingEdges;

    public IScene Scene { get; } = scene;

    /// <summary>Number of ticks run so far.</summary>
    public long Tick { get; private set; }

    /// <summary>The input of every tick run so far, in order: the body of an Input Log.</summary>
    public IReadOnlyList<TickInput> Inputs => _inputs;

    public void Step() => Step(TickInput.Idle);

    public void Step(in TickInput input)
    {
        Scene.Step(Tick, input);
        _inputs.Add(input);
        Tick++;
    }

    public void Run(int ticks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(ticks);
        for (var i = 0; i < ticks; i++)
        {
            Step();
        }
    }

    /// <summary>
    /// Runs the ticks due in one real 60 Hz frame at the scene's Time Scale and returns how many ran.
    /// The first tick gets <paramref name="input"/>; later ticks in the same frame get it without
    /// edges. Edges sampled on a frame that runs no tick carry over to the next tick, so no press is lost.
    /// </summary>
    public int AdvanceFrame(in TickInput input)
    {
        var merged = input with { Actions = input.Actions | _pendingEdges };
        _frameCredit += Scene.TimeScale.Percent;
        var ran = 0;
        while (_frameCredit >= TimeScale.FullPercent)
        {
            _frameCredit -= TimeScale.FullPercent;
            Step(ran == 0 ? merged : merged.WithoutEdges());
            ran++;
        }

        _pendingEdges = ran == 0 ? merged.Actions & TickInput.Edges : InputActions.None;
        return ran;
    }

    /// <summary>
    /// How far a display frame drawn <paramref name="fraction"/>/<see cref="Motion.Full"/> of the way into
    /// the next real 60 Hz frame lies from the tick before the latest to the latest, out of
    /// <see cref="Motion.Full"/> (ADR 0007). The next tick runs when the Time Scale's credit fills, so
    /// slowed time blends across all the frames it takes. Presentation only.
    /// </summary>
    public int BlendAt(int fraction)
    {
        var percent = Scene.TimeScale.Percent;
        return percent == 0 ? Motion.Full : Math.Clamp(((_frameCredit * Motion.Full) + (percent * Math.Clamp(fraction, 0, Motion.Full))) / TimeScale.FullPercent, 0, Motion.Full);
    }

    public void Render(Framebuffer target) => Scene.Render(target);

    public void Dispose() => (Scene as IDisposable)?.Dispose();

    public ulong StateHash()
    {
        var hasher = new StateHasher();
        hasher.Add(Tick);
        Scene.HashState(hasher);
        return hasher.Value;
    }
}
