using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// What a fight puts on screen besides its fighters: the spitter's glob of bile ringed in hot pink, the ring of sigils
/// where an enemy is about to spawn, the Hearts of the Wizard's Health, full, half and empty, and the Coins a slain
/// enemy drops, plain and glinting.
/// </summary>
internal static class CombatScripts
{
    public static IEnumerable<Sprite> Draw()
    {
        yield return new Sprite(SpriteNames.Spit, Spit(), 4, 4);
        yield return new Sprite(SpriteNames.SpawnSigil, Sigil(), 8, 4);
        yield return new Sprite(SpriteNames.HeartFull, Heart(7), 4, 4);
        yield return new Sprite(SpriteNames.HeartHalf, Heart(4), 4, 4);
        yield return new Sprite(SpriteNames.HeartEmpty, Heart(0), 4, 4);
        for (var f = 0; f < SpriteNames.CoinFrames; f++)
        {
            yield return new Sprite(SpriteNames.Coin(f), Coin(glint: f > 0), 4, 6);
        }
    }

    /// <summary>A gold Coin seen from above at a slant, lit from the top left round a dark stamp; glinting, a white star catches its rim.</summary>
    private static Canvas Coin(bool glint)
    {
        string[] rows =
        [
            ".hhL.",
            "hLLLM",
            "hLdLM",
            "LLLMM",
            ".MMM.",
        ];
        var c = new Canvas(9, 8);
        c.Stamp(2, 2, rows, ch => ch switch
        {
            'h' => Palette.Gold[4],
            'L' => Palette.Gold[3],
            'd' => Palette.Gold[1],
            _ => Palette.Gold[2],
        });
        c.Outline(Palette.Outline);
        if (glint)
        {
            foreach (var (x, y) in ((int, int)[])[(3, 1), (2, 2), (3, 2), (4, 2), (3, 3)])
            {
                c.Set(x, y, x == 3 && y == 2 ? Palette.Flash[^1] : Palette.Gold[4]);
            }
        }

        return c;
    }

    /// <summary>A glob of bile, outlined dark, then ringed in hot pink so it never reads as a Spell.</summary>
    private static Canvas Spit()
    {
        var c = new Canvas(9, 9);
        c.Ball(4.5, 4.5, 2.4, 2.2, Palette.Bile, ambient: 0.45, bias: 0.15);
        c.Set(3, 3, Palette.Bile[^1]);
        c.Outline(Palette.Outline);
        c.Outline(Palette.Threat[3]);
        return c;
    }

    /// <summary>A flat ellipse of sigils, seen from above at a slant: bright marks at its four points, dim links between.</summary>
    private static Canvas Sigil()
    {
        var c = new Canvas(17, 9);
        for (var i = 0; i < 32; i++)
        {
            var (sin, cos) = Turns.SinCos(i * Turns.Whole / 32);
            var (x, y) = ((int)Math.Round(8 + (sin * 7.5)), (int)Math.Round(4 + (cos * 3.5)));
            c.Set(x, y, i % 8 == 0 ? Palette.Arcane[^1] : i % 2 == 0 ? Palette.Arcane[3] : Palette.Arcane[2]);
        }

        c.Set(8, 4, Palette.Arcane[4]);
        return c;
    }

    /// <summary>A Heart filled in its left <paramref name="filled"/> columns of seven with blood, the rest a dark well.</summary>
    private static Canvas Heart(int filled)
    {
        string[] rows =
        [
            ".hh.hL.",
            "hLLhLLM",
            "hLLLLMM",
            ".LLLMM.",
            "..LMM..",
            "...M...",
        ];
        var c = new Canvas(9, 8);
        c.Stamp(1, 1, rows, ch => ch switch
        {
            'h' => Palette.Blood[5],
            'L' => Palette.Blood[4],
            _ => Palette.Blood[3],
        });
        for (var y = 0; y < c.Height; y++)
        {
            for (var x = 1 + filled; x < c.Width; x++)
            {
                if (c.Filled(x, y))
                {
                    c.Set(x, y, x + y < 8 ? Palette.Panel[4] : Palette.Panel[3]);
                }
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }
}
