using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How Loose Spells look: a Pedestal with its Spell's icon floating over it, bobbing and glowing, or a
/// dropped Spell's icon hovering low over the ground; near the Wizard its name shows over it, and
/// "WAND FULL" when the Wizard is in reach but has no place free. Presentation only.
/// </summary>
internal sealed class LooseSpellView
{
    private const int Float = 20;
    private const int Hover = 4;
    private const int BobTicks = 10;
    private const int NameReach = 56;

    private static readonly Rgba32 Glow = new(170, 120, 255);
    private static readonly int[] Bob = [0, 1, 2, 1];

    private readonly int _pedestal;
    private readonly int[] _icons;
    private readonly Registry<SpellId, SpellDef> _spells;

    public LooseSpellView(SpriteAtlas atlas, Registry<SpellId, SpellDef> spells)
    {
        _pedestal = atlas.IndexOf(SpriteNames.Pedestal);
        _icons = [.. spells.All.Select(s => atlas.Contains(s.Icon) ? atlas.IndexOf(s.Icon) : -1)];
        _spells = spells;
    }

    /// <summary>How far over its Cell a Loose Spell's icon floats at tick <paramref name="tick"/>.</summary>
    private static int Lift(in LooseSpell loose, long tick) => (loose.OnPedestal ? Float : Hover) + Bob[(int)(tick / BobTicks % Bob.Length)];

    /// <summary>Queues every Loose Spell's Sprites and glow for a frame at tick <paramref name="tick"/>.</summary>
    public void Queue(WorldRenderer renderer, World world, long tick)
    {
        foreach (ref var chunk in world.Query(LooseSpellSystem.Lying))
        {
            var spells = chunk.GetSpan<LooseSpell>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (x, y) = (positions[i].CellX, positions[i].CellY);
                var lift = Lift(spells[i], tick);
                if (spells[i].OnPedestal)
                {
                    renderer.Sprites.Add(_pedestal, x, y);
                }

                if (_icons[spells[i].Spell.Index] is var icon and >= 0)
                {
                    renderer.Sprites.Add(icon, x, y + 1, SpriteLayer.Standing, lift: lift + 1);
                }

                renderer.Lights.Add(x, y - lift, 24, Glow, 170);
            }
        }
    }

    /// <summary>The name of each Loose Spell near <paramref name="wizard"/> over it, and "WAND FULL" when the Wizard is in reach of one <paramref name="wand"/> has no room for.</summary>
    public void DrawNames(Framebuffer target, Camera camera, World world, Position wizard, Wand wand, long tick)
    {
        foreach (ref var chunk in world.Query(LooseSpellSystem.Lying))
        {
            var spells = chunk.GetSpan<LooseSpell>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var at = positions[i];
                if (Math.Abs(at.CellX - wizard.CellX) > NameReach || Math.Abs(at.CellY - wizard.CellY) > NameReach)
                {
                    continue;
                }

                var (x, y) = (camera.ScreenX(at.CellX), camera.ScreenY(at.CellY) - Lift(spells[i], tick) - 14);
                var name = _spells[spells[i].Spell].NameAt(spells[i].Rank);
                TinyFont.DrawCentered(target, name, x + 1, y + 1, UiDraw.Shadow);
                TinyFont.DrawCentered(target, name, x, y, UiDraw.Gold);
                if (spells[i].Armed && !wand.HasRoomFor(spells[i].Spell, spells[i].Rank) && LooseSpellSystem.InReach(wizard, at))
                {
                    TinyFont.DrawCentered(target, "WAND FULL", x + 1, y - 7, UiDraw.Shadow);
                    TinyFont.DrawCentered(target, "WAND FULL", x, y - 8, UiDraw.Danger);
                }
            }
        }
    }
}
