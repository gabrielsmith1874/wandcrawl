using System.Globalization;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Ui;

/// <summary>
/// Draws the Wand editing screen over the held world: the Wand Stats, the Wand as a carved staff with each
/// place's Projectile set in it as a cut gem, its Sockets hanging below on gold chains (two to a column, a second column
/// beside the first, a Trigger's Payload Socket just below it), each Spell's Rank on its gem, the drop well, and a tooltip
/// explaining whatever is under the pointer (a Wand Stat, the Mana, a slot) or highlighted, or the Spell picked up, carried at the pointer while dragged. A refusal
/// shows alone, fading, over the world. Presentation only: drawn from state.
/// </summary>
public sealed class WandEditorView
{
    private const int Pad = 12;
    private const int TooltipWidth = 216;

    private static readonly Rgba32 ManaBlue = Rgba32.FromRgb(0x3e8ee0);

    /// <summary>Each Wand Stat as the screen shows it: its label, its value and what it means.</summary>
    private static readonly (string Label, Func<Wand, string> Value, string Help)[] StatRows =
    [
        ("MANA", w => Invariant($"{w.Stats.Mana}"), "THE MOST MANA THE WAND HOLDS. EACH PROJECTILE CAST SPENDS SOME."),
        ("CAST DELAY", w => Seconds(w.Stats.CastDelay), "THE WAIT AFTER EVERY CAST. EACH SPELL CAST ADDS ITS OWN, OR TAKES SOME AWAY."),
        ("SPELLS / CAST", w => Invariant($"{w.Stats.SpellsPerCast}"), "HOW MANY PROJECTILES EACH CAST DRAWS, LEFT TO RIGHT ALONG THE STAFF."),
        ("MANA CHARGE", w => Invariant($"{w.Stats.ManaChargeSpeed} / S"), "THE MANA THE WAND REGAINS EACH SECOND, CASTING OR NOT."),
        ("RECHARGE TIME", w => Seconds(w.Stats.RechargeTime), "THE WAIT ONCE THE LAST PROJECTILE IS CAST, WHILE EVERY SPELL RETURNS TO THE WAND."),
        ("SPREAD", w => Degrees(w.Stats.Spread), "HOW FAR EACH PROJECTILE MAY STRAY FROM THE AIM, EITHER WAY."),
        ("CAPACITY", w => Invariant($"{w.Places.Count(p => p is not null)} / {w.Stats.Capacity}"), "HOW MANY PROJECTILES THE WAND HOLDS, ONE IN EACH GEM SETTING."),
        ("SOCKETS", w => Invariant($"{w.Stats.Sockets}"), "HOW MANY MODIFIERS HANG BELOW EACH PROJECTILE. EACH RANK OF A PROJECTILE ABOVE THE FIRST ADDS ONE THERE, UP TO 4."),
        ("SHUFFLE", w => w.Stats.Shuffle ? "YES" : "NO", "WHETHER THE WAND DRAWS ITS PROJECTILES IN A RANDOM ORDER INSTEAD OF LEFT TO RIGHT."),
    ];

    private readonly UiArt _art;
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly int[] _icons;
    private readonly int _staff;
    private readonly int _pommel;
    private readonly int _head;
    private readonly int _setting;
    private readonly int _socket;
    private readonly int _projectileGem;
    private readonly int _modifierGem;
    private readonly int _payloadGem;
    private readonly int _chain;
    private readonly int _chainAcross;
    private readonly int _well;

    public WandEditorView(UiArt art, Registry<SpellId, SpellDef> spells)
    {
        _art = art;
        _spells = spells;
        _icons = [.. spells.All.Select(s => art.Atlas.Contains(s.Icon) ? art.Atlas.IndexOf(s.Icon) : -1)];
        var atlas = art.Atlas;
        (_staff, _pommel, _head) = (atlas.IndexOf(SpriteNames.Staff), atlas.IndexOf(SpriteNames.StaffPommel), atlas.IndexOf(SpriteNames.StaffHead));
        (_setting, _socket) = (atlas.IndexOf(SpriteNames.GemSetting), atlas.IndexOf(SpriteNames.SocketRing));
        (_projectileGem, _modifierGem, _payloadGem) = (atlas.IndexOf(SpriteNames.ProjectileGem), atlas.IndexOf(SpriteNames.ModifierGem), atlas.IndexOf(SpriteNames.PayloadGem));
        (_chain, _chainAcross, _well) = (atlas.IndexOf(SpriteNames.Chain), atlas.IndexOf(SpriteNames.ChainAcross), atlas.IndexOf(SpriteNames.DropWell));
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
        var (left, top, height) = (WandEditor.PanelLeft, WandEditor.PanelTop(wand), WandEditor.PanelHeight(wand));
        var right = left + WandEditor.PanelWidth - Pad;
        _art.Panel(target, left, top, WandEditor.PanelWidth, height);
        UiDraw.Text(target, "WAND", left + Pad, top + 9, UiDraw.Gold, 2);

        var (barLeft, barRight) = (left + 118, right - 48);
        UiDraw.Text(target, "MANA", barLeft - 24, top + 12, UiDraw.Faint);
        _art.Bar(target, barLeft, top + 12, barRight - barLeft, 5, wand.Mana, wand.MaxMana, ManaBlue);
        UiDraw.TextRight(target, Invariant($"{wand.Mana / Wand.ManaUnit}/{wand.Stats.Mana}"), right, top + 12, UiDraw.Ink);
        string? hovered = pointerY >= top + 9 && pointerY < top + 20 && pointerX >= barLeft - 24 && pointerX <= right
            ? "MANA NOW|THE MANA THE WAND HOLDS RIGHT NOW. A PROJECTILE THAT COSTS MORE THAN THIS FIRES WITHOUT ITS MODIFIERS, OR IS SKIPPED."
            : null;

        for (var i = 0; i < StatRows.Length; i++)
        {
            var (x, y) = (left + Pad + (i / 3 * 144), top + 28 + (i % 3 * 9));
            var over = pointerX >= x - 2 && pointerX < x + 134 && pointerY >= y - 2 && pointerY < y + 7;
            UiDraw.Text(target, StatRows[i].Label, x, y, over ? UiDraw.Gold : UiDraw.Faint);
            UiDraw.TextRight(target, StatRows[i].Value(wand), x + 128, y, UiDraw.Ink);
            hovered = over ? StatRows[i].Label + "|" + StatRows[i].Help : hovered;
        }

        DrawLegend(target, left + Pad, top + 60);
        DrawStaves(target, wand, editor);
        var well = WandEditor.Well(wand);
        var (wx, wy, _) = WandEditor.SlotBox(well, wand);
        _art.Draw(target, _well, wx, wy);
        TinyFont.DrawCentered(target, "DROP", wx + (WandEditor.Gem / 2), wy + WandEditor.Gem + 3, UiDraw.Danger);
        DrawBrackets(target, wand, editor);

        var tooltipTop = WandEditor.TooltipTop(wand);
        if (hovered is not null)
        {
            var split = hovered.IndexOf('|', StringComparison.Ordinal);
            DrawTooltip(target, pointerX, tooltipTop, new(hovered[..split], "WAND STAT", UiDraw.Faint, hovered[(split + 1)..], []));
        }
        else
        {
            var shown = editor.Held >= 0 ? editor.Held : editor.Highlight;
            DrawTooltip(target, WandEditor.SlotCenter(shown, wand).X, tooltipTop, Describe(wand, shown));
        }

        TinyFont.DrawCentered(target, "HOVER: LEARN   CLICK / ENTER: TAKE, PUT   DRAG: MOVE   TAB / BACK: CLOSE", left + (WandEditor.PanelWidth / 2), top + height - 12, UiDraw.Faint);

        if (editor.Held >= 0 && wand.Slots[editor.Held] is { } held)
        {
            var (x, y) = editor.Dragging ? (pointerX, pointerY) : Lifted(wand, editor.Highlight);
            DrawCarried(target, held, wand.RankOf(editor.Held), x, y);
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

    /// <summary>Mana in 1/<see cref="Wand.ManaUnit"/> as whole Mana to one place, rounded down: 390 is "6.5".</summary>
    internal static string Mana(int units)
    {
        var tenths = units * 10 / Wand.ManaUnit;
        return tenths % 10 == 0 ? Invariant($"{tenths / 10}") : Invariant($"{tenths / 10}.{Math.Abs(tenths % 10)}");
    }

    /// <summary>What the tooltip says about slot <paramref name="slot"/> of <paramref name="wand"/>, or the drop well.</summary>
    internal Tooltip Describe(Wand wand, int slot)
    {
        if (slot >= wand.Slots.Count)
        {
            return new("DROP", "WELL", UiDraw.Danger, "A SPELL PUT HERE LEAVES THE WAND AND FALLS AT YOUR FEET. A TRIGGER TAKES ITS PAYLOAD WITH IT.", []);
        }

        var kind = wand.KindOf(slot);
        if (wand.Slots[slot] is not { } id)
        {
            return kind switch
            {
                SlotKind.Place => new("EMPTY SETTING", "PLACE", UiDraw.Faint, "HOLDS A PROJECTILE. THE WAND CASTS ITS PROJECTILES LEFT TO RIGHT, EACH WITH THE MODIFIERS BELOW IT.", []),
                SlotKind.Socket => new("EMPTY SOCKET", "SOCKET", UiDraw.Faint, "HOLDS A MODIFIER, WHICH CHANGES ONLY THE PROJECTILE ABOVE IT AND ITS PAYLOADS.", []),
                _ => new("EMPTY PAYLOAD", "PAYLOAD", UiDraw.Faint, "HOLDS A PROJECTILE THAT THE TRIGGER'S PROJECTILE RELEASES WHERE IT HITS.", []),
            };
        }

        var spell = _spells[id];
        var place = wand.PlaceOf(slot);
        var rank = wand.RankOf(slot);
        var (name, description) = (spell.NameAt(rank), spell.DescriptionAt(rank));
        List<(string, string)> values = [];
        if (kind == SlotKind.Place)
        {
            var supported = wand.Supported(place);
            values.Add(("MANA", Mana(wand.Cost(place))));
            values.Add(("DAMAGE", Invariant($"{supported.Stats.Damage}")));
            values.Add(("CAST DELAY", Seconds(supported.CastDelay, signed: true)));
            values.Add(("SPREAD", Degrees(Math.Max(0, supported.Spread))));
            if (supported.Copies != 1)
            {
                values.Add(("PROJECTILES", Invariant($"{supported.Copies}")));
            }

            if (supported.Stats.Bounces > 0)
            {
                values.Add(("BOUNCES", Invariant($"{supported.Stats.Bounces}")));
            }

            var modifiers = Enumerable.Range(0, wand.SocketsOf(place)).Count(s => wand.Slots[wand.SocketSlot(place, s)] is not null);
            values.Add(("MODIFIERS", Invariant($"{modifiers} / {wand.SocketsOf(place)}")));
            values.Add(("TAGS", TagNames(spell.Tags)));
            return new(name, "PROJECTILE", WandHud.KindColor(SpellKind.Projectile), description, values);
        }

        if (kind == SlotKind.Payload)
        {
            var supported = wand.Supported(place, id, rank);
            values.Add(("MANA", Mana(wand.Multiplied(place, spell.Mana * Wand.ManaUnit))));
            values.Add(("DAMAGE", Invariant($"{supported.Stats.Damage}")));
            values.Add(("SPREAD", Degrees(Math.Max(0, supported.Spread))));
            if (supported.Copies != 1)
            {
                values.Add(("PROJECTILES", Invariant($"{supported.Copies}")));
            }

            return new(name, "PAYLOAD", WandHud.KindColor(SpellKind.Projectile), description + " RELEASED WHERE THE TRIGGER'S PROJECTILE HITS, WITH EVERY MODIFIER OF THAT PROJECTILE.", values);
        }

        var extra = spell.ManaExtraAt(rank);
        values.Add(("MANA", Invariant($"{(extra < 0 ? "-" : "+")}{Math.Abs(extra)}%")));
        if (spell.CastDelay != 0)
        {
            values.Add(("CAST DELAY", Seconds(spell.CastDelay, signed: true)));
        }

        if (spell.Spread != 0)
        {
            values.Add(("SPREAD", Degrees(spell.Spread, signed: true)));
        }

        values.Add(("SUPPORTS", wand.Places[place] is { } supportedId ? _spells[supportedId].Name : "NOTHING YET"));
        values.Add(("FOR", TagNames(spell.Supports)));
        return new(name, "MODIFIER", WandHud.KindColor(SpellKind.Modifier), description, values);
    }

    /// <summary>Tags as the tooltip names them: "BOLT BLAST", "ANY" for every Tag, "NONE" for none.</summary>
    internal static string TagNames(SpellTags tags) => tags switch
    {
        SpellTags.Any => "ANY",
        SpellTags.None => "NONE",
        _ => string.Join(" ", ((SpellTags[])[SpellTags.Bolt, SpellTags.Burst, SpellTags.Blast]).Where(t => (tags & t) != 0).Select(t => t.ToString().ToUpperInvariant())),
    };

    private static string Invariant(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    /// <summary>Where a Spell picked up with the keys floats: over the highlighted slot.</summary>
    private static (int X, int Y) Lifted(Wand wand, int highlight)
    {
        var (x, y) = WandEditor.SlotCenter(highlight, wand);
        return (x, y - 12);
    }

    /// <summary>Four gold corners round a box, red while the Spell held would not fit there.</summary>
    private static void Brackets(Framebuffer target, int x, int y, int size, Rgba32 color)
    {
        const int Arm = 4;
        var (l, t, r, b) = (x - 3, y - 3, x + size + 2, y + size + 2);
        foreach (var (cx, cy, dx, dy) in ((int, int, int, int)[])[(l, t, 1, 1), (r, t, -1, 1), (l, b, 1, -1), (r, b, -1, -1)])
        {
            target.FillRect(Math.Min(cx, cx + (dx * (Arm - 1))), cy, Arm, 1, color);
            target.FillRect(cx, Math.Min(cy, cy + (dy * (Arm - 1))), 1, Arm, color);
        }
    }

    private static void DrawLegend(Framebuffer target, int x, int y)
    {
        UiDraw.Text(target, "PROJECTILES FIRE LEFT TO RIGHT. MODIFIERS HANG BELOW THE ONE THEY CHANGE. TWO OF A RANK COMBINE.", x, y, UiDraw.Faint);
    }

    private static void DrawRefusal(Framebuffer target, WandEditor editor) =>
        UiDraw.Refusal(target, editor.Refused == EditRefusal.Enemies ? "CLEAR THE ROOM TO EDIT THE WAND" : "EDIT THE WAND IN A ROOM", editor.RefusedTicks);

    private static void DrawBrackets(Framebuffer target, Wand wand, WandEditor editor)
    {
        var (x, y, size) = WandEditor.SlotBox(editor.Highlight, wand);
        var fits = editor.Held < 0 || editor.Highlight >= wand.Slots.Count || editor.Highlight == editor.Held
            || wand.CanCombine(editor.Held, editor.Highlight) || wand.CanSwap(editor.Held, editor.Highlight);
        Brackets(target, x, y, size, fits ? UiDraw.Gold : UiDraw.Danger);
    }

    /// <summary>Each staff: the rod from pommel to head, its gem settings, and below each its chains and Sockets.</summary>
    private void DrawStaves(Framebuffer target, Wand wand, WandEditor editor)
    {
        var places = wand.Places.Count;
        var next = wand.Deck.Count > 0 ? wand.Deck[0] : -1;
        for (var first = 0; first < places; first += WandEditor.PerRow)
        {
            var last = Math.Min(places, first + WandEditor.PerRow) - 1;
            var (x0, y, _) = WandEditor.SlotBox(first, wand);
            var (x1, _, _) = WandEditor.SlotBox(last, wand);
            var (from, to) = (x0 - 10, x1 + WandEditor.Gem + 10);
            _art.Frame(target, _staff, 0, from, y + 6, to - from, 10);
            _art.DrawAt(target, _pommel, from, y + 11);
            _art.DrawAt(target, _head, to, y + 11);
        }

        for (var place = 0; place < places; place++)
        {
            if (wand.SocketsOf(place) > WandEditor.PerColumn)
            {
                DrawYoke(target, wand, place);
            }

            for (var s = 0; s < wand.SocketsOf(place); s++)
            {
                DrawHung(target, wand, editor, wand.SocketSlot(place, s), _modifierGem);
                if (wand.IsOpen(wand.PayloadSlot(place, s)))
                {
                    DrawHung(target, wand, editor, wand.PayloadSlot(place, s), _payloadGem);
                }
            }

            var (x, y, _) = WandEditor.SlotBox(place, wand);
            _art.DrawAt(target, _setting, x, y);
            if (wand.Places[place] is { } id && place != editor.Held)
            {
                _art.Draw(target, _projectileGem, x + 1, y + 1);
                DrawIcon(target, id, _projectileGem, x + 1, y + 1, 2);
                DrawRank(target, wand.RankOf(place), x + WandEditor.Gem, y + WandEditor.Gem);
            }

            if (place == next)
            {
                TinyFont.DrawCentered(target, "NEXT", x + (WandEditor.Gem / 2) + 1, y - 10, UiDraw.Shadow);
                TinyFont.DrawCentered(target, "NEXT", x + (WandEditor.Gem / 2), y - 11, UiDraw.Gold);
            }
        }
    }

    /// <summary>
    /// The yoke under the gem of a place with a second column of Sockets that both its columns hang from, so the second
    /// reads as this place's; gold while the second column's first Socket holds a Modifier.
    /// </summary>
    private void DrawYoke(Framebuffer target, Wand wand, int place)
    {
        var (x, y, _) = WandEditor.SlotBox(place, wand);
        var (from, top) = (x + (WandEditor.Gem / 2), y + WandEditor.Gem + 3);
        if (wand.Slots[wand.SocketSlot(place, WandEditor.PerColumn)] is not null)
        {
            _art.Frame(target, _chainAcross, 0, from, top, WandEditor.ColumnStep, 3);
            return;
        }

        for (var dx = from; dx < from + WandEditor.ColumnStep; dx += 2)
        {
            target.FillRect(dx, top + 1, 1, 1, UiDraw.Faint);
        }
    }

    /// <summary>A Socket or Payload Socket hung on its chain down from what hangs above it, gold while it holds a Spell.</summary>
    private void DrawHung(Framebuffer target, Wand wand, WandEditor editor, int slot, int gem)
    {
        var (x, y, size) = WandEditor.SlotBox(slot, wand);
        var mid = x + (size / 2) - 1;
        if (wand.Slots[slot] is not null)
        {
            _art.Frame(target, _chain, 0, mid, y - WandEditor.SocketPitch + size + 2, 3, WandEditor.SocketPitch - size - 3);
        }
        else
        {
            for (var dy = y - WandEditor.SocketPitch + size + 2; dy < y - 2; dy += 2)
            {
                target.FillRect(mid + 1, dy, 1, 1, UiDraw.Faint);
            }
        }

        DrawRound(target, wand, editor, slot, gem);
    }

    private void DrawRound(Framebuffer target, Wand wand, WandEditor editor, int slot, int gem)
    {
        var (x, y, size) = WandEditor.SlotBox(slot, wand);
        _art.DrawAt(target, _socket, x, y);
        if (wand.Slots[slot] is { } id && slot != editor.Held)
        {
            _art.Draw(target, gem, x + 1, y + 1);
            DrawIcon(target, id, gem, x + 1, y + 1, 1);
            DrawRank(target, wand.RankOf(slot), x + size, y + size);
        }
    }

    /// <summary>A Rank above 1 in small gold figures on a shadow, its bottom right corner at (<paramref name="right"/>, <paramref name="bottom"/>).</summary>
    private static void DrawRank(Framebuffer target, int rank, int right, int bottom)
    {
        if (rank <= 1)
        {
            return;
        }

        Span<char> text = stackalloc char[11];
        var figures = UiDraw.Format(text, $"{rank}");
        var width = TinyFont.Width(figures);
        var (x, y) = (right - width, bottom - 5);
        target.FillRect(x - 1, y - 1, width + 2, 7, UiDraw.Shadow);
        TinyFont.Draw(target, figures, x, y, UiDraw.Gold);
    }

    /// <summary>A Spell's icon at <paramref name="scale"/>, centered on the gem Sprite <paramref name="gem"/> drawn with its top-left corner at (x, y).</summary>
    private void DrawIcon(Framebuffer target, SpellId id, int gem, int x, int y, int scale)
    {
        if (_icons[id.Index] is var icon and >= 0)
        {
            var box = _art.Atlas[gem];
            _art.DrawCentered(target, icon, x, y, box.Width, box.Height, scale);
        }
    }

    /// <summary>The Spell picked up, centered on (x, y) in its own gem, gold-bracketed.</summary>
    private void DrawCarried(Framebuffer target, SpellId id, int rank, int x, int y)
    {
        var projectile = _spells[id].Kind == SpellKind.Projectile;
        var size = projectile ? 20 : 14;
        var gem = projectile ? _projectileGem : _modifierGem;
        _art.Draw(target, gem, x - (size / 2), y - (size / 2));
        DrawIcon(target, id, gem, x - (size / 2), y - (size / 2), projectile ? 2 : 1);
        DrawRank(target, rank, x + (size / 2) + 1, y + (size / 2) + 1);
        Brackets(target, x - (size / 2), y - (size / 2), size, UiDraw.Gold);
    }

    /// <summary>The tooltip: a gold-rimmed panel in the band under the staves, centered under <paramref name="anchorX"/> and kept inside the screen.</summary>
    private void DrawTooltip(Framebuffer target, int anchorX, int top, Tooltip tooltip)
    {
        var lines = UiDraw.Wrap(tooltip.Text, TooltipWidth - 16);
        var height = Height(tooltip);
        var left = Math.Clamp(anchorX - (TooltipWidth / 2), WandEditor.PanelLeft + 8, WandEditor.PanelLeft + WandEditor.PanelWidth - 8 - TooltipWidth);
        _art.Panel(target, left, top, TooltipWidth, height, gold: true);
        var (x, y) = (left + 8, top + 7);
        UiDraw.Text(target, tooltip.Title, x, y, UiDraw.Gold);
        UiDraw.TextRight(target, tooltip.Kind, left + TooltipWidth - 8, y, tooltip.KindColor);
        y += 11;
        foreach (var line in lines)
        {
            UiDraw.Text(target, line, x, y, UiDraw.Ink);
            y += 7;
        }

        y += 4;
        const int Column = (TooltipWidth - 16) / 2;
        for (var i = 0; i < tooltip.Values.Count; i++)
        {
            var (cx, cy) = (x + (i % 2 * (Column + 4)), y + (i / 2 * 8));
            UiDraw.Text(target, tooltip.Values[i].Label, cx, cy, UiDraw.Faint);
            UiDraw.TextRight(target, tooltip.Values[i].Value, cx + Column - 4, cy, UiDraw.Ink);
        }
    }

    /// <summary>The height of <paramref name="tooltip"/>'s panel: its title, its text wrapped, and its values two to a row.</summary>
    internal static int Height(Tooltip tooltip)
    {
        var rows = (tooltip.Values.Count + 1) / 2;
        return 8 + 7 + 4 + (UiDraw.Wrap(tooltip.Text, TooltipWidth - 16).Count * 7) + (rows > 0 ? 4 + (rows * 8) : 0) + 5;
    }

    /// <summary>What the tooltip shows: a title, what kind of thing it is (in its color), what it does, and its values in pairs.</summary>
    internal sealed record Tooltip(string Title, string Kind, Rgba32 KindColor, string Text, IReadOnlyList<(string Label, string Value)> Values);
}
