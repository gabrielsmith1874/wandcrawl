using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core;

public class SimulationHostTests
{
    private static readonly TickInput Toggle = new(10, -10, 5, 6, InputActions.Confirm | InputActions.PointerHeld);

    [Fact]
    public void Run_steps_the_scene_once_per_tick_in_order()
    {
        var scene = new RecordingScene();
        var host = new SimulationHost(scene);

        host.Run(3);
        host.Step();

        Assert.Equal([0L, 1L, 2L, 3L], scene.Ticks);
        Assert.Equal(4, host.Tick);
    }

    [Fact]
    public void Run_rejects_negative_tick_counts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SimulationHost(new RecordingScene()).Run(-1));
    }

    [Fact]
    public void StateHash_includes_the_tick_count()
    {
        var host = new SimulationHost(new RecordingScene());
        var before = host.StateHash();
        host.Step();

        Assert.NotEqual(before, host.StateHash());
    }

    [Fact]
    public void Tick_rate_is_60_hz()
    {
        Assert.Equal(60, SimulationHost.TicksPerSecond);
    }

    [Fact]
    public void Step_passes_the_input_to_the_scene_and_records_it()
    {
        var scene = new RecordingScene();
        var host = new SimulationHost(scene);

        host.Step(Toggle);
        host.Step();

        Assert.Equal([Toggle, TickInput.Idle], scene.Inputs);
        Assert.Equal([Toggle, TickInput.Idle], host.Inputs);
    }

    [Fact]
    public void AdvanceFrame_runs_one_tick_per_frame_at_normal_time()
    {
        var host = new SimulationHost(new RecordingScene());

        var ticks = Enumerable.Range(0, 10).Sum(_ => host.AdvanceFrame(default));

        Assert.Equal(10, ticks);
        Assert.Equal(10, host.Tick);
    }

    [Fact]
    public void AdvanceFrame_runs_one_tick_every_four_frames_when_slowed()
    {
        var host = new SimulationHost(new RecordingScene { TimeScale = TimeScale.Slowed });

        var perFrame = Enumerable.Range(0, 8).Select(_ => host.AdvanceFrame(default)).ToArray();

        Assert.Equal([0, 0, 0, 1, 0, 0, 0, 1], perFrame);
    }

    [Fact]
    public void AdvanceFrame_runs_nothing_when_paused()
    {
        var host = new SimulationHost(new RecordingScene { TimeScale = TimeScale.Paused });

        Assert.Equal(0, host.AdvanceFrame(Toggle));
        Assert.Empty(host.Inputs);
    }

    [Fact]
    public void AdvanceFrame_delivers_edges_only_to_the_first_tick_of_a_frame()
    {
        var scene = new RecordingScene { TimeScale = new TimeScale(300) };
        var host = new SimulationHost(scene);

        Assert.Equal(3, host.AdvanceFrame(Toggle));
        Assert.Equal([Toggle, Toggle.WithoutEdges(), Toggle.WithoutEdges()], scene.Inputs);
    }

    [Fact]
    public void AdvanceFrame_carries_edges_from_frames_that_run_no_tick()
    {
        var scene = new RecordingScene { TimeScale = TimeScale.Slowed };
        var host = new SimulationHost(scene);
        var press = new TickInput(0, 0, 7, 8, InputActions.PointerPressed | InputActions.PointerHeld);
        var release = new TickInput(0, 0, 9, 8, InputActions.PointerReleased);

        host.AdvanceFrame(press);
        host.AdvanceFrame(release);
        host.AdvanceFrame(default);
        host.AdvanceFrame(new TickInput(0, 0, 9, 8, InputActions.None));
        host.AdvanceFrame(default);

        Assert.Equal([new TickInput(0, 0, 9, 8, InputActions.PointerPressed | InputActions.PointerReleased)], scene.Inputs);
    }

    [Fact]
    public void AdvanceFrame_reads_the_time_scale_the_last_tick_left()
    {
        var scene = new RecordingScene();
        var host = new SimulationHost(scene);
        host.AdvanceFrame(default);

        scene.TimeScale = TimeScale.Slowed;

        Assert.Equal(0, host.AdvanceFrame(default));
        Assert.Equal(1, host.Tick);
    }

    [Fact]
    public void BlendAt_follows_the_frame_fraction_at_normal_time()
    {
        var host = new SimulationHost(new RecordingScene());
        host.AdvanceFrame(default);

        Assert.Equal(0, host.BlendAt(0));
        Assert.Equal(Motion.Full / 2, host.BlendAt(Motion.Full / 2));
        Assert.Equal(Motion.Full, host.BlendAt(Motion.Full));
    }

    [Fact]
    public void BlendAt_spreads_one_slowed_tick_over_every_frame_it_takes()
    {
        var host = new SimulationHost(new RecordingScene { TimeScale = TimeScale.Slowed });
        var blends = new List<int>();
        for (var frame = 0; frame < 8; frame++)
        {
            host.AdvanceFrame(default);
            blends.Add(host.BlendAt(0));
            blends.Add(host.BlendAt(Motion.Full / 2));
        }

        // Rising through each tick's four frames, back to the start when the next tick runs.
        Assert.Equal([64, 96, 128, 160, 192, 224, 0, 32, 64, 96, 128, 160, 192, 224, 0, 32], blends);
    }

    [Fact]
    public void Dispose_disposes_a_disposable_scene()
    {
        var scene = new RecordingScene();

        new SimulationHost(scene).Dispose();

        Assert.True(scene.Disposed);
    }

    private sealed class RecordingScene : IScene, IDisposable
    {
        public List<long> Ticks { get; } = [];

        public List<TickInput> Inputs { get; } = [];

        public TimeScale TimeScale { get; set; } = TimeScale.Normal;

        public bool Disposed { get; private set; }

        public void Step(long tick, in TickInput input)
        {
            Ticks.Add(tick);
            Inputs.Add(input);
        }

        public void Render(Framebuffer target)
        {
        }

        public void HashState(StateHasher hasher)
        {
        }

        public void DumpState(TextWriter writer)
        {
        }

        public void Dispose() => Disposed = true;
    }
}
