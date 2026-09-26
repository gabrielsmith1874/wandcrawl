using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core;

/// <summary>The bench's scene must really hold its load, and stay deterministic like any scene.</summary>
public class StressSceneTests
{
    [Fact]
    public void After_filling_it_keeps_most_chunks_awake_and_queues_its_lights()
    {
        using var host = new SimulationHost(new StressScene(1, Content.Base, TestArt.Atlas));
        host.Run(StressScene.FillTicks);
        var scene = (StressScene)host.Scene;
        scene.Render(Framebuffer.CreateWorld());

        var inside = TestRoomScript.Inside;
        var floor = (ChunkCoord.Of(inside.Right, 0).X - ChunkCoord.Of(inside.Left, 0).X + 1) * (ChunkCoord.Of(0, inside.Bottom).Y - ChunkCoord.Of(0, inside.Top).Y + 1);
        Assert.True(scene.AwakeChunks * 10 >= floor * 9, $"only {scene.AwakeChunks} of the {floor} chunks under the Room's floor updated");
        Assert.True(scene.Lights >= StressLoad.Budgeted.Explosions + StressLoad.Budgeted.Wisps, $"only {scene.Lights} lights");
    }

    [Fact]
    public void Same_seed_gives_the_same_state_for_any_worker_count()
    {
        using var serial = new SimulationHost(new StressScene(3, Content.Base));
        using var parallel = new SimulationHost(new StressScene(3, Content.Base, workers: 4));
        for (var i = 1; i <= 60; i++)
        {
            serial.Step();
            parallel.Step();
            if (i % 20 == 0)
            {
                Assert.Equal(serial.StateHash(), parallel.StateHash());
            }
        }
    }

    [Fact]
    public void The_heavy_load_draws_the_same_for_any_worker_count_without_touching_the_state()
    {
        using var serial = new SimulationHost(new StressScene(3, Content.Base, TestArt.Atlas, load: StressLoad.Heavy));
        using var parallel = new SimulationHost(new StressScene(3, Content.Base, TestArt.Atlas, workers: 4, load: StressLoad.Heavy));
        serial.Run(StressScene.FillTicks);
        parallel.Run(StressScene.FillTicks);
        var scene = (StressScene)serial.Scene;
        var hash = serial.StateHash();
        var one = Framebuffer.CreateWorld();
        var four = Framebuffer.CreateWorld();

        serial.Render(one);
        parallel.Render(four);

        Assert.True(scene.Lights >= StressLoad.Heavy.Explosions + StressLoad.Heavy.Wisps, $"only {scene.Lights} lights");
        Assert.True(one.PixelsEqual(four), "4 workers drew a different frame from 1 worker");
        Assert.Equal(hash, serial.StateHash());
    }

    [Fact]
    public void Tick_input_does_not_change_it()
    {
        using var idle = new SimulationHost(new StressScene(1, Content.Base));
        using var pushed = new SimulationHost(new StressScene(1, Content.Base));
        for (var i = 0; i < 10; i++)
        {
            idle.Step();
            pushed.Step(new TickInput(-TickInput.MoveMax, TickInput.MoveMax, 10, 10, InputActions.Confirm));
        }

        Assert.Equal(idle.StateHash(), pushed.StateHash());
    }
}
