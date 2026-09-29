using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Ui;

/// <summary>
/// The Wand's corner of the screen: the name of the Spell the next cast starts from, the Mana bar
/// behind its gem (dulled to violet while the next Spell costs more than the Wand holds), the Deck
/// strip (every place of the Wand in Wand order, in a bevel of its Spell's kind, the next Spell ringed
/// in gold, the Spells already cast dimmed and a blue pip on its lower edge for each Modifier in its Sockets) and the wait bar, gold for the Cast Delay and ember red
/// for the Recharge Time. Drawn from the Wand's state alone.
/// </summary>
public sealed class WandHud
{
    public const int Margin = 4;
    public const int Slot = 12;

    private const int Pad = 6;
    private const int Height = 40;

    private static readonly Rgba32 ManaBlue = Rgba32.FromRgb(0x3e8ee0);
    private static readonly Rgba32 ManaShort = Rgba32.FromRgb(0x6a4a9a);
    private static readonly Rgba32 DelayGold = Rgba32.FromRgb(0xf0c860);
    private static readonly Rgba32 RechargeRed = Rgba32.FromRgb(0xe0603a);

    private readonly UiArt _art;
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly int[] _icons;
    private readonly int _gem;

    public WandHud(UiArt art, Registry<SpellId, SpellDef> spells)
    {
        _art = art;
        _spells = spells;
        _icons = [.. spells.All.Select(s => art.Atlas.Contains(s.Icon) ? art.Atlas.IndexOf(s.Icon) : -1)];
        _gem = art.Atlas.IndexOf(SpriteNames.ManaGem);
    }

    /// <summary>The frame color of a Spell of <paramref name="kind"/> in the Deck strip.</summary>
    public static Rgba32 KindColor(SpellKind kind) => kind switch
    {
        SpellKind.Projectile => Rgba32.FromRgb(0xb85a3a),
        _ => Rgba32.FromRgb(0x4a7ac8),
    };

    public void Draw(Framebuffer target, Wand wand)
    {
        var places = wand.Places.Count;
        var width = (2 * Pad) + (places * Slot) - 1;
        var (left, top) = (Margin, target.Height - Margin - Height);
        _art.Panel(target, left, top, width, Height);

        var inner = width - (2 * Pad);
        Span<char> text = stackalloc char[16];
        var mana = UiDraw.Format(text, $"{wand.Mana / Wand.ManaUnit}");
        var next = wand.Deck.Count > 0 ? wand.Deck[0] : -1;
        var starved = next >= 0 && wand.Cost(next) > wand.Mana;
        _art.Bar(target, left + Pad + 8, top + Pad, inner - 22, 4, wand.Mana, wand.MaxMana, starved ? ManaShort : ManaBlue);
        _art.DrawAt(target, _gem, left + Pad + 2, top + Pad + 2);
        UiDraw.TextRight(target, mana, left + width - Pad, top + Pad, UiDraw.Ink);

        var y = top + Pad + 8;
        for (var i = 0; i < places; i++)
        {
            DrawPlace(target, wand, i, left + Pad + (i * Slot), y, i == next);
        }

        var wait = wand.Wait;
        if (wait > 0)
        {
            _art.Bar(target, left + Pad, y + Slot + 3, inner, 2, wait, Math.Max(1, wand.WaitLength), wand.Recharging ? RechargeRed : DelayGold);
        }

        if (next >= 0 && wand.Places[next] is { } spell)
        {
            var name = _spells[spell].NameAt(wand.RankOf(next));
            UiDraw.Text(target, name, left + 2, top - 6, UiDraw.Shadow);
            UiDraw.Text(target, name, left + 1, top - 7, UiDraw.Ink);
        }
    }

    private void DrawPlace(Framebuffer target, Wand wand, int place, int x, int y, bool next)
    {
        const int Size = Slot - 1;
        if (wand.Places[place] is not { } id)
        {
            target.FillRect(x + 1, y + 1, Size - 2, Size - 2, UiDraw.Shadow);
            UiDraw.Frame(target, x, y, Size, Size, UiDraw.Edge);
            return;
        }

        var spell = _spells[id];
        var kind = KindColor(spell.Kind);
        target.FillRect(x + 1, y + 1, Size - 2, Size - 2, UiDraw.Fill);

        // A bevel lit from the top left, as the panels are.
        var (lit, shade) = (Rgba32.Lerp(kind, Rgba32.White, 80), Rgba32.Lerp(kind, Rgba32.Black, 100));
        target.FillRect(x, y, Size, 1, lit);
        target.FillRect(x, y, 1, Size, lit);
        target.FillRect(x, y + Size - 1, Size, 1, shade);
        target.FillRect(x + Size - 1, y + 1, 1, Size - 1, shade);
        target.FillRect(x + 1, y + 1, Size - 2, 1, kind);
        target.FillRect(x + 1, y + 1, 1, Size - 2, kind);
        if (_icons[id.Index] is var icon and >= 0)
        {
            _art.DrawCentered(target, icon, x, y, Size, Size);
        }

        if (!wand.Deck.Contains(place))
        {
            for (var py = y; py < y + Size; py++)
            {
                for (var px = x; px < x + Size; px++)
                {
                    target.Blend(px, py, UiDraw.Shadow, 170);
                }
            }
        }

        if (next)
        {
            UiDraw.Frame(target, x - 1, y - 1, Size + 2, Size + 2, UiDraw.Gold);
        }

        var modifiers = 0;
        for (var s = 0; s < wand.SocketsOf(place); s++)
        {
            modifiers += wand.Slots[wand.SocketSlot(place, s)] is null ? 0 : 1;
        }

        for (var i = 0; i < modifiers; i++)
        {
            target.FillRect(x + (Size / 2) - (modifiers * 3 / 2) + (i * 3) + 1, y + Size - 1, 2, 1, Rgba32.Lerp(KindColor(SpellKind.Modifier), Rgba32.White, 110));
        }
    }
}
