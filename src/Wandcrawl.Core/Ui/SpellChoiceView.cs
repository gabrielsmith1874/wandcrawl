using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Ui;

/// <summary>Draws the Spell Choice over the dimmed world: a panel for each Starting Spell, its icon, name, text and Mana, the highlighted one framed in gold.</summary>
public sealed class SpellChoiceView
{
    private const string Title = "CHOOSE YOUR SPELL";
    private const string Hint = "CLICK OR PRESS ENTER TO CHOOSE";
    private const int Pad = 8;
    private const int IconScale = 3;

    private readonly UiArt _art;
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly int[] _icons;

    public SpellChoiceView(UiArt art, Registry<SpellId, SpellDef> spells)
    {
        _art = art;
        _spells = spells;
        _icons = [.. spells.All.Select(s => art.Atlas.Contains(s.Icon) ? art.Atlas.IndexOf(s.Icon) : -1)];
    }

    /// <summary>Draws the panels of <paramref name="choices"/> with the pointer at (<paramref name="pointerX"/>, <paramref name="pointerY"/>).</summary>
    public void Draw(Framebuffer target, SpellChoice choice, IReadOnlyList<SpellId> choices, int pointerX, int pointerY)
    {
        UiDraw.Dim(target, 2);
        var middle = target.Width / 2;
        UiDraw.Text(target, Title, middle - (TinyFont.Width(Title, 2) / 2), SpellChoice.Top - 28, UiDraw.Gold, 2);
        Span<char> text = stackalloc char[16];
        for (var i = 0; i < choices.Count; i++)
        {
            var spell = _spells[choices[i]];
            var panel = SpellChoice.Panel(i, choices.Count);
            var lit = i == choice.Highlight;
            _art.Panel(target, panel.Left, panel.Top, panel.Width, panel.Height, gold: lit);
            var (x, y) = (panel.Center.X, panel.Top + 26);
            if (_icons[choices[i].Index] is var icon and >= 0)
            {
                _art.DrawCentered(target, icon, panel.Left, y - 11, panel.Width, 9 * IconScale, IconScale);
            }

            y += 24;
            UiDraw.Text(target, spell.Name, x - (TinyFont.Width(spell.Name) / 2), y, lit ? UiDraw.Gold : UiDraw.Ink);
            y += 11;
            foreach (var line in UiDraw.Wrap(spell.Description, panel.Width - (2 * Pad)))
            {
                UiDraw.Text(target, line, panel.Left + Pad, y, lit ? UiDraw.Ink : UiDraw.Faint);
                y += 7;
            }

            var mana = UiDraw.Format(text, $"MANA {spell.Mana}");
            UiDraw.Text(target, mana, x - (TinyFont.Width(mana) / 2), panel.Bottom - Pad - 5, UiDraw.Faint);
        }

        UiDraw.Text(target, Hint, middle - (TinyFont.Width(Hint) / 2), SpellChoice.Top + SpellChoice.PanelHeight + 12, UiDraw.Faint);
        _art.Cursor(target, pointerX, pointerY);
    }
}
