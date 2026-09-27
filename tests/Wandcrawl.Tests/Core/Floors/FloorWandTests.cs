using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Floors;

/// <summary>The Wand on a Floor: Pedestals found, and the Wand Editing Screen opened, refused, and holding the world.</summary>
public sealed class FloorWandTests : IDisposable
{
    private static readonly TickInput Edit = new(0, 0, 0, 0, InputActions.Edit);
    private static readonly TickInput Confirm = new(0, 0, 0, 0, InputActions.Confirm);
    private static readonly TickInput Right = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Left = new(-TickInput.MoveMax, 0, 0, 0, InputActions.None);

    // Two Spark Bolts, so the editing screen has a pair to combine.
    private readonly SimulationHost _host = new(new FloorScene(1, Content.Base, deck: [BaseSpells.SparkBolt, BaseSpells.SparkBolt]));

    private FloorScene Scene => (FloorScene)_host.Scene;

    public void Dispose() => _host.Dispose();

    private List<(LooseSpell Spell, Position At)> Lying()
    {
        var lying = new List<(LooseSpell, Position)>();
        foreach (ref var chunk in Scene.World.Query(LooseSpellSystem.Lying))
        {
            for (var i = 0; i < chunk.Count; i++)
            {
                lying.Add((chunk.GetSpan<LooseSpell>()[i], chunk.GetSpan<Position>()[i]));
            }
        }

        return lying;
    }

    /// <summary>A press of <paramref name="input"/>, then a tick with nothing held and the pointer left where it was, so only the keys move the highlight.</summary>
    private void Press(TickInput input)
    {
        _host.Step(input);
        _host.Step(new TickInput(0, 0, input.PointerX, input.PointerY, InputActions.None));
    }

    private void WalkUntil(Func<bool> done, Func<TickInput> input)
    {
        while (!done())
        {
            Assert.True(_host.Tick < 20_000, $"The walk stuck at {Scene.WizardPosition}.");
            _host.Step(input());
        }
    }

    private List<SoundCue> Heard()
    {
        var events = new List<CueEvent>();
        Scene.Cues.TakeInto(events);
        return [.. events.Select(e => e.Cue)];
    }

    [Fact]
    public void Each_pedestal_of_the_floor_holds_its_spell_as_a_loose_spell()
    {
        var pedestals = Pedestal.Of(Scene.Floor.Plan, Content.Base.Spells);

        Assert.Equal(
            pedestals.Select(p => (p.Spell, p.X, p.Y, true)),
            Lying().Select(l => (l.Spell.Spell, l.At.CellX, l.At.CellY, l.Spell.OnPedestal)));
    }

    [Fact]
    public void Walking_up_to_a_pedestal_puts_its_spell_in_the_wand_where_it_fits()
    {
        var plan = Scene.Floor.Plan;
        var pedestal = Pedestal.Of(plan, Content.Base.Spells)[0];
        var route = FloorRoute.Between(plan, plan.Start, pedestal.Room);
        int Held() => Scene.Wand.Slots.Count(s => s == pedestal.Spell);
        var before = Held();
        WalkUntil(() => route.Done, () => route.Next(Scene.WizardPosition));
        Assert.Equal(before, Held());
        Heard();

        WalkUntil(() => Held() > before, () => new TickInput(0, -TickInput.MoveMax / 2, 0, 0, InputActions.None));

        Assert.Equal(before + 1, Held());
        Assert.Equal(Pedestal.PerFloor - 1, Lying().Count);
        Assert.Contains(SoundCue.SpellFound, Heard());
    }

    [Fact]
    public void A_full_wand_in_reach_of_a_pedestal_says_wand_full_and_leaves_the_spell()
    {
        var plan = Scene.Floor.Plan;
        var pedestal = Pedestal.Of(plan, Content.Base.Spells)[0];
        var at = Position.FromCells(pedestal.X, pedestal.Y);
        var last = -1;
        while (Scene.Wand.HasRoomFor(pedestal.Spell))
        {
            last = Scene.Wand.Put(pedestal.Spell);
        }

        var route = FloorRoute.Between(plan, plan.Start, pedestal.Room);
        WalkUntil(() => route.Done, () => route.Next(Scene.WizardPosition));
        WalkUntil(() => LooseSpellSystem.InReach(Scene.WizardPosition, at), () => new TickInput(0, -TickInput.MoveMax / 2, 0, 0, InputActions.None));
        _host.Step();
        Assert.Equal(Pedestal.PerFloor, Lying().Count);

        var full = Framebuffer.CreateWorld();
        Scene.Render(full);
        Scene.Wand.Take(last);
        var free = Framebuffer.CreateWorld();
        Scene.Render(free);

        Assert.True(Danger(full) > Danger(free), "WAND FULL shows only while the Wand is full.");
    }

    private static int Danger(Framebuffer target) => target.Pixels.ToArray().Count(p => p == UiDraw.Danger);

    [Fact]
    public void The_editing_screen_holds_the_world_still_while_its_changes_reach_the_wand()
    {
        _host.Step(new TickInput(0, 0, 0, 0, InputActions.Cast, 1024));
        var before = Scene.Wand.Places.ToArray();
        _host.Step(Edit);
        var (at, mana, hash) = (Scene.WizardPosition, Scene.Wand.Mana, Scene.Layer.Tick);

        for (var i = 0; i < 30; i++)
        {
            _host.Step(new TickInput(0, TickInput.MoveMax, 0, 0, InputActions.Cast, 1024));
        }

        Assert.True(Scene.Editor.IsOpen);
        Assert.Equal((at, mana, hash), (Scene.WizardPosition, Scene.Wand.Mana, Scene.Layer.Tick));

        // The move held down stepped the highlight to the first Socket; up is back on the first place.
        Press(new TickInput(0, -TickInput.MoveMax, 0, 0, InputActions.None));
        Press(Confirm);
        Press(Right);
        Press(Confirm);
        Assert.Equal([null, before[1], .. before[2..]], Scene.Wand.Places);
        Assert.Equal(Scene.Wand.Stats.Sockets + 1, Scene.Wand.SocketsOf(1));

        _host.Step(Edit);
        _host.Step(Right);
        Assert.False(Scene.Editor.IsOpen);
        Assert.NotEqual(at, Scene.WizardPosition);
        Assert.NotEqual(mana, Scene.Wand.Mana);
    }

    [Fact]
    public void Editing_is_refused_in_a_guarded_room_and_in_a_passage()
    {
        var plan = Scene.Floor.Plan;
        Scene.Floor.Guard(plan.Start);
        _host.Step(Edit);
        Assert.False(Scene.Editor.IsOpen);
        Assert.Equal(EditRefusal.Enemies, Scene.Editor.Refused);
        Assert.Contains(SoundCue.Refused, Heard());

        Scene.Floor.Clear(plan.Start);
        var route = FloorRoute.Between(plan, plan.Start, plan.Beyond(plan.Rooms[plan.Start].Doors[0]));
        WalkUntil(() => Scene.Floor.Current < 0, () => route.Next(Scene.WizardPosition));
        _host.Step(Edit);

        Assert.False(Scene.Editor.IsOpen);
        Assert.Equal(EditRefusal.NotInRoom, Scene.Editor.Refused);
    }

    [Fact]
    public void Editing_is_refused_while_a_rooms_enemies_live_and_opens_once_they_are_slain()
    {
        var plan = Scene.Floor.Plan;
        var room = plan.Beyond(plan.Rooms[plan.Start].Doors[0]);
        var route = FloorRoute.Between(plan, plan.Start, room);
        WalkUntil(() => Scene.Encounters.HasSpawned(room), () => route.Next(Scene.WizardPosition));
        Press(Edit);
        Assert.False(Scene.Editor.IsOpen);
        Assert.Equal(EditRefusal.Enemies, Scene.Editor.Refused);

        _host.Run(EncounterSystem.SpawnTicks);
        SetHealth(new QueryDescription().WithAll<Enemy, Health>(), 0);
        _host.Step();
        Assert.False(Scene.Floor.IsGuarded(room));
        _host.Step(Edit);

        Assert.True(Scene.Editor.IsOpen);
    }

    [Fact]
    public void The_editing_screen_stays_shut_on_the_game_over_screen()
    {
        _host.Step();
        SetHealth(new QueryDescription().WithAll<Wizard, Health>(), 0);
        _host.Step();
        Assert.True(Scene.Over);
        Heard();

        Press(Edit);

        Assert.False(Scene.Editor.IsOpen);
        Assert.Equal(EditRefusal.None, Scene.Editor.Refused);
        Assert.DoesNotContain(SoundCue.Refused, Heard());
    }

    private void SetHealth(QueryDescription bodies, int points)
    {
        foreach (ref var chunk in Scene.World.Query(bodies))
        {
            foreach (ref var health in chunk.GetSpan<Health>()[..chunk.Count])
            {
                health.Points = points;
            }
        }
    }

    [Fact]
    public void A_spell_dropped_lies_at_the_wizards_feet_and_is_taken_back_once_it_stepped_away()
    {
        var dropped = Scene.Wand.Places[0];
        var lying = Lying().Count;
        Press(Edit);
        Press(Confirm);
        while (Scene.Editor.Highlight != WandEditor.Well(Scene.Wand))
        {
            Assert.True(_host.Tick < 100, "The highlight never reached the drop well.");
            Press(Right);
        }

        Press(Confirm);
        Press(Edit);

        Assert.Null(Scene.Wand.Places[0]);
        var loose = Assert.Single(Lying(), l => !l.Spell.OnPedestal);
        Assert.Equal(dropped, loose.Spell.Spell);
        Assert.Equal((Scene.WizardPosition.CellX, Scene.WizardPosition.CellY), (loose.At.CellX, loose.At.CellY));

        var from = Scene.WizardPosition;
        WalkUntil(() => !LooseSpellSystem.InReach(Scene.WizardPosition, from), () => Right);
        _host.Step();
        Assert.Null(Scene.Wand.Places[0]);
        WalkUntil(() => Scene.Wand.Places[0] is not null, () => Left);

        Assert.Equal(dropped, Scene.Wand.Places[0]);
        Assert.Equal(lying, Lying().Count);
    }
}
