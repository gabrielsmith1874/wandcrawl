using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// Room dressing: what stands in a Room and lies on its floor so each Room kind reads as its own
/// place. On the north wall a crimson banner and a torch in its bracket; on the floor candles, an urn,
/// a stone coffin, a barrel and stacked crates, a spire of rock, glowing mushrooms and reeds; flat on
/// the ground bones, a crack, a rug, pebbles, a sheet of silk and a cobweb in the corner; the Brood
/// Mother's egg sacs; the Shop's Stall and its Shopkeeper, cowering behind it; and a shut Door's iron gate,
/// across or along its doorway, with the red sigil that seals a locked one.
/// </summary>
internal static class DressingScripts
{
    public static IEnumerable<Sprite> Draw(ulong seed)
    {
        var rng = Rng.Stream(seed, "art.dressing");
        for (var f = 0; f < SpriteNames.FlameFrames; f++)
        {
            yield return new Sprite(SpriteNames.Torch(f), Torch(f), 3, 15);
            yield return new Sprite(SpriteNames.Candles(f), Candles(f), 6, 12);
        }

        yield return new Sprite(SpriteNames.Banner, Banner(), 5, 25);
        yield return new Sprite(SpriteNames.Urn, Urn(), 4, 11);
        yield return new Sprite(SpriteNames.Coffin, Coffin(rng), 7, 21);
        yield return new Sprite(SpriteNames.Barrel, Barrel(), 5, 13);
        yield return new Sprite(SpriteNames.Crates, Crates(), 8, 16);
        yield return new Sprite(SpriteNames.Stalagmite, Stalagmite(rng), 5, 19);
        yield return new Sprite(SpriteNames.Mushrooms, Mushrooms(), 5, 9);
        yield return new Sprite(SpriteNames.Reeds, Reeds(), 6, 15);
        yield return new Sprite(SpriteNames.EggSac, EggSac(), 7, 11);
        yield return new Sprite(SpriteNames.Stall, Stall(), StallHalf + 1, 17);
        for (var f = 0; f < SpriteNames.ShopkeeperFrames; f++)
        {
            yield return new Sprite(SpriteNames.Shopkeeper(f), Shopkeeper(f), 7, 16);
        }
        yield return new Sprite(SpriteNames.Web, Web(), 12, 8);
        yield return new Sprite(SpriteNames.Bones, Bones(), 6, 4);
        yield return new Sprite(SpriteNames.Crack, Crack(rng), 9, 4);
        yield return new Sprite(SpriteNames.Rug, Rug(rng), 13, 20);
        yield return new Sprite(SpriteNames.Pebbles, Pebbles(), 4, 3);
        yield return new Sprite(SpriteNames.Cobweb, Cobweb(), 0, 0);
        for (var f = 0; f < SpriteNames.GateFrames; f++)
        {
            yield return new Sprite(SpriteNames.DoorAcross(f), Gate(across: true, f), 0, 0);
            yield return new Sprite(SpriteNames.DoorAlong(f), Gate(across: false, f), 0, 0);
        }

        yield return new Sprite(SpriteNames.DoorSeal, Seal(), 6, 6);
    }

    /// <summary>
    /// An iron gate seen from above, as wide as a doorway: bars over the dark of the Passage beyond,
    /// held by two rails riveted in gold. <paramref name="across"/> spans a north or south wall; else it runs along an east or west one.
    /// It opens as two leaves sliding apart into the walls: frame <paramref name="frame"/> has each slid
    /// that many sixths of its length, the part inside the wall cut off.
    /// </summary>
    private static Canvas Gate(bool across, int frame)
    {
        const int Long = FloorPlan.DoorWidth;
        const int Half = Long / 2;
        const int Deep = 12;
        var slide = frame * Half / SpriteNames.GateFrames;
        var c = across ? new Canvas(Long, Deep) : new Canvas(Deep, Long);
        for (var at = 0; at < Long; at++)
        {
            // Where on the shut gate this pixel of a slid leaf comes from; in the gap between the leaves, nothing.
            var along = at < Half - slide ? at + slide : at >= Half + slide ? at - slide : -1;
            for (var depth = 0; along >= 0 && depth < Deep; depth++)
            {
                var (x, y) = across ? (at, depth) : (depth, at);
                var rail = depth is 2 or 3 or 8 or 9;
                var bar = along % 5 is 1 or 2;
                if (rail)
                {
                    c.Put(x, y, Palette.Stone, (depth is 2 or 8 ? 0.62 : 0.34) - (0.003 * along));
                }
                else if (bar)
                {
                    c.Put(x, y, Palette.Stone, along % 5 == 1 ? 0.5 : 0.28);
                }
                else
                {
                    c.Put(x, y, Palette.Night, 0.1);
                }

                if (rail && along % 5 == 1 && depth is 2 or 8)
                {
                    c.Put(x, y, Palette.Gold, 0.7);
                }
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A diamond of red runes round a burning eye, sealing a locked Door.</summary>
    private static Canvas Seal()
    {
        var c = new Canvas(13, 13);
        for (var y = 0; y < 13; y++)
        {
            for (var x = 0; x < 13; x++)
            {
                var d = Math.Abs(x - 6) + Math.Abs(y - 6);
                if (d is 5 or 6)
                {
                    c.Put(x, y, Palette.Blood, d == 5 ? 0.95 : 0.7);
                }
                else if (d <= 2)
                {
                    c.Put(x, y, Palette.Fire, 1 - (0.25 * d));
                }
            }
        }

        foreach (var (x, y) in ((int, int)[])[(6, 3), (3, 6), (9, 6), (6, 9)])
        {
            c.Put(x, y, Palette.Blood, 1);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A crimson banner on a gold rod, its tail cut in a swallowtail, a gold star on it.</summary>
    private static Canvas Banner()
    {
        var c = new Canvas(11, 26);
        c.Fill(
            (x, y) => x is >= 1 and <= 9 && y is >= 2 and <= 23 && !(y >= 20 && Math.Abs(x - 5) < y - 19),
            Palette.Blood,
            (x, y) => 0.62 - (0.05 * x) - (x is 3 or 7 ? 0.14 : 0) + (x is 2 or 6 ? 0.08 : 0) - (0.01 * y));
        for (var y = 3; y <= 20; y += 17)
        {
            for (var x = 1; x <= 9; x++)
            {
                c.Put(x, y, Palette.Gold, x < 5 ? 0.6 : 0.4);
            }
        }

        foreach (var (x, y, tone) in ((int, int, double)[])[(5, 8, 0.9), (4, 9, 0.7), (5, 9, 1), (6, 9, 0.6), (3, 10, 0.55), (4, 10, 0.75), (5, 10, 0.85), (6, 10, 0.6), (7, 10, 0.45), (4, 11, 0.6), (5, 11, 0.7), (6, 11, 0.5), (5, 12, 0.55)])
        {
            c.Put(x, y, Palette.Gold, tone);
        }

        for (var x = 0; x <= 10; x++)
        {
            c.Put(x, 1, Palette.Gold, x < 5 ? 0.75 : 0.45);
        }

        c.Put(0, 0, Palette.Gold, 0.8);
        c.Put(10, 0, Palette.Gold, 0.5);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <param name="frame">Which of the two flames.</param>
    private static Canvas Torch(int frame)
    {
        var c = new Canvas(7, 16);

        // An iron plate on the wall and the bracket that holds the torch out from it.
        c.Fill((x, y) => x is >= 2 and <= 4 && y is >= 12 and <= 14, Palette.Stone, (x, _) => x == 2 ? 0.45 : 0.25);
        c.Put(3, 11, Palette.Stone, 0.4);
        c.Fill((x, y) => x == 3 && y is >= 6 and <= 10, Palette.Wood, (_, y) => 0.55 - (0.03 * y));
        c.Put(2, 7, Palette.Stone, 0.35);
        c.Put(4, 7, Palette.Stone, 0.2);
        var (a, b) = frame == 0 ? (5.5, 4.0) : (4.2, 5.4);
        c.Fill(
            (x, y) =>
            {
                var (px, py) = (x + 0.5, y + 0.5);
                return py < 6.6 && (Math.Abs(px - 3.1) < (py - (6.2 - a)) * 0.45 || Math.Abs(px - 4.0) < (py - (6.2 - b)) * 0.4);
            },
            Palette.Fire,
            (x, y) => 1.0 - (0.5 * (6.2 - y) / 6.0) + (x == 3 ? 0.1 : 0));
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>
    /// Four tall candles of bone-white wax in a pool of melted wax, each stick two pixels wide and outlined on its own,
    /// wax running down their sides; each flame a hot core under an orange tip, drawn over the outline so it glows.
    /// </summary>
    /// <param name="frame">Which way the flames lean.</param>
    private static Canvas Candles(int frame)
    {
        var c = new Canvas(13, 14);
        (int X, int Top)[] candles = [(1, 7), (4, 5), (7, 8), (10, 6)];
        for (var x = 1; x <= 11; x++)
        {
            c.Put(x, 12, Palette.Bone, 0.25);
        }
        foreach (var (x, top) in candles)
        {
            for (var y = top; y <= 11; y++)
            {
                c.Put(x, y, Palette.Bone, y == top ? 0.55 : 0.45);
                c.Put(x + 1, y, Palette.Bone, y == top ? 0.35 : 0.25);
            }

            c.Put(x + 1, top + 2 + (x % 3), Palette.Bone, 0.3);
        }

        c.Outline(Palette.Outline);
        foreach (var (x, top) in candles)
        {
            var lean = (frame + x) % 2;
            c.Set(x, top - 1, Palette.Fire[4]);
            c.Set(x + lean, top - 2, Palette.Fire[5]);
            c.Set(x + lean, top - 3, Palette.Fire[6]);
        }

        return c;
    }

    private static Canvas Urn()
    {
        var c = new Canvas(9, 12);
        c.Ball(4.5, 7, 4, 4, Palette.Rust, ambient: 0.14, bias: -0.04);
        c.Cone(4.5, 1, 3, 1.4, 1.9, Palette.Rust, ambient: 0.2, bias: 0.05);
        for (var x = 2; x <= 6; x++)
        {
            c.Put(x, 1, Palette.Rust, x < 5 ? 0.75 : 0.5);
            c.Put(x, 6, Palette.Gold, x < 4 ? 0.55 : 0.3);
        }

        c.Put(4, 1, Palette.Night, 0.1);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A stone coffin seen from above, broad at the shoulders, a sword carved on its lid, moss in its seams.</summary>
    private static Canvas Coffin(Rng rng)
    {
        var c = new Canvas(15, 22);
        (double X, double Y)[] lid = [(4, 1), (11, 1), (13.5, 5), (12, 17), (3, 17), (1.5, 5)];
        c.Polygon(lid, Palette.Stone, (x, y) => 0.62 - (0.025 * x) - (0.006 * y));
        c.Fill((x, y) => y is >= 17 and <= 20 && x >= 3 && x <= 11, Palette.Stone, (x, _) => 0.3 - (0.01 * x));
        c.Line(7, 4, 7, 14, Palette.Stone[1]);
        c.Line(5, 7, 9, 7, Palette.Stone[1]);
        c.Put(8, 5, Palette.Stone, 0.8);
        c.Put(8, 9, Palette.Stone, 0.78);
        foreach (var (x, y) in ((int, int)[])[(2, 6), (12, 12), (4, 16), (10, 2)])
        {
            c.Put(x + rng.NextInt(0, 2), y, Palette.Moss, 0.45);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    private static Canvas Barrel()
    {
        var c = new Canvas(11, 14);
        c.Fill(
            (x, y) =>
            {
                var half = 4.2 + (0.6 * (1 - Math.Abs((y - 7.5) / 5.5)));
                return y is >= 2 and <= 12 && Math.Abs(x + 0.5 - 5.5) <= half;
            },
            Palette.Wood,
            (x, y) => 0.7 - (0.06 * Math.Abs(x - 3)) - (0.012 * y) - (x % 3 == 0 ? 0.06 : 0));
        foreach (var y in (int[])[4, 10])
        {
            for (var x = 0; x <= 10; x++)
            {
                if (c.Filled(x, y))
                {
                    c.Put(x, y, Palette.Stone, x < 5 ? 0.4 : 0.22);
                }
            }
        }

        c.Ball(5.5, 2, 4.4, 1.6, Palette.Wood, ambient: 0.45, bias: 0.12);
        c.Ball(5.5, 2, 3, 0.9, Palette.Wood, ambient: 0.2, bias: -0.15);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A crate with a smaller one in front of it, planked and nailed.</summary>
    // Half the Stall's width, as wide as its row of Wares with room at either end.
    private const int StallHalf = Shop.Apart + 16;

    /// <summary>
    /// The Shop's Stall seen from above at a slant: a planked counter top lit from the top left, a gold
    /// trim along its front edge, a striped crimson drape hanging below it in scallops, and a stout leg at
    /// either end.
    /// </summary>
    private static Canvas Stall()
    {
        const int Wide = (2 * StallHalf) + 1;
        var c = new Canvas(Wide + 2, 19);
        for (var x = 0; x < Wide; x++)
        {
            var fall = 0.0015 * x;
            for (var y = 0; y < 4; y++)
            {
                c.Put(x + 1, y + 1, Palette.Wood, (y == 0 ? 0.82 : 0.7) - fall - (x % 12 == 11 ? 0.18 : 0));
            }

            c.Put(x + 1, 5, Palette.Gold, 0.7 - fall);
            var hem = x % 8 is >= 2 and <= 5 ? 15 : 14;
            for (var y = 6; y <= hem; y++)
            {
                c.Put(x + 1, y, Palette.Blood, (x / 4 % 2 == 0 ? 0.62 : 0.46) - fall - (0.012 * y));
            }
        }

        foreach (var left in (int[])[2, Wide - 5])
        {
            for (var y = 15; y <= 17; y++)
            {
                for (var x = left; x < left + 3; x++)
                {
                    c.Put(x + 1, y, Palette.Wood, x == left ? 0.3 : 0.18);
                }
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>
    /// The Shopkeeper, crouched and cowering: hands clasped over a green cap, wide eyes glancing about, mouth
    /// agape and a bead of sweat, a green tunic belted in gold. Frame <paramref name="frame"/> trembles a pixel
    /// aside and glances the other way.
    /// </summary>
    private static Canvas Shopkeeper(int frame)
    {
        string[] rows =
        [
            "....sSsSs....",
            "...sSSSSSs...",
            "..cccCCCCCc..",
            ".sCcCCCCCCCs.",
            ".sSsSSSSSSdS.",
            frame == 0 ? ".SspwSSSpwdS." : ".SswpSSSwpdS.",
            ".SSwwSSSwwdS.",
            "..SSSSoSSSd..",
            "..TSSSoSSdT..",
            ".TTTSSSSdTTT.",
            "TTtTTTTTTTtTT",
            "TtttTTTTTttTT",
            "TtttgggggttTT",
            "TtttTTTTTttTT",
            ".TTTTTTTTTTT.",
            ".dd.......dd.",
        ];
        var c = new Canvas(16, 18);
        c.Stamp(1 + frame, 1, rows, ch => ch switch
        {
            's' => Palette.Skin[3],
            'S' => Palette.Skin[2],
            'd' => Palette.Skin[1],
            'o' => Palette.Skin[0],
            'c' => Palette.Moss[4],
            'C' => Palette.Moss[3],
            'w' => Palette.Bone[4],
            'p' => Palette.Outline,
            't' => Palette.Moss[3],
            'g' => Palette.Gold[3],
            _ => Palette.Moss[2],
        });
        c.Outline(Palette.Outline);

        // A bead of sweat off the brow, clear of the outline.
        c.Set(13 + frame, 3 + frame, Palette.Frost[^1]);
        return c;
    }

    private static Canvas Crates()
    {
        var c = new Canvas(17, 17);
        Crate(c, 0, 1, 11, 4, 9);
        Crate(c, 8, 8, 8, 3, 6);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A crate <paramref name="wide"/> across at (x, y): a top <paramref name="top"/> rows deep, a front <paramref name="front"/> rows high.</summary>
    private static void Crate(Canvas c, int x, int y, int wide, int top, int front)
    {
        for (var row = 0; row < top + front; row++)
        {
            for (var column = 0; column < wide; column++)
            {
                var onTop = row < top;
                var plank = onTop ? column % 4 == 3 : row % 3 == 2;
                // The front stays a step above a dark floor, so a crate reads whole, not as a lid alone.
                c.Put(x + column, y + row, Palette.Wood, (onTop ? 0.72 : 0.56) - (0.015 * column) - (plank ? (onTop ? 0.14 : 0.08) : 0));
            }
        }

        // Dark corner posts down the front, nailed top and bottom.
        for (var row = top; row < top + front; row++)
        {
            c.Put(x, y + row, Palette.Wood, 0.2);
            c.Put(x + wide - 1, y + row, Palette.Wood, 0.14);
        }

        foreach (var row in (int[])[top, top + front - 1])
        {
            c.Put(x + 1, y + row, Palette.Stone, 0.6);
            c.Put(x + wide - 2, y + row, Palette.Stone, 0.4);
        }
    }

    private static Canvas Stalagmite(Rng rng)
    {
        var c = new Canvas(11, 20);
        c.Cone(5.5, 1, 18, 0.7, 4.6, Palette.Stone, ambient: 0.12, bias: 0.02);
        c.Cone(3.5, 10, 18, 0.5, 2.2, Palette.Stone, ambient: 0.16, bias: 0.06);
        for (var y = 5; y <= 17; y += 4)
        {
            for (var x = 0; x < 11; x++)
            {
                if (c.Filled(x, y) && (x + y) % 3 != 0)
                {
                    c.Put(x, y, Palette.Stone, 0.2);
                }
            }
        }

        foreach (var x in (int[])[2, 6, 8])
        {
            c.Put(x, 18, Palette.Moss, 0.4 + (rng.NextInt(0, 2) * 0.2));
        }

        c.Put(5, 2, Palette.Frost, 0.8);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>Three pale mushrooms whose caps glow the icy blue of the cave.</summary>
    private static Canvas Mushrooms()
    {
        var c = new Canvas(12, 10);
        foreach (var (x, top, cap) in ((double, int, double)[])[(3, 4, 2.2), (7, 2, 2.8), (10, 6, 1.6)])
        {
            for (var y = top + 1; y <= 8; y++)
            {
                c.Put((int)x, y, Palette.Bone, 0.62);
            }

            c.Ball(x + 0.5, top + 0.6, cap, cap * 0.6, Palette.Frost, ambient: 0.45, bias: 0.2);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>Reeds leaning from a clump at the water's edge, two of them topped with brown heads.</summary>
    private static Canvas Reeds()
    {
        var c = new Canvas(13, 16);
        foreach (var (top, lean, tone) in ((int, int, double)[])[(3, -3, 0.6), (1, 0, 0.8), (5, 3, 0.5), (2, 1, 0.7), (6, -1, 0.45)])
        {
            var bottom = (6 + (lean / 2), 15);
            c.Line(bottom.Item1, bottom.Item2, 6 + lean, top, Palette.Moss[(int)(tone * 4)]);
        }

        c.Rect(6, 1, 1, 3, Palette.Wood[3]);
        c.Rect(9, 5, 1, 3, Palette.Wood[2]);
        c.Outline(Palette.Outline);
        return c;
    }

    private static Canvas Bones()
    {
        var c = new Canvas(13, 8);
        c.Line(5, 6, 11, 2, Palette.Bone[3]);
        c.Line(6, 1, 12, 6, Palette.Bone[2]);
        foreach (var (x, y) in ((int, int)[])[(11, 1), (12, 2), (5, 7), (12, 7), (6, 0)])
        {
            c.Put(x, y, Palette.Bone, 0.8);
        }

        c.Ball(3, 3.2, 2.6, 2.4, Palette.Bone, ambient: 0.3, bias: 0.1);
        c.Put(2, 3, Palette.Night, 0);
        c.Put(4, 3, Palette.Night, 0);
        c.Put(3, 5, Palette.Night, 0.2);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A crack forking through the paving, its far lip catching the light.</summary>
    private static Canvas Crack(Rng rng)
    {
        var c = new Canvas(19, 9);
        var (x, y) = (0, 4);
        while (x < 18)
        {
            var (nx, ny) = (x + 2 + rng.NextInt(0, 2), Math.Clamp(y + rng.NextInt(-1, 2), 1, 7));
            c.Line(x, y, nx, ny, Palette.Outline);
            x = nx;
            y = ny;
        }

        c.Line(8, 4, 11, 8, Palette.Outline);
        for (var i = 0; i < 19; i++)
        {
            for (var j = 1; j < 9; j++)
            {
                if (c.Get(i, j) == Palette.Outline && !c.Filled(i, j - 1))
                {
                    c.Put(i, j - 1, Palette.Stone, 0.42);
                }
            }
        }

        return c;
    }

    /// <summary>A worn crimson rug with a gold border, diamonds down its middle and a pale fringe at each end.</summary>
    private static Canvas Rug(Rng rng)
    {
        var c = new Canvas(27, 41);
        c.Fill(
            (x, y) => x is >= 1 and <= 25 && y is >= 2 and <= 38,
            Palette.Blood,
            (x, y) =>
            {
                var border = x is 3 or 23 || y is 4 or 36;
                var diamond = Math.Abs(x - 13) + Math.Abs(((y - 4) % 10) - 5) is 4 or 5 && y is > 5 and < 35;
                var worn = rng.NextInt(0, 100) < 6 ? 0.1 : 0;
                return (border || diamond ? 0.2 : 0.42) + worn - (0.004 * y);
            });
        for (var x = 3; x <= 23; x++)
        {
            c.Put(x, 4, Palette.Gold, 0.45);
            c.Put(x, 36, Palette.Gold, 0.35);
        }

        for (var y = 4; y <= 36; y++)
        {
            c.Put(3, y, Palette.Gold, 0.45);
            c.Put(23, y, Palette.Gold, 0.35);
        }

        c.Put(13, 20, Palette.Gold, 0.6);
        for (var x = 2; x <= 24; x += 2)
        {
            c.Put(x, 1, Palette.Bone, 0.6);
            c.Put(x, 39, Palette.Bone, 0.5);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    private static Canvas Pebbles()
    {
        var c = new Canvas(10, 6);
        foreach (var (x, y, tone) in ((int, int, double)[])[(1, 2, 0.6), (4, 1, 0.5), (5, 3, 0.7), (8, 2, 0.45), (2, 4, 0.4)])
        {
            c.Put(x, y, Palette.Stone, tone);
            c.Put(x + 1, y, Palette.Stone, tone - 0.2);
            c.Put(x, y + 1, Palette.Stone, 0.1);
        }

        return c;
    }

    /// <summary>A clutch of cream eggs laid side by side on a flat pad of silk, each lit from the top left with the dark speck of a brood low inside, a few threads tying it down.</summary>
    private static Canvas EggSac()
    {
        var c = new Canvas(15, 12);
        c.Ball(7, 9.5, 6.6, 2.2, Palette.Bone, ambient: 0.25, bias: -0.15);
        foreach (var (x, y) in ((double, double)[])[(3.5, 8), (7.5, 7), (11.5, 8), (5.5, 4.5), (9.5, 4.5)])
        {
            c.Ball(x, y, 2.3, 2.1, Palette.Skin, ambient: 0.3, bias: 0.15);
        }

        foreach (var (x, y) in ((int, int)[])[(3, 8), (7, 7), (11, 8), (5, 4), (9, 4)])
        {
            c.Put(x + 1, y + 1, Palette.Skin, 0.1);
            c.Put(x - 1, y - 1, Palette.Bone, 1);
        }

        foreach (var (x0, y0, x1, y1) in ((int, int, int, int)[])[(0, 11, 2, 9), (14, 11, 12, 9)])
        {
            c.Line(x0, y0, x1, y1, Palette.Bone[1]);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A sheet of silk seen from above: eight spokes from a bright hub, strung with three rings of straight threads between them.</summary>
    private static Canvas Web()
    {
        var c = new Canvas(25, 17);
        var thread = Palette.Bone[1];
        (int X, int Y) At(int r, int a)
        {
            var (x, y) = Turns.Around(0, 0, r, (a * Turns.Whole / 8) + (Turns.Whole / 32));
            return (12 + x, 8 + (y * 2 / 3));
        }

        for (var a = 0; a < 8; a++)
        {
            var (x, y) = At(12, a);
            c.Line(12, 8, x, y, thread);
            foreach (var r in (int[])[4, 8, 11])
            {
                var (x0, y0) = At(r, a);
                var (x1, y1) = At(r, a + 1);
                c.Line(x0, y0, x1, y1, thread);
            }
        }

        c.Set(12, 8, Palette.Bone[2]);
        return c;
    }

    /// <summary>A cobweb in a top-left corner: threads fanning from the corner, strung with three arcs.</summary>
    private static Canvas Cobweb()
    {
        var c = new Canvas(14, 14);
        var thread = Palette.Bone[1];
        foreach (var (x, y) in ((int, int)[])[(13, 1), (11, 7), (7, 11), (1, 13)])
        {
            c.Line(0, 0, x, y, thread);
        }

        foreach (var r in (int[])[4, 8, 12])
        {
            for (var a = 0; a <= 12; a++)
            {
                var (x, y) = Turns.Around(0, 0, r, (Turns.Whole / 4) + (a * Turns.Whole / 48));
                if ((a + r) % 2 == 0)
                {
                    c.Set(x, y, r == 4 ? Palette.Bone[2] : thread);
                }
            }
        }

        return c;
    }
}
