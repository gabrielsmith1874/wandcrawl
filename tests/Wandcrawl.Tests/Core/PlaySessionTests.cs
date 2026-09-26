using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core;

public class PlaySessionTests
{
    private static readonly TickInput Confirm = new(0, 0, 0, 0, InputActions.Confirm);
    private static readonly TickInput Pause = new(0, 0, 0, 0, InputActions.Pause);
    private static readonly TickInput East = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);

    [Fact]
    public void The_pause_menu_freezes_the_scene_and_runs_no_tick_until_resumed()
    {
        using var session = Session();
        for (var i = 0; i < 60; i++)
        {
            session.AdvanceFrame(East);
        }

        session.AdvanceFrame(East with { Actions = InputActions.Pause });
        Assert.True(session.Menu.IsOpen);
        var (hash, ticks, inputs) = (session.Host.StateHash(), session.Host.Tick, session.Host.Inputs.Count);
        for (var i = 0; i < 120; i++)
        {
            session.AdvanceFrame(i % 2 == 0 ? East : East with { Actions = InputActions.PointerPressed });
        }

        Assert.Equal(hash, session.Host.StateHash());
        Assert.Equal(ticks, session.Host.Tick);
        Assert.Equal(inputs, session.Host.Inputs.Count);

        session.AdvanceFrame(Pause);
        Assert.False(session.Menu.IsOpen);
        session.AdvanceFrame(East);
        Assert.Equal(ticks + 1, session.Host.Tick);
        Assert.DoesNotContain(session.Host.Inputs, i => i.Has(InputActions.Pause));
    }

    [Fact]
    public void Settings_changed_in_the_menu_are_saved_at_once_and_reach_the_scene()
    {
        var store = new MemorySettingsStore();
        using (var session = Session(store))
        {
            session.AdvanceFrame(Pause);
            session.AdvanceFrame(new TickInput(0, TickInput.MoveMax, 0, 0, InputActions.None));
            session.AdvanceFrame(Confirm);
            Assert.Equal(MenuPage.Settings, session.Menu.Page);
            session.AdvanceFrame(new TickInput(-TickInput.MoveMax, 0, 0, 0, InputActions.None));
            Assert.Equal(session.Settings, session.Scene.Settings);
        }

        Assert.Equal(new Settings().MasterVolume - 10, SettingsFile.Load(store).MasterVolume);
    }

    [Fact]
    public void Restart_makes_the_scene_again_on_the_next_seed_and_quit_asks_to_leave()
    {
        using var session = Session(seed: 5);
        session.AdvanceFrame(East);
        var before = session.Host;

        Choose(session, "RESTART");
        session.AdvanceFrame(new TickInput(0, -TickInput.MoveMax, 0, 0, InputActions.None));
        session.AdvanceFrame(Confirm);

        Assert.False(session.Menu.IsOpen);
        Assert.Equal(6UL, session.Seed);
        Assert.NotSame(before, session.Host);
        Assert.Equal(0, session.Host.Tick);

        Choose(session, "QUIT GAME");
        Assert.True(session.QuitRequested);
    }

    [Fact]
    public void The_log_names_the_scene_and_seed_and_replays_to_the_same_state()
    {
        using var session = Session(seed: 3);
        for (var i = 0; i < 90; i++)
        {
            session.AdvanceFrame(new TickInput((sbyte)((i * 41 % 255) - 127), 0, 0, 0, InputActions.None));
        }

        var log = session.Log();
        using var replay = Replay.Simulate(Content.Base, InputLog.Parse(log.ToString()));

        Assert.Equal((RoomScene.Name, 3UL), (log.Scene, log.Seed));
        Assert.Equal(session.Host.StateHash(), replay.StateHash());
    }

    [Fact]
    public void An_unknown_scene_is_refused() =>
        Assert.Throws<ArgumentException>(() => new PlaySession(new MemorySettingsStore(), new Settings(), "nowhere", 1, Content.Base));

    private static PlaySession Session(ISettingsStore? store = null, ulong seed = 1) =>
        new(store ?? new MemorySettingsStore(), new Settings(), RoomScene.Name, seed, Content.Base);

    /// <summary>Opens the menu and takes its main entry <paramref name="entry"/>.</summary>
    private static void Choose(PlaySession session, string entry)
    {
        session.AdvanceFrame(Pause);
        var index = session.Menu.Entries.ToList().IndexOf(entry);
        Assert.True(index >= 0, entry);
        for (var i = 0; i < index; i++)
        {
            session.AdvanceFrame(new TickInput(0, TickInput.MoveMax, 0, 0, InputActions.None));
            session.AdvanceFrame(default);
        }

        session.AdvanceFrame(Confirm);
    }
}
