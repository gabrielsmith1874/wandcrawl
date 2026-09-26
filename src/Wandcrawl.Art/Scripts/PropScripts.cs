using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// Structure props: statues, hooded mourners on plinths, mossy and rimed; stone braziers with a
/// gold band, cold or burning in two frames; the Pedestal a Spell waits on, a banded stone column
/// with arcane runes cut round its top.
/// </summary>
internal static class PropScripts
{
    public static IEnumerable<Sprite> Draw(ulong seed)
    {
        var rng = Rng.Stream(seed, "art.props");
        yield return new Sprite(SpriteNames.Brazier, Brazier(-1), 6, 14);
        yield return new Sprite(SpriteNames.Statue, Statue(rng), 6, 22);
        for (var f = 0; f < SpriteNames.BrazierFrames; f++)
        {
            yield return new Sprite(SpriteNames.BrazierLit(f), Brazier(f), 6, 14);
        }

        yield return new Sprite(SpriteNames.Pedestal, Pedestal(), 6, 15);
    }

    private static Canvas Pedestal()
    {
        var c = new Canvas(13, 17);
        const double Cx = 6.5;
        c.Ball(Cx, 15, 5.5, 1.5, Palette.Stone, ambient: 0.12, bias: -0.06);
        c.Cone(Cx, 7, 14, 2.4, 3.4, Palette.Stone, ambient: 0.16);
        for (var x = 3; x <= 9; x++)
        {
            c.Put(x, 10, Palette.Gold, x < 7 ? 0.5 : 0.28);
        }

        // The top: a slab seen from above, its face lit, runes glowing round the rim.
        c.Cone(Cx, 5, 7, 5.5, 5.5, Palette.Stone, ambient: 0.14, bias: -0.04);
        c.Ball(Cx, 4.6, 5.5, 2.2, Palette.Stone, ambient: 0.2, bias: 0.06);
        c.Ball(Cx, 4.2, 3.2, 1.1, Palette.Night, ambient: 0.2, bias: 0);
        foreach (var (x, y, tone) in ((int, int, double)[])[(2, 6, 0.7), (4, 6, 0.9), (8, 6, 0.8), (10, 6, 0.6), (6, 4, 1)])
        {
            c.Put(x, y, Palette.Arcane, tone);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    private static Canvas Statue(Rng rng)
    {
        var c = new Canvas(13, 24);
        const double Cx = 6.5;
        c.Cone(Cx, 18, 22, 5.5, 5.5, Palette.Stone, ambient: 0.12, bias: -0.08);
        for (var x = 1; x <= 11; x++)
        {
            c.Put(x, 18, Palette.Stone, x < 7 ? 0.75 : 0.55);
        }

        // A hooded mourner, head bowed, hands clasped, robe falling in two folds.
        c.Cone(Cx, 7, 17, 2.5, 4.8, Palette.Stone, ambient: 0.18, bias: 0.04);
        c.Line(5, 12, 4, 17, Palette.Stone[1]);
        c.Line(8, 12, 9, 17, Palette.Stone[1]);
        c.Ball(Cx, 5.5, 3, 3.2, Palette.Stone, ambient: 0.18, bias: 0.08);
        c.Ball(7, 6.6, 1.6, 1.8, Palette.Night, ambient: 0, bias: -0.3);
        c.Ball(Cx, 11, 1.6, 1.2, Palette.Stone, ambient: 0.3, bias: 0.16);

        // Moss on the shoulders and plinth, frost at its foot, a crack.
        foreach (var (x, y) in ((int, int)[])[(3, 8), (4, 7), (9, 9), (1, 20), (2, 21), (11, 21)])
        {
            c.Put(x, y, Palette.Moss, 0.45 + (rng.NextInt(0, 2) * 0.2));
        }

        foreach (var x in (int[])[3, 6, 10])
        {
            c.Put(x, 22, Palette.Frost, 0.55);
        }

        c.Line(9, 14, 10, 17, Palette.Stone[0]);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <param name="frame">A flame frame, or -1 for a cold brazier.</param>
    private static Canvas Brazier(int frame)
    {
        var c = new Canvas(13, 16);
        const double Cx = 6.5;

        // A stone pedestal on a foot, the bowl banded in gold.
        c.Ball(Cx, 14, 4, 1.3, Palette.Stone, ambient: 0.15, bias: -0.04);
        c.Cone(Cx, 10, 13, 1.6, 2.6, Palette.Stone, ambient: 0.15);
        c.Ball(Cx, 8.4, 5, 2.2, Palette.Stone, ambient: 0.22, bias: 0.1);
        for (var x = 2; x <= 10; x++)
        {
            c.Put(x, 9, Palette.Gold, x < 7 ? 0.55 : 0.3);
        }

        c.Ball(Cx, 7.2, 4, 0.9, frame < 0 ? Palette.Night : Palette.Fire, ambient: 0.3, bias: frame < 0 ? 0.1 : 0.2);

        if (frame >= 0)
        {
            // Two tongues of flame that trade heights between frames.
            var (a, b) = frame == 0 ? (7.0, 5.0) : (5.2, 6.8);
            c.Fill(
                (x, y) =>
                {
                    var px = x + 0.5;
                    var py = y + 0.5;
                    var left = Math.Abs(px - 5.4) < (py - (7.2 - a)) * 0.42 && py < 7.4;
                    var right = Math.Abs(px - 7.8) < (py - (7.2 - b)) * 0.42 && py < 7.4;
                    return left || right;
                },
                Palette.Fire,
                (x, y) => 0.95 - (0.6 * (7.2 - y) / 7.0) + (Math.Abs(x - Cx) < 1.5 ? 0.15 : 0));
        }
        else
        {
            c.Put(5, 7, Palette.Stone, 0.3);
            c.Put(8, 7, Palette.Stone, 0.2);
        }

        c.Outline(Palette.Outline);
        return c;
    }
}
