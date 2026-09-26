using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>The Wizard casting in the test Room: from the held focus along the Aim, at the Training Dummies, only while the cast input is held.</summary>
public class WandRoomTests
{
    private const short East = 1024;
    private const short West = 3072;

    private static TickInput Casting(short aim) => new(0, 0, 0, 0, InputActions.Cast, aim);

    private static List<(Position At, Projectile Projectile)> Flying(RoomScene room)
    {
        var all = new List<(Position, Projectile)>();
        room.World.Query(new QueryDescription().WithAll<Projectile, Position>(), (ref Position at, ref Projectile p) => all.Add((at, p)));
        return all;
    }

    private static int DamageDealt(RoomScene room)
    {
        var taken = 0;
        room.World.Query(new QueryDescription().WithAll<Dummy>(), (ref Dummy d) => taken += d.Taken);
        return taken;
    }

    [Fact]
    public void Nothing_is_cast_until_the_cast_input_is_held()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;

        host.Step(new TickInput(0, 0, 0, 0, InputActions.None, East));

        Assert.Empty(Flying(room));
        Assert.Equal(room.Wand.MaxMana, room.Wand.Mana);
    }

    [Fact]
    public void A_cast_leaves_from_the_held_focus_along_the_aim_and_spends_mana()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var feet = room.WizardPosition;

        host.Step(Casting(West));

        var (at, p) = Assert.Single(Flying(room));
        Assert.True(p.Vx < 0 && Math.Abs(p.Vy) < p.Vx / -4, "The Spark Bolt flies west, within its Spread.");
        Assert.Equal(feet.Y + p.Vy, at.Y);
        Assert.Equal(feet.X - (WandSystem.FocusSide * Position.SubCells) + p.Vx, at.X);
        Assert.True(room.World.Get<Wizard>(FindWizard(room)).FacingLeft);
        Assert.Equal(room.Wand.MaxMana - (5 * Wand.ManaUnit), room.Wand.Mana);
    }

    [Fact]
    public void Holding_the_cast_input_casts_on_every_tick_the_wand_is_ready_and_raises_the_cast_sound()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var heard = new List<CueEvent>();
        var casts = 0;

        for (var i = 0; i < 120; i++)
        {
            var before = room.Wand.Wait;
            host.Step(Casting(East));
            room.Cues.TakeInto(heard);
            casts += before <= 1 && room.Wand.Wait > 0 && room.Wand.WaitLength == room.Wand.Wait ? 1 : 0;
        }

        Assert.True(casts >= 5, $"Only {casts} casts in two seconds.");
        Assert.Contains(heard, e => e.Cue == SoundCue.Cast);
    }

    [Fact]
    public void A_dodge_roll_holds_the_wand_until_it_lands()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var heard = new List<CueEvent>();

        host.Step(Casting(East) with { Actions = InputActions.Cast | InputActions.Dodge });
        for (var i = 1; i < WizardSystem.RollTicks - 1; i++)
        {
            host.Step(Casting(East));
            room.Cues.TakeInto(heard);
            Assert.Empty(Flying(room));
        }

        host.Step(Casting(East));
        Assert.Single(Flying(room));
        Assert.Contains(heard, e => e.Cue == SoundCue.Roll);
    }

    [Fact]
    public void Spells_cast_at_a_training_dummy_hit_it()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1));
        var room = (RoomScene)host.Scene;
        var dummy = Position.FromCells(64, -24);
        var from = WandSystem.Focus(room.WizardPosition, facingLeft: false);
        var aim = (short)IntMath.Angle(dummy.X - from.X, dummy.Y - from.Y);
        var heard = new List<CueEvent>();

        for (var i = 0; i < 90; i++)
        {
            host.Step(Casting(aim));
            room.Cues.TakeInto(heard);
        }

        Assert.True(DamageDealt(room) >= 3);
        Assert.Contains(heard, e => e.Cue == SoundCue.Impact);
        Assert.Contains(heard, e => e.Cue == SoundCue.Hit);
    }

    [Fact]
    public void Casting_replays_exactly()
    {
        TickInput At(int i) => new((sbyte)(i % 90 < 45 ? 60 : -60), 0, 0, 0, i % 50 < 35 ? InputActions.Cast : InputActions.None, (short)(i * 37 % Turns.Whole));
        using var a = new SimulationHost(new RoomScene(3, Content.Base, deck: TestDecks.Fighting));
        using var b = new SimulationHost(new RoomScene(3, Content.Base, deck: TestDecks.Fighting));

        for (var i = 0; i < 400; i++)
        {
            a.Step(At(i));
            b.Step(At(i));
        }

        Assert.Equal(a.StateHash(), b.StateHash());
        Assert.NotEqual(((RoomScene)a.Scene).Wand.MaxMana, ((RoomScene)a.Scene).Wand.Mana);
    }

    [Fact]
    public void The_hud_and_reticle_are_drawn_still_over_the_presented_frame()
    {
        using var host = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 1, TestArt.Atlas));
        var room = (RoomScene)host.Scene;
        host.Step(Casting(East));
        var frame = Framebuffer.CreateWorld();

        room.Present(frame, 300, 100, 128);

        Assert.Equal(255, frame[WandHud.Margin + 2, frame.Height - WandHud.Margin - 2].A);
        Assert.Equal(255, frame[300, 100].A);
    }

    private static Entity FindWizard(RoomScene room)
    {
        var found = Entity.Null;
        room.World.Query(new QueryDescription().WithAll<Wizard>(), (Entity e) => found = e);
        return found;
    }
}
