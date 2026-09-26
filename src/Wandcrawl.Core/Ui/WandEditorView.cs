using System.Globalization;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Ui;

/// <summary>
/// Draws the Wand editing screen over the held world: the Wand Stats, every place in Wand order with
/// its Spell's icon at twice size framed by its kind, the drop well, what the highlighted Spell does,
/// the Spell picked up (at the pointer while dragged, lifted over the highlight otherwise) and the
/// controls. A refusal shows alone, fading, over the world. Presentation only: drawn from state.
/// </summary>
public sealed class WandEditorView
{
    private const int Pad = 12;
    private const int FadeTicks = 20;

    private static readonly Rgba32 ManaBlue = Rgba32.FromRgb(0x3e8ee0);

    private readonly UiArt _art;
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly int[] _icons;

    public WandEditorView(UiArt art, Registry<SpellId, SpellDef> spells)
    {
        _art = art;
        _spells = spells;
        _icons = [.. spells.All.Select(s => art.Atlas.Contains(s.Icon) ? art.Atlas.IndexOf(s.Icon) : -1)];
    }

    /// <summary>Draws the screen, or the refusal while it shows, with the pointer at (<paramref name="pointerX"/>, <paramref name="pointerY"/>).</summary>
    public void Draw(Framebuffer target, WandEditor editor, Wand wand, int pointerX, int pointerY)
    {
        if (!editor.IsOpen)
        {
            if (editor.RefusedTicks > 0)
            {
                DrawRefusal(target, editor);
            }

            return;
        }

        UiDraw.Dim(target, 1);
        var (left, top) = (WandEditor.PanelLeft, WandEditor.PanelTop);
        var right = left + WandEditor.PanelWidth - Pad;
        _art.Panel(target, left, top, WandEditor.PanelWidth, WandEditor.PanelHeight);
        UiDraw.Text(target, "WAND", left + Pad, top + 10, UiDraw.Gold, 2);
        UiDraw.Text(target, "MANA", left + 150, top + 13, UiDraw.Faint);
        _art.Bar(target, left + 172, top + 13, right - left - 172 - 34, 4, wand.Mana, wand.MaxMana, ManaBlue);
        UiDraw.TextRight(target, Invariant($"{wand.Mana / Wand.ManaUnit}/{wand.Stats.Mana}"), right, top + 13, UiDraw.Ink);

        var stats = wand.Stats;
        var filled = wand.Places.Count(p => p is not null);
        (string, string)[] column1 = [("MANA", Invariant($"{stats.Mana}")), ("MANA CHARGE SPEED", Invariant($"{stats.ManaChargeSpeed} / S")), ("CAST DELAY", Seconds(stats.CastDelay)), ("RECHARGE TIME", Seconds(stats.RechargeTime))];
        (string, string)[] column2 = [("SPELLS / CAST", Invariant($"{stats.SpellsPerCast}")), ("SPREAD", Degrees(stats.Spread)), ("SHUFFLE", stats.Shuffle ? "YES" : "NO"), ("CAPACITY", Invariant($"{filled} / {stats.Capacity}"))];
        for (var i = 0; i < column1.Length; i++)
        {
            var y = top + 32 + (i * 9);
            UiDraw.Text(target, column1[i].Item1, left + Pad, y, UiDraw.Faint);
            UiDraw.TextRight(target, column1[i].Item2, left + 146, y, UiDraw.Ink);
            UiDraw.Text(target, column2[i].Item1, left + 172, y, UiDraw.Faint);
            UiDraw.TextRight(target, column2[i].Item2, right, y, UiDraw.Ink);
        }

        UiDraw.Text(target, "SPELLS IN WAND ORDER", left + Pad, WandEditor.SlotsTop - 9, UiDraw.Faint);
        var capacity = wand.Places.Count;
        for (var place = 0; place < capacity; place++)
        {
            DrawPlace(target, wand, editor, place);
        }

        DrawWell(target, capacity, editor.Highlight == capacity);
        var shown = editor.Held >= 0 ? editor.Held : editor.Highlight;
        DrawDetail(target, wand, shown, left + Pad, WandEditor.SlotsTop + ((capacity - 1) / WandEditor.PerRow * (WandEditor.Slot + 4)) + WandEditor.Slot + 8);
        TinyFont.DrawCentered(target, "ARROWS: SELECT   ENTER / A: TAKE, PUT   MOUSE: DRAG   TAB / BACK: CLOSE", left + (WandEditor.PanelWidth / 2), top + WandEditor.PanelHeight - 14, UiDraw.Faint);

        if (editor.Held >= 0 && wand.Places[editor.Held] is { } held)
        {
            var (x, y) = editor.Dragging ? (pointerX, pointerY) : Lifted(editor.Highlight, capacity);
            DrawIcon(target, held, x, y, carried: true);
        }

        _art.Cursor(target, pointerX, pointerY);
    }

    /// <summary>Ticks as seconds to two places, signed when <paramref name="signed"/>: 8 ticks is "0.13 S".</summary>
    internal static string Seconds(int ticks, bool signed = false)
    {
        var hundredths = Math.Abs(ticks) * 100 / Simulation.SimulationHost.TicksPerSecond;
        var sign = ticks < 0 ? "-" : signed ? "+" : "";
        return Invariant($"{sign}{hundredths / 100}.{hundredths % 100:00} S");
    }

    /// <summary>A Spread in 1/<see cref="Turns.Whole"/> of a turn as whole degrees, rounded to the nearest.</summary>
    internal static string Degrees(int spread, bool signed = false)
    {
        var degrees = ((Math.Abs(spread) * 360) + (Turns.Whole / 2)) / Turns.Whole;
        var sign = spread < 0 ? "-" : signed && spread > 0 ? "+" : "";
        return Invariant($"{sign}{degrees} DEG");
    }

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>Where a Spell picked up with the keys floats: over the highlighted place.</summary>
    private static (int X, int Y) Lifted(int highlight, int capacity)
    {
        var (x, y) = WandEditor.SlotCenter(highlight, capacity);
        return (x, y - 10);
    }

    private void DrawPlace(Framebuffer target, Wand wand, WandEditor editor, int place)
    {
        var (x, y) = WandEditor.SlotAt(place, wand.Places.Count);
        const int Size = WandEditor.Slot;
        if (wand.Places[place] is { } id)
        {
            target.FillRect(x + 1, y + 1, Size - 2, Size - 2, UiDraw.Fill);
            UiDraw.Frame(target, x, y, Size, Size, WandHud.KindColor(_spells[id].Kind));
            if (place != editor.Held)
            {
                DrawIcon(target, id, x + (Size / 2), y + (Size / 2), carried: false);
            }
        }
        else
        {
            target.FillRect(x + 1, y + 1, Size - 2, Size - 2, UiDraw.Shadow);
            UiDraw.Frame(target, x, y, Size, Size, UiDraw.Edge);
        }

        TinyFont.DrawCentered(target, Invariant($"{place + 1}"), x + (Size / 2), y + Size + 2, UiDraw.Faint);
        if (place == editor.Highlight)
        {
            UiDraw.Frame(target, x - 2, y - 2, Size + 4, Size + 4, UiDraw.Gold);
        }
    }

    private static void DrawWell(Framebuffer target, int capacity, bool highlighted)
    {
        var (x, y) = WandEditor.SlotAt(capacity, capacity);
        const int Size = WandEditor.Slot;
        target.FillRect(x + 1, y + 1, Size - 2, Size - 2, UiDraw.Shadow);
        UiDraw.Frame(target, x, y, Size, Size, UiDraw.Danger);
        TinyFont.DrawCentered(target, "DROP", x + (Size / 2), y + 9, UiDraw.Danger);
        if (highlighted)
        {
            UiDraw.Frame(target, x - 2, y - 2, Size + 4, Size + 4, UiDraw.Gold);
        }
    }

    /// <summary>A Spell's icon at twice size, centered on (x, y); a carried one on a gold-framed tile of its own.</summary>
    private void DrawIcon(Framebuffer target, SpellId id, int x, int y, bool carried)
    {
        if (carried)
        {
            target.FillRect(x - 9, y - 9, 18, 18, UiDraw.Fill);
            UiDraw.Frame(target, x - 10, y - 10, 20, 20, UiDraw.Gold);
        }

        if (_icons[id.Index] is var icon and >= 0)
        {
            _art.DrawScaled(target, icon, x + 1, y + 1, 2);
        }
    }

    /// <summary>What the Spell at <paramref name="place"/> does, or what the drop well or an empty place is for.</summary>
    private void DrawDetail(Framebuffer target, Wand wand, int place, int x, int y)
    {
        if (place >= wand.Places.Count)
        {
            UiDraw.Text(target, "DROP", x, y, UiDraw.Danger, 2);
            UiDraw.Text(target, "A SPELL PUT HERE LEAVES THE WAND AND FALLS AT YOUR FEET", x, y + 14, UiDraw.Ink);
            return;
        }

        if (wand.Places[place] is not { } id)
        {
            UiDraw.Text(target, "EMPTY", x, y, UiDraw.Faint, 2);
            UiDraw.Text(target, "A SPELL FOUND FILLS THE FIRST EMPTY PLACE", x, y + 14, UiDraw.Ink);
            return;
        }

        var spell = _spells[id];
        UiDraw.Text(target, spell.Name, x, y, UiDraw.Gold, 2);
        UiDraw.Text(target, spell.Kind.ToString().ToUpperInvariant(), x, y + 14, WandHud.KindColor(spell.Kind));
        var values = Invariant($"MANA {spell.Mana}   CAST DELAY {Seconds(spell.CastDelay, true)}   RECHARGE {Seconds(spell.RechargeTime, true)}   SPREAD {Degrees(spell.Spread, true)}");
        var extra = spell.Kind switch
        {
            SpellKind.Projectile or SpellKind.Trigger => Invariant($"   DAMAGE {spell.Projectile.Damage}"),
            SpellKind.Multicast => Invariant($"   DRAWS {spell.Draws}"),
            _ => "",
        };
        UiDraw.Text(target, values + extra, x, y + 22, UiDraw.Ink);
    }

    private static void DrawRefusal(Framebuffer target, WandEditor editor)
    {
        var text = editor.Refused == EditRefusal.Enemies ? "CLEAR THE ROOM TO EDIT THE WAND" : "EDIT THE WAND IN A ROOM";
        var cover = Math.Min(256, editor.RefusedTicks * 256 / FadeTicks);
        var x = (target.Width - TinyFont.Width(text, 2)) / 2;
        TinyFont.Draw(target, text, x + 2, 62, UiDraw.Shadow, 2, cover);
        TinyFont.Draw(target, text, x, 60, UiDraw.Danger, 2, cover);
    }
}
