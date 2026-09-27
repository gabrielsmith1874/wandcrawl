using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core;

public class SceneTests
{
    public static TheoryData<string> SceneNames => [.. Content.Base.SceneNames()];

    [Fact]
    public void Unknown_scene_names_list_the_known_scenes()
    {
        var error = Assert.Throws<ArgumentException>(() => Content.Base.CreateScene("missing", 1));

        Assert.Contains(TestPatternScene.Name, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void Same_seed_gives_same_state_hash_every_tick(string scene)
    {
        // A confirm first, so the floor scene leaves the Spell Choice and plays.
        DeterminismAssert.Stable(scene, seed: 1, [TickInput.Idle with { Actions = InputActions.Confirm }, .. new TickInput[599]]);
    }

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void Rendering_does_not_change_state(string scene)
    {
        using var host = new SimulationHost(Content.Base.CreateScene(scene, 1));
        host.Run(10);
        var before = host.StateHash();

        host.Render(Framebuffer.CreateWorld());

        Assert.Equal(before, host.StateHash());
    }

    [Fact]
    public void The_materials_scene_shows_every_material_at_every_tick()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(MaterialScene.Name, 1));
        for (var tick = 0; tick < 180; tick++)
        {
            host.Step();
            var dump = new StringWriter();
            host.Scene.DumpState(dump);
            var lines = dump.ToString().ReplaceLineEndings("\n").Split('\n');
            Assert.All(MaterialCatalog.All, m => Assert.DoesNotContain($"material {m}: 0", lines));
        }
    }

    [Theory]
    [MemberData(nameof(SceneNames))]
    public void Different_seeds_give_different_states(string scene)
    {
        var a = DeterminismAssert.HashTrace(scene, 1, 0)[0];
        var b = DeterminismAssert.HashTrace(scene, 2, 0)[0];

        Assert.NotEqual(a, b);
    }
}
