using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core;

/// <summary>ADR 0002 with input: same seed and Input Log give the same State Hash, live or replayed.</summary>
public class ReplayTests
{
    public static TheoryData<string> SceneNames => [.. Content.Base.SceneNames()];

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void Same_seed_and_inputs_give_same_state_hash_every_tick(string scene)
    {
        DeterminismAssert.Stable(scene, seed: 1, ScriptedInput.Ticks(480));
    }

    [Fact]
    public void Inputs_change_the_room_state()
    {
        var idle = DeterminismAssert.HashTrace(RoomScene.Name, 1, new TickInput[120]);
        var scripted = DeterminismAssert.HashTrace(RoomScene.Name, 1, ScriptedInput.Ticks(120));

        Assert.NotEqual(idle[^1], scripted[^1]);
    }

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void Replaying_a_recorded_log_reproduces_the_live_run(string scene)
    {
        using var live = new SimulationHost(Content.Base.CreateScene(scene, 5));
        var liveHashes = new List<ulong> { live.StateHash() };
        for (var frame = 0; frame < 600; frame++)
        {
            var ran = live.AdvanceFrame(ScriptedInput.At(frame));
            for (var i = 0; i < ran; i++)
            {
                liveHashes.Add(live.StateHash());
            }
        }

        var log = InputLog.Parse(new InputLog(scene, 5, live.Inputs).ToString());
        using var replayed = Replay.Simulate(Content.Base, log);

        Assert.Equal(live.Tick, replayed.Tick);
        Assert.Equal(live.StateHash(), replayed.StateHash());
        Assert.True(Render(live).PixelsEqual(Render(replayed)), "Replay rendered different pixels than the live run.");
        foreach (var tick in new[] { 0, 1, (int)live.Tick / 2, (int)live.Tick })
        {
            using var partial = Replay.Simulate(Content.Base, log, tick);
            Assert.Equal(liveHashes[tick], partial.StateHash());
        }
    }

    [Fact]
    public void Replay_rejects_ticks_past_the_end_of_the_log()
    {
        var log = new InputLog(TestPatternScene.Name, 1, new TickInput[3]);

        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Simulate(Content.Base, log, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => Replay.Simulate(Content.Base, log, -1));
    }

    private static Framebuffer Render(SimulationHost host)
    {
        var frame = Framebuffer.CreateWorld();
        host.Render(frame);
        return frame;
    }
}
