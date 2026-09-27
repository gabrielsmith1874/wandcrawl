using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Stairwell over the exit stairs, seen from above: a rim of dressed stone round a well whose four
/// steps, a crimson runner down their middle, go down from the back wall into a cold glow under the
/// front rim, and the rim alone. Frost sigils cut round the rim pulse, one after another, while the stairs lead down; a red
/// ward bars the well while the Boss of its Room lives; and two stone posts at the top corners hold
/// crystals, lit once the stairs lead down.
/// </summary>
internal static class StairsScripts
{
    // The rim round the well, and the one-pixel margin for the outline round it.
    private const int Rim = 5;
    private const int Margin = 1;
    private const int Edge = Rim + Margin;
    private const int Wide = RoomShape.StairsWidth;
    private const int Deep = RoomShape.Steps * RoomShape.StepRows;

    // Rows of the back wall's face, and of each step drawn under it: its tread, then its riser. The steps are
    // drawn a row short of the stairs' own, so the back wall fits and the last step still ends at the front rim.
    private const int BackRows = 5;
    private const int DrawnStepRows = 7;
    private const int TreadRows = 4;

    // Columns of the runner down the middle of the steps.
    private const int RunnerLeft = 15;
    private const int RunnerRight = 24;

    public static IEnumerable<Sprite> Draw()
    {
        yield return new Sprite(SpriteNames.StairWell, Well(steps: true), Edge, Edge);
        yield return new Sprite(SpriteNames.StairRim, Well(steps: false), Edge, Edge);
        yield return new Sprite(SpriteNames.StairWard, Ward(), Edge, Edge);
        yield return new Sprite(SpriteNames.StairPost, Post(lit: true), 4, 19);
        yield return new Sprite(SpriteNames.StairPostDark, Post(lit: false), 4, 19);
        for (var f = 0; f < SpriteNames.StairSigilFrames; f++)
        {
            yield return new Sprite(SpriteNames.StairSigils(f), Sigils(f), Edge, Edge);
        }
    }

    private static Canvas Frame() => new(Wide + (2 * Edge), Deep + (2 * Edge));

    private static Canvas Well(bool steps)
    {
        var c = Frame();
        for (var y = Margin; y < c.Height - Margin; y++)
        {
            for (var x = Margin; x < c.Width - Margin; x++)
            {
                var (ix, iy) = (x - Edge, y - Edge);
                if (ix is >= 0 and < Wide && iy is >= 0 and < Deep)
                {
                    if (steps)
                    {
                        Inside(c, x, y, ix, iy);
                    }
                }
                else
                {
                    c.Put(x, y, Palette.Stone, RimTone(x - Margin, y - Margin, c.Width - (2 * Margin), c.Height - (2 * Margin)));
                }
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A pixel of the rim, (x, y) from its outer top-left corner in a rim <paramref name="w"/> by <paramref name="h"/>: dressed blocks, lit on the outer top and left, falling away at the well's edge.</summary>
    private static double RimTone(int x, int y, int w, int h)
    {
        var corner = (x < Rim || x >= w - Rim) && (y < Rim || y >= h - Rim);
        if (corner)
        {
            // A capstone, bevelled toward the light.
            var (cx, cy) = (x < Rim ? x : x - (w - Rim), y < Rim ? y : y - (h - Rim));
            return cx == 0 || cy == 0 ? 0.62 : cx == Rim - 1 || cy == Rim - 1 ? 0.26 : 0.48;
        }

        var across = y < Rim || y >= h - Rim;
        var along = across ? x : y;
        var inner = across ? (y < Rim ? y == Rim - 1 : y == h - Rim) : (x < Rim ? x == Rim - 1 : x == w - Rim);
        var outer = across ? (y == 0 || y == h - 1) : (x == 0 || x == w - 1);
        var lit = y == 0 || x == 0;
        return inner ? 0.14 : along % 9 == 0 ? 0.22 : lit ? 0.52 : outer ? 0.3 : 0.38 - (0.02 * (along % 3));
    }

    /// <summary>A pixel of the well at (ix, iy) from its top-left: the back wall, the side walls, or a step.</summary>
    private static void Inside(Canvas c, int x, int y, int ix, int iy)
    {
        if (iy < BackRows)
        {
            // The back wall's face, two courses of brick.
            var joint = iy == 2 || (ix + (iy < 2 ? 0 : 5)) % 10 == 0;
            c.Put(x, y, Palette.Stone, joint ? 0.08 : 0.22 - (0.03 * iy));
            return;
        }

        var step = Math.Min(RoomShape.Steps - 1, (iy - BackRows) / DrawnStepRows);
        var row = iy - BackRows - (step * DrawnStepRows);
        var fade = 1 - (0.22 * step);
        if (step == RoomShape.Steps - 1 && row >= TreadRows - 1)
        {
            // Under the front rim the way goes on down, into the dark and a cold glow rising from below.
            var mouth = row - (TreadRows - 1);
            if (mouth == 0)
            {
                c.Put(x, y, Palette.Night, 0.05);
            }
            else
            {
                c.Put(x, y, Palette.Frost, (0.1 * mouth) - (Math.Abs(ix - (Wide / 2)) > 12 ? 0.08 : 0));
            }

            return;
        }

        if (ix < 3 || ix >= Wide - 3)
        {
            // The side walls' faces: the left faces the light, the right does not.
            var left = ix < 3;
            c.Put(x, y, Palette.Stone, ((left ? 0.28 - (0.04 * ix) : 0.1) * fade) + (row == 0 ? 0.04 : 0));
            return;
        }

        var tread = row < TreadRows;
        var runner = ix is >= RunnerLeft and <= RunnerRight;
        if (runner)
        {
            var trim = ix is RunnerLeft or RunnerRight;
            if (trim && tread)
            {
                c.Put(x, y, Palette.Gold, (0.4 - (0.06 * row)) * fade);
            }
            else
            {
                c.Put(x, y, Palette.Blood, (tread ? 0.46 - (0.05 * row) + (row == TreadRows - 1 ? 0.1 : 0) : 0.22 - (0.05 * (row - TreadRows))) * fade);
            }

            return;
        }

        var shade = ix is 3 or Wide - 4 ? 0.08 : 0;
        if (tread)
        {
            // The tread, its front edge catching the light, its flags jointed.
            var joint = row < TreadRows - 1 && (ix + (step * 6)) % 12 == 0;
            var nose = row == TreadRows - 1;
            c.Put(x, y, Palette.Stone, ((joint ? 0.26 : nose ? 0.56 : 0.42 - (0.03 * row)) - shade) * fade);
        }
        else
        {
            // The riser, its face toward the view in shade, darkest under the nose above it.
            c.Put(x, y, Palette.Stone, (row == TreadRows ? 0.06 : 0.18 - (0.04 * (row - TreadRows - 1)) - shade) * fade);
        }
    }

    /// <summary>
    /// Frost sigils cut in the rim, clockwise from the top left. In frame <paramref name="frame"/> every
    /// fourth burns brightest, so a pulse runs round the rim from frame to frame.
    /// </summary>
    private static Canvas Sigils(int frame)
    {
        var c = Frame();
        string[][] glyphs = [["x.x", ".x.", "x.x"], [".x.", "xxx", ".x."], ["xx.", ".x.", ".xx"], ["x..", "xxx", "..x"], [".xx", "x..", ".xx"]];
        var i = 0;
        foreach (var (x, y) in Places())
        {
            var glyph = glyphs[i % glyphs.Length];
            var pulse = ((i - frame) % SpriteNames.StairSigilFrames + SpriteNames.StairSigilFrames) % SpriteNames.StairSigilFrames;
            var tone = pulse switch { 0 => 1.0, 1 => 0.78, 3 => 0.66, _ => 0.52 };
            for (var gy = 0; gy < 3; gy++)
            {
                for (var gx = 0; gx < 3; gx++)
                {
                    if (glyph[gy][gx] == 'x')
                    {
                        c.Put(x + gx, y + gy, Palette.Frost, tone - (gy * 0.06));
                    }
                }
            }

            i++;
        }

        return c;
    }

    /// <summary>The top-left pixel of each sigil on the rim, clockwise from the top left.</summary>
    private static IEnumerable<(int X, int Y)> Places()
    {
        const int Middle = Margin + 1;
        const int Right = Edge + Wide + 1;
        const int Bottom = Edge + Deep + 1;
        for (var k = 0; k < 5; k++)
        {
            yield return (Edge + 2 + (8 * k), Middle);
        }

        for (var k = 0; k < 4; k++)
        {
            yield return (Right, Edge + 2 + (8 * k));
        }

        for (var k = 4; k >= 0; k--)
        {
            yield return (Edge + 2 + (8 * k), Bottom);
        }

        for (var k = 3; k >= 0; k--)
        {
            yield return (Middle, Edge + 2 + (8 * k));
        }
    }

    /// <summary>Two red bands barring the well corner to corner, bound by a sigil round a burning eye.</summary>
    private static Canvas Ward()
    {
        var c = Frame();
        var (w, h) = (Wide + 2, Deep + 2);
        for (var iy = -1; iy <= Deep; iy++)
        {
            for (var ix = -1; ix <= Wide; ix++)
            {
                // Distance across each diagonal, scaled to pixels.
                var a = Math.Abs((ix * h) - (iy * w)) / (double)w;
                var b = Math.Abs((ix * h) - ((Deep - 1 - iy) * w)) / (double)w;
                if (Math.Min(a, b) < 1.6)
                {
                    c.Put(ix + Edge, iy + Edge, Palette.Blood, (a < b ? 0.8 : 0.62) - (Math.Min(a, b) * 0.2) + (((ix + iy) % 4 == 0) ? 0.15 : 0));
                }
            }
        }

        var (cx, cy) = (Edge + (Wide / 2), Edge + (Deep / 2));
        for (var y = cy - 9; y <= cy + 9; y++)
        {
            for (var x = cx - 9; x <= cx + 9; x++)
            {
                var d = Math.Abs(x - cx) + Math.Abs(y - cy);
                if (d is 8 or 9)
                {
                    c.Put(x, y, Palette.Blood, d == 8 ? 0.95 : 0.7);
                }
                else if (d <= 3)
                {
                    c.Put(x, y, Palette.Fire, 1 - (0.2 * d));
                }
                else if (d <= 7)
                {
                    c.Put(x, y, Palette.Night, 0.12);
                }
            }
        }

        foreach (var (x, y) in ((int, int)[])[(cx, cy - 6), (cx - 6, cy), (cx + 6, cy), (cx, cy + 6)])
        {
            c.Put(x, y, Palette.Blood, 1);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A squared stone post on a plinth, a crystal on its cap, glowing when <paramref name="lit"/>.</summary>
    private static Canvas Post(bool lit)
    {
        var c = new Canvas(9, 20);
        const double Cx = 4.5;
        c.Ball(Cx, 18.4, 4, 1.4, Palette.Stone, ambient: 0.14, bias: -0.04);
        c.Cone(Cx, 16, 17, 3.6, 3.6, Palette.Stone, ambient: 0.12, bias: -0.1);
        c.Cone(Cx, 8, 15, 2.2, 2.6, Palette.Stone, ambient: 0.12, bias: -0.16);
        for (var x = 2; x <= 6; x++)
        {
            c.Put(x, 11, Palette.Gold, x < 5 ? 0.55 : 0.32);
        }

        c.Cone(Cx, 6, 7, 3.4, 3.4, Palette.Stone, ambient: 0.16, bias: -0.06);
        c.Fill(
            (x, y) => y <= 5 && Math.Abs(x + 0.5 - Cx) <= (y < 3 ? y + 0.5 : 5.5 - y),
            Palette.Frost,
            (x, y) => lit ? 0.62 + (x < 4 ? 0.3 : 0) - (0.05 * y) : 0.06 + (x < 4 ? 0.1 : 0));
        c.Rim(0.2);
        c.Outline(Palette.Outline);
        return c;
    }
}
