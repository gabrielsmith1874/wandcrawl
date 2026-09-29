using Arch.Core;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How Gold looks: Coins lying on the ground, glinting in turn; and the Shop's Wares, each a Spell's
/// icon or a Heart floating over the Shop's Stall in a warm glow. Near the Wizard each Ware shows its Price
/// under it by a Coin, red while the Purse holds too little; the one nearest shows its name over it, and
/// "WAND FULL" or "HEALTH FULL" when the Wizard is in reach of one it has no use for. Presentation only.
/// </summary>
internal sealed class GoldView
{
    private const int Float = 20;
    private const int BobTicks = 10;
    private const int NameReach = 56;
    private const int GlintTicks = 6;

    private static readonly Rgba32 Glow = new(255, 200, 110);
    private static readonly int[] Bob = [0, 1, 2, 1];

    private readonly UiArt _ui;
    private readonly int _heart;
    private readonly int[] _coin;
    private readonly int _upgrade;
    private readonly int[] _icons;
    private readonly Registry<SpellId, SpellDef> _spells;
    private readonly Registry<WandUpgradeId, WandUpgrade>? _upgrades;

    public GoldView(UiArt ui, Registry<SpellId, SpellDef> spells, Registry<WandUpgradeId, WandUpgrade>? upgrades = null)
    {
        var atlas = ui.Atlas;
        _ui = ui;
        _upgrades = upgrades;
        _heart = atlas.IndexOf(SpriteNames.HeartFull);
        _upgrade = atlas.Contains(SpriteNames.WandUpgrade) ? atlas.IndexOf(SpriteNames.WandUpgrade) : -1;
        _coin = [.. Enumerable.Range(0, SpriteNames.CoinFrames).Select(f => atlas.IndexOf(SpriteNames.Coin(f)))];
        _icons = [.. spells.All.Select(s => atlas.Contains(s.Icon) ? atlas.IndexOf(s.Icon) : -1)];
        _spells = spells;
    }

    private static int Lift(long tick) => Float + Bob[(int)(tick / BobTicks % Bob.Length)];

    /// <summary>Queues every Coin and every Ware for a frame at tick <paramref name="tick"/>.</summary>
    public void Queue(WorldRenderer renderer, World world, long tick)
    {
        foreach (ref var chunk in world.Query(CoinSystem.Lying))
        {
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                // Each Coin glints on its own beat, by where it lies.
                var (x, y) = (positions[i].CellX, positions[i].CellY);
                var glint = (tick + x + (3 * y)) / GlintTicks % (4 * SpriteNames.CoinFrames) < SpriteNames.CoinFrames - 1 ? 1 : 0;
                renderer.Sprites.Add(_coin[glint], x, y);
            }
        }

        var lift = Lift(tick);
        foreach (ref var chunk in world.Query(ShopSystem.Stocked))
        {
            var wares = chunk.GetSpan<Ware>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (x, y) = (positions[i].CellX, positions[i].CellY);
                var icon = wares[i].Spell is { } spell ? _icons[spell.Index] : wares[i].Upgrade is not null ? _upgrade : _heart;
                if (icon >= 0)
                {
                    renderer.Sprites.Add(icon, x, y + 1, SpriteLayer.Standing, lift: lift + 1);
                }

                renderer.Lights.Add(x, y - lift, 24, Glow, 170);
            }
        }
    }

    /// <summary>The Price of each Ware near <paramref name="wizard"/> under it, the name of the nearest over it, and why the Wizard in reach cannot use it.</summary>
    public void DrawPrices(Framebuffer target, Camera camera, World world, Position wizard, Wand wand, Health health, int gold, long tick)
    {
        Span<char> text = stackalloc char[8];
        var lift = Lift(tick);
        (Position At, Ware Ware)? nearest = null;
        var best = int.MaxValue;
        foreach (ref var chunk in world.Query(ShopSystem.Stocked))
        {
            var wares = chunk.GetSpan<Ware>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (at, ware) = (positions[i], wares[i]);
                var (dx, dy) = (Math.Abs(at.CellX - wizard.CellX), Math.Abs(at.CellY - wizard.CellY));
                if (dx > NameReach || dy > NameReach)
                {
                    continue;
                }

                if (dx + dy < best)
                {
                    (nearest, best) = ((at, ware), dx + dy);
                }

                // The Price and a Coin beside it, centered together under the Ware; FREE for one with no Price.
                var (x, y) = (camera.ScreenX(at.CellX) - 4, camera.ScreenY(at.CellY) + 4);
                if (ware.Price == 0)
                {
                    Say(target, "FREE", x + 4, y, UiDraw.Gold);
                    continue;
                }

                var price = UiDraw.Format(text, $"{ware.Price}");
                Say(target, price, x, y, gold >= ware.Price ? UiDraw.Gold : UiDraw.Danger);
                _ui.DrawAt(target, _coin[0], x + (TinyFont.Width(price) / 2) + 4, y + 5);
            }
        }

        if (nearest is var (near, sold))
        {
            var (x, y) = (camera.ScreenX(near.CellX), camera.ScreenY(near.CellY) - lift - 14);
            var name = sold.Spell is { } spell ? _spells[spell].Name
                : sold.Upgrade is { } upgrade && _upgrades is not null ? _upgrades[upgrade].Name
                : "HEART";
            Say(target, name, x, y, UiDraw.Gold);
            if (ShopSystem.InReach(wizard, near) && !sold.OfUse(wand, health, _upgrades))
            {
                var why = sold.Spell is { } full && !wand.HasRoomFor(full) ? "WAND FULL" : sold.Upgrade is not null ? "WAND AT ITS BEST" : "HEALTH FULL";
                Say(target, why, x, y - 8, UiDraw.Danger);
            }
        }
    }

    private static void Say(Framebuffer target, ReadOnlySpan<char> line, int x, int y, Rgba32 color)
    {
        TinyFont.DrawCentered(target, line, x + 1, y + 1, UiDraw.Shadow);
        TinyFont.DrawCentered(target, line, x, y, color);
    }
}
