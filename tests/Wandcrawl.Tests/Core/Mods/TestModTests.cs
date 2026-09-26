using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Mods;

/// <summary>A Mod as a player would write one: a scene of its own and a replacement for a base scene, through the same builder the base game uses.</summary>
public sealed class LongNightMod : IMod
{
    public const string Id = "long-night";

    public void Register(ModBuilder builder)
    {
        builder.Content.Scenes.Register(new SceneDef(builder.Id("dark-room"), a => new RoomScene(a.Seed + 1000, a.Content, a.Atlas)));
        builder.Content.Scenes.Replace(new SceneDef(NamespacedId.Of(TestPatternScene.Name), a => new TestPatternScene(a.Seed + 1)));
    }
}

public class TestModTests
{
    private static readonly Content Modded = new ContentBuilder().Add(LongNightMod.Id, new LongNightMod()).Build();

    [Fact]
    public void A_mod_s_scene_follows_the_base_scenes_under_its_own_namespace()
    {
        var handle = Modded.Scenes.HandleOf(new NamespacedId(LongNightMod.Id, "dark-room"));

        Assert.Equal(Content.Base.Scenes.Count, handle.Index);
        Assert.Equal("long-night:dark-room", Modded.Scenes[handle].Name);
        Assert.True(Modded.IsScene("long-night:dark-room"));
        Assert.False(Content.Base.IsScene("long-night:dark-room"));
    }

    [Fact]
    public void A_replaced_base_scene_plays_the_mod_s_version_and_the_base_keeps_its_own()
    {
        using var modded = new SimulationHost(Modded.CreateScene(TestPatternScene.Name, 1));
        using var plain = new SimulationHost(Content.Base.CreateScene(TestPatternScene.Name, 1));
        using var shifted = new SimulationHost(Content.Base.CreateScene(TestPatternScene.Name, 2));

        Assert.Equal(shifted.StateHash(), modded.StateHash());
        Assert.NotEqual(plain.StateHash(), modded.StateHash());
    }

    [Fact]
    public void The_shell_plays_a_mod_s_scene_and_its_log_replays_with_the_same_content()
    {
        using var session = new PlaySession(new MemorySettingsStore(), new Settings(), "long-night:dark-room", 1, Modded);
        for (var i = 0; i < 60; i++)
        {
            session.AdvanceFrame(new TickInput(TickInput.MoveMax, (sbyte)(i % 3 == 0 ? 60 : 0), 0, 0, InputActions.None));
        }

        using var replay = Replay.Simulate(Modded, InputLog.Parse(session.Log().ToString()));

        Assert.Equal(session.Host.StateHash(), replay.StateHash());
        Assert.Throws<ArgumentException>(() => Replay.Simulate(Content.Base, session.Log()));
    }
}
