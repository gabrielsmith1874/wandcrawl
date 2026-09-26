using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Ui;

public class WandEditorTests
{
    private static readonly TickInput Edit = new(0, 0, 0, 0, InputActions.Edit);
    private static readonly TickInput Right = new(TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Left = new(-TickInput.MoveMax, 0, 0, 0, InputActions.None);
    private static readonly TickInput Confirm = new(0, 0, 0, 0, InputActions.Confirm);

    // Ten places, eight of them filled, so moves, swaps and the drop well have room to act.
    private static readonly WandStats Stats = BaseSpells.StartingStats with { Capacity = 10 };

    private static Wand Starting() => BaseSpells.Make(
        Content.Base,
        Stats,
        [BaseSpells.SparkBolt, BaseSpells.BouncingBurst, BaseSpells.FireTrail, BaseSpells.SparkBolt, BaseSpells.DoubleSpell, BaseSpells.DamagePlus, BaseSpells.SparkBoltWithTrigger, BaseSpells.BouncingBurst],
        new Rng(1));

    private static string?[] Keys(Wand wand) => [.. wand.Places.Select(p => p is { } id ? Content.Base.Spells[id].Id.Key : null)];

    private static WandEditor Opened(Wand wand)
    {
        var editor = new WandEditor();
        editor.Step(Edit, wand, EditRefusal.None);
        Assert.True(editor.IsOpen);
        return editor;
    }

    /// <summary>A press of <paramref name="input"/>, then a tick with nothing held, so the next press is an edge.</summary>
    private static void Press(WandEditor editor, Wand wand, TickInput input)
    {
        editor.Step(input, wand, EditRefusal.None);
        editor.Step(default, wand, EditRefusal.None);
    }

    private static TickInput Pointer(int place, InputActions actions)
    {
        var (x, y) = WandEditor.SlotCenter(place, Stats.Capacity);
        return new TickInput(0, 0, (short)x, (short)y, actions);
    }

    [Fact]
    public void Edit_opens_the_editor_on_the_first_place_and_again_closes_it()
    {
        var wand = Starting();
        var editor = Opened(wand);

        Assert.Equal(0, editor.Highlight);
        editor.Step(default, wand, EditRefusal.None);
        Assert.True(editor.IsOpen);

        editor.Step(Edit, wand, EditRefusal.None);
        Assert.False(editor.IsOpen);
    }

    [Theory]
    [InlineData(EditRefusal.Enemies)]
    [InlineData(EditRefusal.NotInRoom)]
    public void A_refused_edit_stays_closed_and_says_why_for_a_while(EditRefusal refusal)
    {
        var wand = Starting();
        var editor = new WandEditor();

        editor.Step(Edit, wand, refusal);

        Assert.False(editor.IsOpen);
        Assert.Equal(refusal, editor.Refused);
        Assert.Equal(WandEditor.RefusalTicks, editor.RefusedTicks);
        for (var i = 0; i < WandEditor.RefusalTicks; i++)
        {
            editor.Step(default, wand, refusal);
        }

        Assert.Equal(0, editor.RefusedTicks);
    }

    [Fact]
    public void Keys_pick_a_spell_up_carry_it_along_and_swap_it_into_place()
    {
        var wand = Starting();
        var before = Keys(wand);
        var editor = Opened(wand);

        Press(editor, wand, Confirm);
        Assert.Equal(0, editor.Held);
        Press(editor, wand, Right);
        Press(editor, wand, Right);
        Press(editor, wand, Confirm);

        Assert.Equal(-1, editor.Held);
        Assert.Equal(2, editor.Highlight);
        Assert.Equal([before[2], before[1], before[0], .. before[3..]], Keys(wand));
    }

    [Fact]
    public void A_held_move_steps_the_highlight_once_and_it_wraps_through_the_drop_well()
    {
        var wand = Starting();
        var editor = Opened(wand);

        editor.Step(Left, wand, EditRefusal.None);
        editor.Step(Left, wand, EditRefusal.None);

        Assert.Equal(WandEditor.Well(wand), editor.Highlight);
        Press(editor, wand, Right);
        Assert.Equal(0, editor.Highlight);
    }

    [Fact]
    public void A_spell_carried_to_the_drop_well_leaves_the_wand()
    {
        var wand = Starting();
        var editor = Opened(wand);
        Press(editor, wand, Right);

        Press(editor, wand, Confirm);
        Press(editor, wand, Left);
        Press(editor, wand, Left);
        editor.Step(Confirm, wand, EditRefusal.None);

        Assert.Equal(BaseSpells.BouncingBurst, Content.Base.Spells[editor.Dropped!.Value].Id.Key);
        Assert.Null(wand.Places[1]);
        editor.Step(default, wand, EditRefusal.None);
        Assert.Null(editor.Dropped);
    }

    [Fact]
    public void Confirm_on_an_empty_place_picks_nothing_up()
    {
        var wand = Starting();
        var editor = Opened(wand);
        Press(editor, wand, Left);
        Press(editor, wand, Left);

        Press(editor, wand, Confirm);

        Assert.Null(wand.Places[editor.Highlight]);
        Assert.Equal(-1, editor.Held);
    }

    [Fact]
    public void The_mouse_drags_a_spell_onto_another_place_to_swap_them()
    {
        var wand = Starting();
        var before = Keys(wand);
        var editor = Opened(wand);

        editor.Step(Pointer(0, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(3, InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(3, InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal([before[3], before[1], before[2], before[0], .. before[4..]], Keys(wand));
        Assert.Equal(-1, editor.Held);
    }

    [Fact]
    public void A_click_holds_a_spell_and_a_click_on_another_place_puts_it_there()
    {
        var wand = Starting();
        var before = Keys(wand);
        var editor = Opened(wand);

        editor.Step(Pointer(1, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(1, InputActions.PointerReleased), wand, EditRefusal.None);
        Assert.Equal(1, editor.Held);
        editor.Step(Pointer(9, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(9, InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Null(wand.Places[1]);
        Assert.Equal(before[1], Keys(wand)[9]);
        Assert.Equal(-1, editor.Held);
    }

    [Fact]
    public void Pad_A_after_a_stick_step_acts_on_the_highlight_not_the_slot_under_the_resting_cursor()
    {
        var wand = Starting();
        var before = Keys(wand);
        var editor = new WandEditor();
        editor.Step(Pointer(3, InputActions.Edit), wand, EditRefusal.None);
        editor.Step(Pointer(3, InputActions.None), wand, EditRefusal.None);
        editor.Step(new TickInput(TickInput.MoveMax, 0, Pointer(3, 0).PointerX, Pointer(3, 0).PointerY, InputActions.None), wand, EditRefusal.None);
        Assert.Equal(1, editor.Highlight);

        var padA = InputActions.Confirm | InputActions.PointerPressed | InputActions.PointerHeld;
        editor.Step(Pointer(3, padA), wand, EditRefusal.None);
        editor.Step(Pointer(3, InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal(1, editor.Held);
        Assert.Equal(1, editor.Highlight);
        Assert.False(editor.Dragging);
        Assert.Equal(before, Keys(wand));
    }

    [Fact]
    public void A_mouse_click_on_a_slot_acts_there_even_if_the_pointer_has_not_moved_since_opening()
    {
        var wand = Starting();
        var editor = new WandEditor();
        editor.Step(Pointer(3, InputActions.Edit), wand, EditRefusal.None);

        editor.Step(Pointer(3, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);

        Assert.Equal(3, editor.Held);
        Assert.Equal(3, editor.Highlight);
    }

    [Fact]
    public void A_drag_onto_the_drop_well_drops_and_a_release_elsewhere_puts_the_spell_back()
    {
        var wand = Starting();
        var before = Keys(wand);
        var editor = Opened(wand);
        var well = WandEditor.Well(wand);

        editor.Step(Pointer(2, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(new TickInput(0, 0, 4, 4, InputActions.PointerReleased), wand, EditRefusal.None);
        Assert.Equal(before, Keys(wand));
        Assert.Equal(-1, editor.Held);

        editor.Step(Pointer(2, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(well, InputActions.PointerReleased), wand, EditRefusal.None);
        Assert.Null(wand.Places[2]);
        Assert.NotNull(editor.Dropped);
    }

    [Fact]
    public void Closing_with_a_spell_held_changes_nothing_and_the_state_is_hashed()
    {
        var wand = Starting();
        var before = Keys(wand);
        var editor = Opened(wand);
        Press(editor, wand, Confirm);
        var holding = Hash(editor);

        editor.Step(Edit, wand, EditRefusal.None);

        Assert.Equal(before, Keys(wand));
        Assert.Equal(-1, editor.Held);
        Assert.NotEqual(holding, Hash(editor));
    }

    [Fact]
    public void The_screen_draws_the_whole_wand_and_the_refusal_within_the_frame()
    {
        var wand = Starting();
        var editor = Opened(wand);
        var target = Framebuffer.CreateWorld();
        var view = new WandEditorView(new UiArt(PlaceholderAtlas.Create()), Content.Base.Spells);

        view.Draw(target, editor, wand, 200, 100);

        Assert.Contains(target.Pixels.ToArray(), p => p == UiDraw.Gold);
        var refused = new WandEditor();
        refused.Step(Edit, wand, EditRefusal.Enemies);
        var plain = Framebuffer.CreateWorld();
        view.Draw(plain, refused, wand, 0, 0);
        Assert.Contains(plain.Pixels.ToArray(), p => p == UiDraw.Danger);
    }

    private static ulong Hash(WandEditor editor)
    {
        var hasher = new StateHasher();
        editor.AddTo(hasher);
        return hasher.Value;
    }
}
