using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Audio;

public class SoundCuesTests
{
    private static readonly TickInput East = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);

    [Fact]
    public void A_cue_is_kept_once_until_taken_counting_its_raises_at_the_raise_nearest_the_wizard()
    {
        var cues = new SoundCues();
        cues.Raise(SoundCue.Steam, 40, -30);
        cues.Raise(SoundCue.Click);
        cues.Raise(SoundCue.Steam, -5, 2);
        cues.Raise(SoundCue.Steam, 90, 0);
        var taken = new List<CueEvent>();

        cues.TakeInto(taken);

        Assert.Equal([new CueEvent(SoundCue.Steam, -5, 2, 3), new CueEvent(SoundCue.Click, 0, 0, 1)], taken);
        Assert.Empty(cues.Pending);
        cues.Raise(SoundCue.Steam, 7, 7);
        taken.Clear();
        cues.TakeInto(taken);
        Assert.Equal([new CueEvent(SoundCue.Steam, 7, 7, 1)], taken);
    }

    [Fact]
    public void Cues_are_named_for_their_baked_files()
    {
        Assert.Equal("menu-open", SoundCues.FileName(SoundCue.MenuOpen));
        Assert.Equal("steam", SoundCues.FileName(SoundCue.Steam));
        Assert.Equal(Enum.GetValues<SoundCue>().Length, Enum.GetValues<SoundCue>().Select(SoundCues.FileName).Distinct().Count());
    }

    [Theory]
    [InlineData(MaterialId.Fire, MaterialId.Water, SoundCue.Steam)]
    [InlineData(MaterialId.Fire, MaterialId.Oil, SoundCue.Ignite)]
    [InlineData(MaterialId.Spark, MaterialId.Sand, SoundCue.Glaze)]
    [InlineData(MaterialId.Spark, MaterialId.Masonry, SoundCue.Shatter)]
    public void Reactions_sound_by_what_they_make(MaterialId active, MaterialId other, SoundCue cue)
    {
        Assert.Equal(cue, SoundCues.Of(MaterialCatalog.RuleFor(active, other)!, other));
    }

    [Theory]
    [InlineData(MaterialId.Water, SoundCue.FootstepWet)]
    [InlineData(MaterialId.Flagstone, SoundCue.FootstepHard)]
    [InlineData(MaterialId.Moss, SoundCue.FootstepSoft)]
    public void Footsteps_sound_by_the_ground_underfoot(MaterialId underfoot, SoundCue cue)
    {
        Assert.Equal(cue, SoundCues.Footstep(underfoot));
    }

    [Fact]
    public void Walking_sounds_footsteps_and_standing_still_does_not()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var heard = new List<CueEvent>();
        host.Run(60);
        room.Cues.TakeInto(heard);
        Assert.DoesNotContain(heard, e => IsFootstep(e.Cue));

        for (var i = 0; i < 60; i++)
        {
            host.Step(East);
        }

        room.Cues.TakeInto(heard);
        Assert.Contains(heard, e => IsFootstep(e.Cue));
    }

    [Fact]
    public void The_pause_menu_sounds_opening_moving_and_taking_an_entry()
    {
        using var session = new PlaySession(new MemorySettingsStore(), new Settings(), RoomScene.Name, 1, Content.Base);
        var heard = new List<SoundCue>();
        void Frame(InputActions actions, sbyte moveY = 0) => session.AdvanceFrame(new TickInput(0, moveY, 0, 0, actions), scene =>
        {
            var events = new List<CueEvent>();
            scene.Cues.TakeInto(events);
            heard.AddRange(events.Select(e => e.Cue).Where(c => !IsFootstep(c)));
        });
        Frame(InputActions.None);
        heard.Clear();

        Frame(InputActions.Pause);
        Assert.Equal([SoundCue.MenuOpen], heard);
        Frame(InputActions.None, TickInput.MoveMax);
        Frame(InputActions.None);
        Assert.Contains(SoundCue.MenuMove, heard);
        Frame(InputActions.Pause);

        Assert.False(session.Menu.IsOpen);
        Assert.Equal(SoundCue.Click, heard[^1]);
    }

    private static bool IsFootstep(SoundCue cue) => cue is SoundCue.FootstepSoft or SoundCue.FootstepHard or SoundCue.FootstepWet;
}
