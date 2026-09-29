using Wandcrawl.Core.Audio;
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
    private static readonly TickInput Down = new(0, TickInput.MoveMax, 0, 0, InputActions.None);
    private static readonly TickInput Up = new(0, -TickInput.MoveMax, 0, 0, InputActions.None);
    private static readonly TickInput Confirm = new(0, 0, 0, 0, InputActions.Confirm);

    // Eight places of two Sockets, five of them filled, most with Modifiers, so moves, swaps and the drop well have room to act.
    private static readonly WandStats Stats = BaseSpells.StartingStats with { Capacity = 8, Sockets = 2 };

    private static Wand Filled() => BaseSpells.Make(
        Content.Base,
        Stats,
        ["spark-bolt+damage-plus", "bouncing-burst+trigger/spark-bolt", "spark-bolt+fire-trail", "bouncing-burst", "spark-bolt+projectile-plus"],
        new Rng(1));

    private static IReadOnlyList<string> Spelled(Wand wand) => BaseSpells.Spell(Content.Base.Spells, wand);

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

    private static TickInput Pointer(Wand wand, int slot, InputActions actions)
    {
        var (x, y) = WandEditor.SlotCenter(slot, wand);
        return new TickInput(0, 0, (short)x, (short)y, actions);
    }

    /// <summary>Clicks slot <paramref name="slot"/>: a press and a release there.</summary>
    private static void Click(WandEditor editor, Wand wand, int slot)
    {
        editor.Step(Pointer(wand, slot, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, slot, InputActions.PointerReleased), wand, EditRefusal.None);
    }

    [Fact]
    public void Edit_opens_the_editor_on_the_first_place_and_again_closes_it()
    {
        var wand = Filled();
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
        var wand = Filled();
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
    public void Keys_pick_a_projectile_up_carry_it_along_and_swap_it_into_place_with_its_modifiers()
    {
        var wand = Filled();
        var editor = Opened(wand);

        Press(editor, wand, Confirm);
        Assert.Equal(0, editor.Held);
        Press(editor, wand, Right);
        Press(editor, wand, Right);
        Press(editor, wand, Right);
        Press(editor, wand, Confirm);

        Assert.Equal(-1, editor.Held);
        Assert.Equal(3, editor.Highlight);
        Assert.Equal(["bouncing-burst", "bouncing-burst+trigger/spark-bolt", "spark-bolt+fire-trail", "spark-bolt+damage-plus", "spark-bolt+projectile-plus"], Spelled(wand));
    }

    [Fact]
    public void A_projectile_put_down_on_the_same_projectile_ranks_it_up_with_a_socket_more_and_a_chime()
    {
        var wand = Filled();
        var editor = Opened(wand);
        var socket = wand.SocketSlot(2, Stats.Sockets);
        Assert.False(WandEditor.Shows(socket, wand));

        Click(editor, wand, 0);
        editor.Step(Pointer(wand, 2, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);

        Assert.Equal((-1, SoundCue.SpellFound), (editor.Held, editor.Sound));
        Assert.Equal(["-+damage-plus", "bouncing-burst+trigger/spark-bolt", "spark-bolt*2+fire-trail", "bouncing-burst", "spark-bolt+projectile-plus"], Spelled(wand));
        Assert.True(WandEditor.Shows(socket, wand));
        Assert.Equal(socket, WandEditor.SlotUnder(WandEditor.SlotCenter(socket, wand).X, WandEditor.SlotCenter(socket, wand).Y, wand));
    }

    [Fact]
    public void A_modifier_put_down_on_the_same_modifier_combines_them_with_a_chime()
    {
        var wand = BaseSpells.Make(Content.Base, Stats, ["spark-bolt+projectile-plus", "bouncing-burst+projectile-plus"], new Rng(1));
        var editor = Opened(wand);

        Click(editor, wand, wand.SocketSlot(0, 0));
        editor.Step(Pointer(wand, wand.SocketSlot(1, 0), InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);

        Assert.Equal((-1, SoundCue.SpellFound), (editor.Held, editor.Sound));
        Assert.Equal(["spark-bolt", "bouncing-burst+projectile-plus*2"], Spelled(wand));
    }

    [Fact]
    public void A_held_move_steps_the_highlight_once_down_the_sockets_and_never_wraps()
    {
        var wand = Filled();
        var editor = Opened(wand);

        editor.Step(Left, wand, EditRefusal.None);
        Assert.Equal(0, editor.Highlight);

        editor.Step(Down, wand, EditRefusal.None);
        editor.Step(Down, wand, EditRefusal.None);
        Assert.Equal(wand.SocketSlot(0, 0), editor.Highlight);

        editor.Step(default, wand, EditRefusal.None);
        Press(editor, wand, Down);
        Assert.Equal(wand.SocketSlot(0, 1), editor.Highlight);
        Press(editor, wand, Up);
        Press(editor, wand, Up);
        Assert.Equal(0, editor.Highlight);
    }

    [Fact]
    public void Down_from_a_trigger_s_socket_reaches_its_payload_hung_just_below_it()
    {
        var wand = Filled();
        var editor = Opened(wand);
        Press(editor, wand, Right);
        Press(editor, wand, Down);
        Assert.Equal(wand.SocketSlot(1, 0), editor.Highlight);

        Press(editor, wand, Down);
        Assert.Equal(wand.PayloadSlot(1, 0), editor.Highlight);
        Press(editor, wand, Down);
        Assert.Equal(wand.SocketSlot(1, 1), editor.Highlight);
    }

    [Fact]
    public void A_projectile_carried_to_the_drop_well_leaves_the_wand_and_its_modifiers_stay()
    {
        var wand = Filled();
        var editor = Opened(wand);
        Press(editor, wand, Right);
        Press(editor, wand, Confirm);
        while (editor.Highlight != WandEditor.Well(wand))
        {
            Press(editor, wand, Right);
        }

        editor.Step(Confirm, wand, EditRefusal.None);

        Assert.Equal([BaseSpells.BouncingBurst], editor.Dropped.Select(s => Content.Base.Spells[s.Spell].Id.Key));
        Assert.Equal("-+trigger/spark-bolt", Spelled(wand)[1]);
        editor.Step(default, wand, EditRefusal.None);
        Assert.Empty(editor.Dropped);
    }

    [Fact]
    public void A_trigger_dragged_to_the_drop_well_takes_its_payload_with_it()
    {
        var wand = Filled();
        var editor = Opened(wand);

        editor.Step(Pointer(wand, wand.SocketSlot(1, 0), InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, WandEditor.Well(wand), InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal([BaseSpells.Trigger, BaseSpells.SparkBolt], editor.Dropped.Select(s => Content.Base.Spells[s.Spell].Id.Key));
        Assert.Equal("bouncing-burst", Spelled(wand)[1]);
    }

    [Fact]
    public void Confirm_on_an_empty_place_picks_nothing_up()
    {
        var wand = Filled();
        var editor = Opened(wand);
        editor.Step(Pointer(wand, 6, InputActions.None), wand, EditRefusal.None);

        Press(editor, wand, Confirm);

        Assert.Equal(6, editor.Highlight);
        Assert.Equal(-1, editor.Held);
    }

    [Fact]
    public void A_spell_put_where_it_does_not_fit_stays_held_and_the_wand_is_unchanged()
    {
        var wand = Filled();
        var before = Spelled(wand);
        var editor = Opened(wand);

        Press(editor, wand, Confirm);
        Press(editor, wand, Down);
        editor.Step(Confirm, wand, EditRefusal.None);

        Assert.Equal(SoundCue.Refused, editor.Sound);
        Assert.Equal(0, editor.Held);
        Assert.Equal(before, Spelled(wand));
    }

    [Fact]
    public void The_mouse_drags_a_projectile_onto_another_place_to_swap_them_whole()
    {
        var wand = Filled();
        var editor = Opened(wand);

        editor.Step(Pointer(wand, 0, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, 3, InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, 3, InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal(["bouncing-burst", "bouncing-burst+trigger/spark-bolt", "spark-bolt+fire-trail", "spark-bolt+damage-plus", "spark-bolt+projectile-plus"], Spelled(wand));
        Assert.Equal(-1, editor.Held);
    }

    [Fact]
    public void The_mouse_drags_a_modifier_to_another_projectile_s_socket()
    {
        var wand = Filled();
        var editor = Opened(wand);

        editor.Step(Pointer(wand, wand.SocketSlot(0, 0), InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, wand.SocketSlot(3, 0), InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal(["spark-bolt", "bouncing-burst+trigger/spark-bolt", "spark-bolt+fire-trail", "bouncing-burst+damage-plus", "spark-bolt+projectile-plus"], Spelled(wand));
    }

    [Fact]
    public void A_drag_released_where_the_spell_does_not_fit_puts_it_back()
    {
        var wand = Filled();
        var before = Spelled(wand);
        var editor = Opened(wand);

        editor.Step(Pointer(wand, wand.SocketSlot(0, 0), InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, 6, InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal(before, Spelled(wand));
        Assert.Equal(-1, editor.Held);
        Assert.False(editor.Dragging);
    }

    [Fact]
    public void A_click_holds_a_spell_and_a_click_on_another_place_puts_it_there()
    {
        var wand = Filled();
        var editor = Opened(wand);

        Click(editor, wand, 3);
        Assert.Equal(3, editor.Held);
        Click(editor, wand, 7);

        Assert.Null(wand.Places[3]);
        Assert.Equal(Content.Base.Spells.HandleOf(NamespacedId.Of(BaseSpells.BouncingBurst)), wand.Places[7]);
        Assert.Equal(-1, editor.Held);
    }

    [Fact]
    public void Pad_A_after_a_stick_step_acts_on_the_highlight_not_the_slot_under_the_resting_cursor()
    {
        var wand = Filled();
        var before = Spelled(wand);
        var editor = new WandEditor();
        editor.Step(Pointer(wand, 3, InputActions.Edit), wand, EditRefusal.None);
        editor.Step(Pointer(wand, 3, InputActions.None), wand, EditRefusal.None);
        editor.Step(Pointer(wand, 3, InputActions.None) with { MoveX = TickInput.MoveMax }, wand, EditRefusal.None);
        Assert.Equal(1, editor.Highlight);

        var padA = InputActions.Confirm | InputActions.PointerPressed | InputActions.PointerHeld;
        editor.Step(Pointer(wand, 3, padA), wand, EditRefusal.None);
        editor.Step(Pointer(wand, 3, InputActions.PointerReleased), wand, EditRefusal.None);

        Assert.Equal(1, editor.Held);
        Assert.Equal(1, editor.Highlight);
        Assert.False(editor.Dragging);
        Assert.Equal(before, Spelled(wand));
    }

    [Fact]
    public void A_mouse_click_on_a_slot_acts_there_even_if_the_pointer_has_not_moved_since_opening()
    {
        var wand = Filled();
        var editor = new WandEditor();
        editor.Step(Pointer(wand, 3, InputActions.Edit), wand, EditRefusal.None);

        editor.Step(Pointer(wand, 3, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);

        Assert.Equal(3, editor.Held);
        Assert.Equal(3, editor.Highlight);
    }

    [Fact]
    public void A_drag_onto_the_drop_well_drops_and_a_release_elsewhere_puts_the_spell_back()
    {
        var wand = Filled();
        var before = Spelled(wand);
        var editor = Opened(wand);
        var well = WandEditor.Well(wand);

        editor.Step(Pointer(wand, 2, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(new TickInput(0, 0, 4, 4, InputActions.PointerReleased), wand, EditRefusal.None);
        Assert.Equal(before, Spelled(wand));
        Assert.Equal(-1, editor.Held);

        editor.Step(Pointer(wand, 2, InputActions.PointerPressed | InputActions.PointerHeld), wand, EditRefusal.None);
        editor.Step(Pointer(wand, well, InputActions.PointerReleased), wand, EditRefusal.None);
        Assert.Null(wand.Places[2]);
        Assert.NotEmpty(editor.Dropped);
    }

    [Fact]
    public void A_payload_socket_shows_and_takes_the_pointer_only_under_a_trigger()
    {
        var wand = Filled();
        var (x, y) = WandEditor.SlotCenter(wand.PayloadSlot(0, 0), wand);
        var (tx, ty) = WandEditor.SlotCenter(wand.PayloadSlot(1, 0), wand);

        Assert.Equal(wand.SocketSlot(0, 1), WandEditor.SlotUnder(x, y, wand));
        Assert.Equal(wand.PayloadSlot(1, 0), WandEditor.SlotUnder(tx, ty, wand));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Every_slot_shown_lies_inside_the_panel_and_apart_from_every_other(bool grown)
    {
        var wand = grown
            ? BaseSpells.Make(Content.Base, Stats, ["spark-bolt*3+damage-plus+trigger/spark-bolt+fire-trail+projectile-plus", "bouncing-burst*3+damage-plus+fire-trail+trigger/spark-bolt+projectile-plus", "-"], new Rng(1))
            : Filled();
        var boxes = Enumerable.Range(0, WandEditor.Well(wand) + 1).Where(s => WandEditor.Shows(s, wand)).Select(s => WandEditor.SlotBox(s, wand)).ToList();

        Assert.InRange(WandEditor.PanelTop(wand), 0, Framebuffer.WorldHeight - WandEditor.PanelHeight(wand));
        foreach (var (x, y, size) in boxes)
        {
            Assert.InRange(x, WandEditor.PanelLeft, WandEditor.PanelLeft + WandEditor.PanelWidth - size);
            Assert.InRange(y, WandEditor.PanelTop(wand), WandEditor.TooltipTop(wand) - size);
        }

        Assert.Equal(boxes.Count, boxes.Select(b => (b.X, b.Y)).Distinct().Count());
    }

    [Fact]
    public void Closing_with_a_spell_held_changes_nothing_and_the_state_is_hashed()
    {
        var wand = Filled();
        var before = Spelled(wand);
        var editor = Opened(wand);
        Press(editor, wand, Confirm);
        var holding = Hash(editor);

        editor.Step(Edit, wand, EditRefusal.None);

        Assert.Equal(before, Spelled(wand));
        Assert.Equal(-1, editor.Held);
        Assert.NotEqual(holding, Hash(editor));
    }

    [Fact]
    public void The_tooltip_tells_what_a_projectile_and_its_payload_cost_and_do_with_their_modifiers()
    {
        var wand = Filled();
        var view = new WandEditorView(new UiArt(PlaceholderAtlas.Create()), Content.Base.Spells);

        var bolt = view.Describe(wand, 0);
        var burst = view.Describe(wand, 1);
        var modifier = view.Describe(wand, wand.SocketSlot(0, 0));
        var empty = view.Describe(wand, wand.SocketSlot(3, 0));

        Assert.Equal(("SPARK BOLT", "PROJECTILE"), (bolt.Title, bolt.Kind));
        Assert.Contains(("DAMAGE", "13"), bolt.Values);
        Assert.Contains(("MANA", "7"), bolt.Values);
        Assert.Contains(("MANA", "11"), burst.Values);
        Assert.Equal(("DAMAGE+", "MODIFIER"), (modifier.Title, modifier.Kind));
        Assert.Contains(("SUPPORTS", "SPARK BOLT"), modifier.Values);
        Assert.Equal("EMPTY SOCKET", empty.Title);
        var triggered = BaseSpells.Make(Content.Base, Stats, ["spark-bolt+damage-plus+trigger/bouncing-burst", "spark-bolt+projectile-plus+trigger/bouncing-burst"], new Rng(1));
        var payload = view.Describe(triggered, triggered.PayloadSlot(0, 1));
        var doubled = view.Describe(triggered, triggered.PayloadSlot(1, 1));
        Assert.Equal(("BOUNCING BURST", "PAYLOAD"), (payload.Title, payload.Kind));
        Assert.Contains(("DAMAGE", "13"), payload.Values);

        // 5 x (100% + 40% + 10%) = 7.5.
        Assert.Contains(("MANA", "7.5"), payload.Values);
        Assert.Contains(("TAGS", "BOLT"), bolt.Values);
        Assert.Contains(("MANA", "+40%"), modifier.Values);
        Assert.Contains(("PROJECTILES", "2"), doubled.Values);
        Assert.All(Content.Base.Spells.All, s => Assert.All(UiDraw.Wrap(s.Description, 200), line => Assert.True(TinyFont.Width(line) <= 200)));
    }

    [Fact]
    public void Every_tooltip_of_a_base_spell_fits_the_band_under_the_staff()
    {
        var view = new WandEditorView(new UiArt(PlaceholderAtlas.Create()), Content.Base.Spells);
        var projectiles = Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Projectile).Select(s => s.Id.Key).ToList();
        var modifiers = Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Modifier).Select(s => s.Id.Key).ToList();
        foreach (var projectile in projectiles)
        {
            foreach (var modifier in modifiers.Where(m => (Content.Base.Spells.Get(NamespacedId.Of(m)).Supports & Content.Base.Spells.Get(NamespacedId.Of(projectile)).Tags) != 0))
            {
                // A Projectile holds one Trigger: the Trigger's own place carries its Payload.
                var place = modifier == BaseSpells.Trigger ? $"{projectile}+{modifier}/{projectile}" : $"{projectile}+{modifier}+{BaseSpells.Trigger}/{projectile}";
                var wand = BaseSpells.Make(Content.Base, Stats, [place], new Rng(1));
                foreach (var slot in Enumerable.Range(0, WandEditor.Well(wand) + 1))
                {
                    Assert.InRange(WandEditorView.Height(view.Describe(wand, slot)), 0, WandEditor.TooltipBand);
                }
            }
        }
    }

    [Fact]
    public void Hovering_a_wand_stat_lights_its_label_and_shows_its_tooltip_in_place_of_the_highlight_s()
    {
        var wand = Filled();
        var editor = Opened(wand);
        var view = new WandEditorView(new UiArt(PlaceholderAtlas.Create()), Content.Base.Spells);
        var (x, y) = (WandEditor.PanelLeft + 12 + 144, WandEditor.PanelTop(wand) + 28 + 9);
        var still = Framebuffer.CreateWorld();
        var hovered = Framebuffer.CreateWorld();

        view.Draw(still, editor, wand, 4, 4);
        view.Draw(hovered, editor, wand, x + 2, y + 2);

        int Gold(Framebuffer f, int top, int bottom) => Enumerable.Range(top, bottom - top).Sum(row => Enumerable.Range(x, 60).Count(col => f[col, row] == UiDraw.Gold));
        Assert.True(Gold(hovered, y, y + 6) > Gold(still, y, y + 6), "The hovered Wand Stat's label turns gold.");
        var band = WandEditor.TooltipTop(wand);
        var rows = Enumerable.Range(band, WandEditor.TooltipBand);
        Assert.Contains(rows, row => !still.Row(row).SequenceEqual(hovered.Row(row)));
    }

    [Fact]
    public void The_screen_draws_the_whole_wand_and_the_refusal_within_the_frame()
    {
        var wand = Filled();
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
