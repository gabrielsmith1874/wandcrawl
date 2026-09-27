using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Wizard's lair, the Hub: the Trapdoor, its lid swinging up in frames over the dark below; the Wizard's horned
/// throne; and its hoard of gold, whole and as the Hero left it.
/// </summary>
internal static class LairScripts
{
    public const int TrapdoorWidth = 21;
    public const int TrapdoorHeight = 22;

    public const int ThroneWidth = 35;
    public const int ThroneHeight = 46;

    public const int HoardWidth = 31;
    public const int HoardHeight = 17;

    public const int SealWidth = 121;
    public const int SealHeight = 73;

    public const int RunnerWidth = 19;
    public const int RunnerHeight = 24;

    public static IEnumerable<Sprite> Draw()
    {
        for (var f = 0; f < SpriteNames.TrapdoorFrames; f++)
        {
            yield return new Sprite(SpriteNames.Trapdoor(f), Trapdoor(f), 10, 14);
        }

        yield return new Sprite(SpriteNames.Throne, Throne(), ThroneWidth / 2, ThroneHeight - 1);
        for (var stage = 0; stage < SpriteNames.HoardStages; stage++)
        {
            yield return new Sprite(SpriteNames.Hoard(stage), Hoard(stage), HoardWidth / 2, HoardHeight - 2);
        }

        yield return new Sprite(SpriteNames.Pillar, Pillar(), 8, 33);
        yield return new Sprite(SpriteNames.HornedStatue, HornedStatue(), 13, 45);
        for (var f = 0; f < SpriteNames.FlameFrames; f++)
        {
            yield return new Sprite(SpriteNames.FireBowl(f), FireBowl(f), 10, 29);
            yield return new Sprite(SpriteNames.Candelabra(f), Candelabra(f), 6, 22);
        }

        yield return new Sprite(SpriteNames.Seal, Seal(), SealWidth / 2, SealHeight / 2);
        yield return new Sprite(SpriteNames.Runner, Runner(), RunnerWidth / 2, RunnerHeight - 1);
        yield return new Sprite(SpriteNames.HallWindow, HallWindow(), 10, 33);
        yield return new Sprite(SpriteNames.Blood, Blood(), 8, 5);
    }

    /// <summary>
    /// The Trapdoor seen from above: a stone frame round a hole whose walls fall away into the dark, under a lid of
    /// planks bound in iron with a ring to lift it by. It swings up on hinges along its far edge: frame 1 has it raised
    /// and foreshortened, frame 2 edge on, frame 3 standing open above the hinges, its underside showing.
    /// </summary>
    private static Canvas Trapdoor(int frame)
    {
        var c = new Canvas(TrapdoorWidth, TrapdoorHeight);
        const int Left = 2;
        const int Right = 18;
        const int Top = 9;
        const int Bottom = 20;

        // The frame, lit from the top left, and the hole: the far wall of the shaft catches a little light, then the dark.
        for (var y = Top - 1; y <= Bottom + 1; y++)
        {
            for (var x = Left - 1; x <= Right + 1; x++)
            {
                if (x < Left || x > Right || y < Top || y > Bottom)
                {
                    c.Put(x, y, Palette.Stone, x < Left || y < Top ? 0.62 : 0.4);
                    continue;
                }

                var wall = y - Top < 3;
                c.Put(x, y, wall ? Palette.Stone : Palette.Night, wall ? 0.3 - (0.08 * (y - Top)) : 0.02);
            }
        }

        // The lid: its rows from the hinges, each at its own tone, over the hole or standing above it.
        var (from, rows, tone) = frame switch
        {
            0 => (Top, Bottom - Top + 1, 0.62),
            1 => (Top, 8, 0.52),
            2 => (Top, 3, 0.3),
            _ => (Top - 8, 8, 0.36),
        };
        for (var row = 0; row < rows; row++)
        {
            var y = from + row;
            for (var x = Left; x <= Right; x++)
            {
                var seam = (x - Left) % 4 == 3;
                var band = rows > 3 && (row == rows / 4 || row == rows * 3 / 4);
                if (band)
                {
                    c.Put(x, y, Palette.Stone, x < 10 ? 0.5 : 0.36);
                }
                else
                {
                    c.Put(x, y, Palette.Wood, tone - (seam ? 0.16 : 0) - (0.008 * (x - Left)));
                }
            }
        }

        // The iron ring, near the free edge of the shut lid.
        if (frame == 0)
        {
            foreach (var (x, y) in ((int, int)[])[(9, 17), (10, 16), (11, 17), (10, 18)])
            {
                c.Put(x, y, Palette.Gold, 0.55);
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>
    /// The Wizard's throne, seen from the front, the largest thing on the dais: a high back of black stone trimmed in gold
    /// along its lit edges, crowned by two gold horns and a skull; a crimson cloth hung down it; a crimson cushion on the
    /// seat, lit from the top left; broad armrests either side.
    /// </summary>
    private static Canvas Throne()
    {
        var c = new Canvas(ThroneWidth, ThroneHeight);
        const double Mid = ThroneWidth / 2.0;

        // The back, then the seat and armrests in front of it.
        c.Cone(Mid, 9, 34, 8.0, 10.0, Palette.Night, ambient: 0.3, bias: 0.15);
        for (var y = 11; y <= 30; y++)
        {
            for (var x = (int)Mid - 4; x <= (int)Mid + 3; x++)
            {
                c.Put(x, y, Palette.Blood, 0.5 - (0.012 * y) - (x == (int)Mid - 4 ? 0.1 : 0));
            }
        }

        c.Cone(Mid, 30, 45, 11.0, 12.5, Palette.Night, ambient: 0.3, bias: 0.12);
        c.Ball(Mid, 33, 8.5, 2.8, Palette.Blood, ambient: 0.3, bias: 0.08);
        c.Ball(Mid - 2, 32.2, 4, 1.2, Palette.Blood, ambient: 0.5, bias: 0.2);
        foreach (var x in (double[])[Mid - 13, Mid + 13])
        {
            c.Cone(x, 27, 44, 2.6, 2.8, Palette.Night, ambient: 0.35, bias: 0.15);
            c.Ball(x, 27, 2.8, 1.5, Palette.Stone, ambient: 0.3, bias: 0.05);
        }

        // Gold trim along every top and left edge the light falls on.
        var trim = new List<(int X, int Y)>();
        for (var y = 0; y < ThroneHeight; y++)
        {
            for (var x = 0; x < ThroneWidth; x++)
            {
                if (c.Filled(x, y) && c.Get(x, y) != Palette.Blood[0] && (!c.Filled(x - 1, y) || !c.Filled(x, y - 1)) && y < 44)
                {
                    trim.Add((x, y));
                }
            }
        }

        foreach (var (x, y) in trim)
        {
            c.Put(x, y, Palette.Gold, x < Mid ? 0.6 : 0.42);
        }

        // Gold horns sweeping out and up from the top corners, thick at the root, a skull between them.
        (int X, int Y)[] horn = [(0, 0), (1, -1), (2, -2), (3, -3), (3, -4), (4, -5), (4, -6), (3, -8)];
        for (var i = 0; i < horn.Length; i++)
        {
            foreach (var side in (int[])[-1, 1])
            {
                var x = (int)Mid + (side * (7 + horn[i].X)) - (side > 0 ? 1 : 0);
                c.Put(x, 10 + horn[i].Y, Palette.Gold, (side < 0 ? 0.55 : 0.4) + (0.05 * i));
                if (i < 4)
                {
                    c.Put(x - side, 10 + horn[i].Y, Palette.Gold, (side < 0 ? 0.4 : 0.3) + (0.05 * i));
                }
            }
        }

        c.Ball(Mid, 7, 3.0, 2.6, Palette.Bone, ambient: 0.3, bias: 0.1);
        c.Set((int)Mid - 1, 7, Palette.Outline);
        c.Set((int)Mid + 1, 7, Palette.Outline);
        c.Set((int)Mid, 9, Palette.Outline);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>
    /// The Wizard's hoard at <paramref name="stage"/>: 0 a mound of gold coins glinting round an open coffer brimming with
    /// more, a crimson gem and a goblet on top; 1 the mound half gone; 2 a thin scatter round the coffer; 3 what the Hero
    /// left: the coffer tipped open and empty, a few coins strewn.
    /// </summary>
    private static Canvas Hoard(int stage)
    {
        var c = new Canvas(HoardWidth, HoardHeight);
        if (stage == 3)
        {
            Coffer(c, 11, 6, empty: true);
            foreach (var (x, y) in ((int, int)[])[(4, 13), (8, 14), (22, 12), (26, 14), (17, 15), (29, 13)])
            {
                c.Put(x, y, Palette.Gold, 0.75);
                c.Put(x + 1, y, Palette.Gold, 0.45);
            }

            c.Outline(Palette.Outline);
            return c;
        }

        var (spread, height) = stage switch { 0 => (14.5, 6.0), 1 => (11.0, 4.0), _ => (7.0, 2.2) };
        Coffer(c, 11, 2 + (stage * 2), empty: stage == 2);
        c.Ball(15.5, 12 + (stage * 0.8), spread, height, Palette.Gold, ambient: 0.3, bias: 0.05);
        if (stage == 0)
        {
            c.Ball(15.5, 9, 8, 4, Palette.Gold, ambient: 0.35, bias: 0.1);
            c.Ball(9, 11, 6, 3, Palette.Gold, ambient: 0.35, bias: 0.1);
            c.Ball(22, 11.5, 6, 3, Palette.Gold, ambient: 0.3, bias: 0.05);
            foreach (var (x, y) in ((int, int)[])[(3, 15), (7, 16), (24, 15), (28, 16), (13, 16)])
            {
                c.Put(x, y, Palette.Gold, 0.8);
            }
        }
        else if (stage == 1)
        {
            c.Ball(10, 11, 4, 2.2, Palette.Gold, ambient: 0.35, bias: 0.1);
        }

        // Coin edges and glints over the mound.
        for (var y = 0; y < HoardHeight; y++)
        {
            for (var x = 0; x < HoardWidth; x++)
            {
                if (c.Filled(x, y) && y > 6 && c.Get(x, y) != Palette.Wood[2] && (x * 7 + y * 3) % 11 == 0)
                {
                    c.Put(x, y, Palette.Gold, 0.95);
                }
                else if (c.Filled(x, y) && y > 6 && (x * 5 + y * 9) % 13 == 0)
                {
                    c.Put(x, y, Palette.Gold, 0.2);
                }
            }
        }

        if (stage == 0)
        {
            c.Ball(20, 7, 1.4, 1.2, Palette.Blood, ambient: 0.4, bias: 0.3);
            c.Put(8, 6, Palette.Gold, 0.8);
            c.Put(8, 7, Palette.Gold, 0.6);
            c.Put(7, 5, Palette.Gold, 0.9);
            c.Put(9, 5, Palette.Gold, 0.9);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A treasure coffer 10 wide with its lid open behind it, full of gold or empty.</summary>
    private static void Coffer(Canvas c, int x, int y, bool empty)
    {
        for (var row = 0; row < 4; row++)
        {
            for (var col = 0; col < 10; col++)
            {
                c.Put(x + col, y + row, Palette.Wood, 0.3 - (0.015 * col));
            }
        }

        for (var row = 4; row < 9; row++)
        {
            for (var col = 0; col < 10; col++)
            {
                var inside = row < 6 && col > 0 && col < 9;
                c.Put(x + col, y + row, inside ? (empty ? Palette.Night : Palette.Gold) : Palette.Wood, inside ? (empty ? 0.05 : 0.8) : 0.55 - (0.02 * col));
            }
        }

        for (var col = 0; col < 10; col++)
        {
            c.Put(x + col, y + 6, Palette.Gold, 0.5);
        }
    }

    /// <summary>
    /// A guardian carved in dark stone on a plinth: a robed, hooded figure with two great horns sweeping up from its hood,
    /// its hands resting on the pommel of a sword set point down before it, lit from the top left.
    /// </summary>
    private static Canvas HornedStatue()
    {
        var c = new Canvas(27, 47);

        // The plinth: a top lit from the left, a darker front with a moulding.
        c.Fill((x, y) => x is >= 2 and <= 24 && y is >= 38 and <= 46, Palette.Stone, (x, y) => (y < 41 ? 0.55 : 0.3) - (0.01 * x) - (y == 43 ? 0.1 : 0));

        // The robe, a cloak spread over the shoulders, the hood and its shadowed face.
        c.Cone(13.5, 15, 38, 5.5, 9.0, Palette.Night, ambient: 0.3, bias: 0.2);
        c.Ball(13.5, 16, 8.5, 4.0, Palette.Night, ambient: 0.3, bias: 0.22);
        c.Ball(13.5, 11, 4.2, 4.6, Palette.Night, ambient: 0.32, bias: 0.25);
        c.Ball(13.5, 12.5, 2.4, 2.4, Palette.Night, ambient: 0, bias: -0.3);
        c.Set(12, 12, Palette.Blood[3]);
        c.Set(15, 12, Palette.Blood[3]);

        // Horns from the crown of the hood, out and up, curling in at the tips.
        (int X, int Y)[] horn = [(0, 0), (1, -1), (2, -2), (3, -3), (4, -5), (4, -6), (4, -7), (3, -9)];
        for (var i = 0; i < horn.Length; i++)
        {
            foreach (var side in (int[])[-1, 1])
            {
                var x = 13 + (side * (3 + horn[i].X));
                c.Put(x, 8 + horn[i].Y, Palette.Stone, (side < 0 ? 0.7 : 0.45) + (0.03 * i));
                if (i < 4)
                {
                    c.Put(x, 9 + horn[i].Y, Palette.Stone, side < 0 ? 0.55 : 0.35);
                }
            }
        }

        // The sword: pommel and hands at the chest, the blade down the front to the plinth.
        for (var y = 22; y <= 38; y++)
        {
            c.Put(13, y, Palette.Stone, 0.6 - (0.01 * y));
        }

        c.Fill((x, y) => x is >= 10 and <= 17 && y == 22, Palette.Stone, (x, _) => x < 13 ? 0.65 : 0.45);
        c.Ball(13.5, 19.5, 2.6, 1.6, Palette.Stone, ambient: 0.3, bias: 0.1);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A bronze bowl of fire on a square stone pedestal; frame <paramref name="frame"/> sways the flames.</summary>
    private static Canvas FireBowl(int frame)
    {
        var c = new Canvas(21, 31);
        c.Fill((x, y) => x is >= 4 and <= 16 && y is >= 18 and <= 30, Palette.Stone, (x, y) => (y < 21 ? 0.6 : 0.34) - (0.012 * x) - (y == 27 ? 0.08 : 0));
        c.Ball(10.5, 15.5, 7.5, 3.0, Palette.Rust, ambient: 0.3, bias: 0.15);
        c.Ball(10.5, 13.5, 6.5, 1.4, Palette.Fire, ambient: 0.5, bias: 0.3);
        // Three tongues of flame, the middle tallest, leaning with the frame; red at the edges, a small hot core low in the middle.
        var sway = frame == 0 ? -1.0 : 1.0;
        (double X, double Top, double Half)[] tongues = [(10.5, 1.5, 3.2), (7.5 - (sway * 0.3), 6.0, 2.2), (13.5 - (sway * 0.3), 5.0, 2.2)];
        foreach (var (tx, tt, half) in tongues)
        {
            c.Fill(
                (x, y) =>
                {
                    var t = (13.5 - (y + 0.5)) / (13.5 - tt);
                    return t is >= 0 and <= 1 && Math.Abs(x + 0.5 - tx - (sway * t * t * 2)) < half * Math.Sqrt(1 - t);
                },
                Palette.Fire,
                (x, y) =>
                {
                    var t = (13.5 - (y + 0.5)) / (13.5 - tt);
                    var off = Math.Abs(x + 0.5 - tx - (sway * t * t * 2)) / Math.Max(0.5, half * Math.Sqrt(Math.Max(0.01, 1 - t)));
                    return 0.28 + (0.55 * (1 - off)) + (0.2 * (1 - t)) - (0.25 * t);
                });
        }

        c.Ball(10.5, 11.5, 2.2, 1.6, Palette.Fire, ambient: 0.9, bias: 0.1);
        c.Outline(Palette.Outline);

        // Sparks lifting off the tips, over the outline, so they glow against the dark.
        c.Put(frame == 0 ? 9 : 12, 0, Palette.Fire, 0.7);
        c.Put(frame == 0 ? 14 : 6, 2, Palette.Fire, 0.6);
        return c;
    }

    /// <summary>An iron candelabra of three candles, its flames drawn over the outline so they glow; frame <paramref name="frame"/> leans them.</summary>
    private static Canvas Candelabra(int frame)
    {
        var c = new Canvas(13, 23);
        c.Fill((x, y) => x == 6 && y is >= 8 and <= 20, Palette.Stone, (_, y) => 0.4 - (0.01 * y));
        c.Fill((x, y) => x is >= 3 and <= 9 && y == 21, Palette.Stone, (x, _) => x < 6 ? 0.45 : 0.25);
        c.Fill((x, y) => x is >= 1 and <= 11 && y == 8, Palette.Stone, (x, _) => x < 6 ? 0.5 : 0.3);
        foreach (var x in (int[])[1, 6, 11])
        {
            var top = x == 6 ? 3 : 5;
            c.Fill((cx, y) => cx == x && y >= top && y < 8, Palette.Bone, (_, y) => 0.95 - (0.35 * (y - top) / 5.0));
            c.Put(x - 1, 8, Palette.Gold, 0.5);
            c.Put(x + 1, 8, Palette.Gold, 0.35);
        }

        c.Outline(Palette.Outline);
        foreach (var x in (int[])[1, 6, 11])
        {
            var top = x == 6 ? 3 : 5;
            var lean = (frame + x) % 2 == 0 ? 0 : (x < 6 ? -1 : 1);
            c.Set(x, top - 1, Palette.Fire[4]);
            c.Set(x + lean, top - 2, Palette.Fire[5]);
            c.Set(x + lean, top - 3, Palette.Fire[6]);
        }

        return c;
    }

    /// <summary>
    /// The ritual seal set in the floor before the throne, seen from above: a gold ring round a band of dark violet
    /// runes, a crimson field inside a second gold ring, and a gold cross of four flared arms over a sun at the middle.
    /// </summary>
    private static Canvas Seal()
    {
        var c = new Canvas(SealWidth, SealHeight);
        const double Cx = SealWidth / 2.0;
        const double Cy = SealHeight / 2.0;
        for (var y = 0; y < SealHeight; y++)
        {
            for (var x = 0; x < SealWidth; x++)
            {
                var (nx, ny) = ((x + 0.5 - Cx) / Cx, (y + 0.5 - Cy) / Cy);
                var r = Math.Sqrt((nx * nx) + (ny * ny));
                if (r > 1)
                {
                    continue;
                }

                var lit = (nx + ny) < 0 ? 0.08 : -0.04;
                if (r > 0.95 || (r > 0.7 && r < 0.74))
                {
                    c.Put(x, y, Palette.Gold, 0.55 + lit);
                }
                else if (r > 0.74)
                {
                    // The rune band: crimson between the gold rings, with a gold tick every so often round it.
                    var tick = r > 0.8 && r < 0.9 && ((x * 7) + (y * 13)) % 17 == 0;
                    c.Put(x, y, tick ? Palette.Gold : Palette.Blood, tick ? 0.5 : 0.36 + lit + ((x + y) % 5 == 0 ? 0.06 : 0));
                }
                else
                {
                    c.Put(x, y, r < 0.62 ? Palette.Arcane : Palette.Blood, r < 0.62 ? 0.08 + lit : 0.2 + lit);
                }
            }
        }

        // The cross: four arms flaring out, and eight thin rays between them.
        for (var y = 0; y < SealHeight; y++)
        {
            for (var x = 0; x < SealWidth; x++)
            {
                var (dx, dy) = ((x + 0.5 - Cx) / Cx, (y + 0.5 - Cy) / Cy);
                var r = Math.Sqrt((dx * dx) + (dy * dy));
                var along = Math.Max(Math.Abs(dx), Math.Abs(dy));
                var across = Math.Min(Math.Abs(dx), Math.Abs(dy));
                var arm = r < 0.66 && across < 0.035 + (0.1 * along);
                var ray = r < 0.6 && r > 0.2 && Math.Abs(Math.Abs(dx) - Math.Abs(dy)) < 0.025;
                if (arm || ray)
                {
                    // The arms shaded as raised gold: lit on the top left, dark on the bottom right.
                    var side = Math.Abs(dx) > Math.Abs(dy) ? dy : dx;
                    c.Put(x, y, Palette.Gold, (arm ? 0.55 : 0.4) + (side < -0.01 ? 0.2 : side > 0.01 ? -0.18 : 0));
                }
            }
        }

        c.Ball(Cx, Cy, 6, 4, Palette.Gold, ambient: 0.4, bias: 0.2);
        c.Ball(Cx, Cy, 2.5, 1.7, Palette.Blood, ambient: 0.5, bias: 0.3);
        return c;
    }

    /// <summary>A length of crimson runner seen from above, gold borders down both edges and a gold diamond in its middle; lengths meet end to end.</summary>
    private static Canvas Runner()
    {
        var c = new Canvas(RunnerWidth, RunnerHeight);
        for (var y = 0; y < RunnerHeight; y++)
        {
            for (var x = 0; x < RunnerWidth; x++)
            {
                var border = x is 1 or RunnerWidth - 2;
                var edge = x is 0 or RunnerWidth - 1;
                var diamond = Math.Abs(x - (RunnerWidth / 2)) + Math.Abs(y - (RunnerHeight / 2)) is 5 or 6;
                c.Put(x, y, border || diamond ? Palette.Gold : Palette.Blood, border ? 0.5 : diamond ? 0.42 : edge ? 0.22 : 0.4 - (0.012 * x) + ((x + y) % 7 == 0 ? 0.05 : 0));
            }
        }

        return c;
    }

    /// <summary>A tall arched window of stained glass in a stone frame: blue and violet panes between dark leading, bright near the top.</summary>
    private static Canvas HallWindow()
    {
        var c = new Canvas(21, 35);
        for (var y = 0; y < 35; y++)
        {
            for (var x = 0; x < 21; x++)
            {
                var dx = Math.Abs(x + 0.5 - 10.5);
                var arch = y > 9 || dx * dx + ((10 - y) * (10 - y) * 1.1) < 110;
                if (!arch)
                {
                    continue;
                }

                var inner = dx < 7.5 && y > 2 && y < 33 && (y > 10 || dx * dx + ((10 - y) * (10 - y) * 1.1) < 64);
                if (!inner)
                {
                    c.Put(x, y, Palette.Stone, x < 10 ? 0.5 : 0.3);
                    continue;
                }

                var lead = x == 10 || y % 7 == 3 || (Math.Abs(x - 10) == 4 && y > 10);
                var violet = ((x / 4) + (y / 7)) % 3 == 0;
                c.Put(x, y, lead ? Palette.Night : violet ? Palette.Arcane : Palette.Frost, lead ? 0.15 : 0.75 - (0.012 * y) + (x < 10 ? 0.08 : 0));
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A stain of dried blood flat on the floor: a ragged pool, streaks trailing away from the fight, and scattered drops.</summary>
    private static Canvas Blood()
    {
        var c = new Canvas(17, 11);
        for (var y = 0; y < 11; y++)
        {
            for (var x = 0; x < 17; x++)
            {
                var (dx, dy) = ((x + 0.5 - 6.5) / 5.0, (y + 0.5 - 5.5) / 3.0);
                var ragged = ((x * 7) + (y * 5)) % 5 == 0 ? 0.25 : 0;
                if ((dx * dx) + (dy * dy) < 1 - ragged)
                {
                    c.Put(x, y, Palette.Blood, (dx * dx) + (dy * dy) < 0.35 ? 0.12 : 0.26);
                }
            }
        }

        foreach (var (x, y) in ((int, int)[])[(11, 4), (12, 4), (13, 3), (11, 7), (12, 8), (15, 2), (14, 9), (2, 9), (16, 5), (1, 2)])
        {
            c.Put(x, y, Palette.Blood, 0.25);
        }

        return c;
    }

    /// <summary>A square pillar of dark stone, seen standing: a moulded capital lit from the top left, a shaft with a lit left edge, a plinth at its foot.</summary>
    private static Canvas Pillar()
    {
        var c = new Canvas(17, 34);
        c.Fill((x, y) => x is >= 2 and <= 14 && y is >= 5 and <= 30, Palette.Stone, (x, y) => (x <= 3 ? 0.5 : 0.28) - (0.004 * y) - (x == 14 ? 0.1 : 0) - ((y % 8) == 0 ? 0.06 : 0));
        c.Fill((x, y) => y is >= 0 and <= 4, Palette.Stone, (x, y) => y == 0 ? 0.65 : y == 4 ? 0.3 : 0.45 - (0.01 * x));
        c.Fill((x, y) => y is >= 30 and <= 33, Palette.Stone, (x, y) => y == 30 ? 0.5 : 0.3 - (0.01 * x));
        c.Outline(Palette.Outline);
        return c;
    }
}
