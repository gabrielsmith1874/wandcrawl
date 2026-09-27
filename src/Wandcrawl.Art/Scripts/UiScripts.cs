using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The interface: beveled night-dark panels with gold rivets (plain and gold-rimmed), the sunken
/// well of a bar, the pointer, the minimap's marks (the exit stairs, a Spell on a Pedestal, a
/// guarded Room's skull, the Shop's coin and the Wizard) and the Wand Editing Screen's carved staff with its gold
/// settings, Sockets, gems, chains and drop well. Frames are drawn so their middles repeat
/// seamlessly (<see cref="UiArt.Frame"/>).
/// </summary>
internal static class UiScripts
{
    public static IEnumerable<Sprite> Draw()
    {
        yield return new Sprite(SpriteNames.Panel, Panel(Palette.Panel, Palette.Gold), 0, 0);
        yield return new Sprite(SpriteNames.PanelGold, Panel(Palette.Panel, Palette.Gold, goldRim: true), 0, 0);
        yield return new Sprite(SpriteNames.BarWell, Well(), 0, 0);
        yield return new Sprite(SpriteNames.Cursor, Cursor(), 0, 0);
        yield return new Sprite(SpriteNames.MapStairs, Mark(["hhh..", "LLhhh", "MLLLh", "MMMLL"], Palette.Frost), 3, 3);
        yield return new Sprite(SpriteNames.MapSpell, Mark([".h.", "hLh", ".M."], Palette.Arcane), 2, 2);
        yield return new Sprite(SpriteNames.MapFoe, Mark([".hhh.", "hMhMh", ".hhh.", ".L.L."], Palette.Blood), 3, 3);
        yield return new Sprite(SpriteNames.MapShop, Mark([".hhL.", "hLMLM", "hLMLM", ".LMM."], Palette.Gold), 3, 3);
        yield return new Sprite(SpriteNames.ManaGem, ManaGem(), 3, 3);
        yield return new Sprite(SpriteNames.MapWizard, Mark(["..h..", ".hLh.", "hLMLh", ".hLh.", "..h.."], Palette.Bone), 3, 3);
        yield return new Sprite(SpriteNames.Staff, Staff(), 0, 0);
        yield return new Sprite(SpriteNames.StaffPommel, Pommel(), 11, 7);
        yield return new Sprite(SpriteNames.StaffHead, StaffHead(), 0, 14);
        yield return new Sprite(SpriteNames.GemSetting, Setting(), 3, 3);
        yield return new Sprite(SpriteNames.SocketRing, SocketRing(), 2, 2);
        yield return new Sprite(SpriteNames.ProjectileGem, CutGem(), 0, 0);
        yield return new Sprite(SpriteNames.ModifierGem, Cabochon(Palette.Frost), 0, 0);
        yield return new Sprite(SpriteNames.PayloadGem, Cabochon(Palette.Blood), 0, 0);
        yield return new Sprite(SpriteNames.Chain, Links([".h.", "h.L", "h.L", ".L.", ".M.", ".M."]), 0, 0);
        yield return new Sprite(SpriteNames.ChainAcross, Links([".hh...", "h..LMM", ".LL..."]), 0, 0);
        yield return new Sprite(SpriteNames.DropWell, DropWell(), 0, 0);
    }

    /// <summary>A length of the staff that repeats: a round wooden rod lit from above, with a grain running along it.</summary>
    private static Canvas Staff()
    {
        var c = new Canvas(8, 10);
        for (var y = 0; y < c.Height; y++)
        {
            for (var x = 0; x < c.Width; x++)
            {
                if (y == 0 || y == c.Height - 1)
                {
                    c.Set(x, y, Palette.Outline);
                    continue;
                }

                var grain = (x + (y * 3)) % 8 == 0 ? 0.16 : 0;
                c.Put(x, y, Palette.Wood, 0.82 - (0.09 * y) - grain);
            }
        }

        return c;
    }

    /// <summary>The staff's end: a rounded wooden cap under a gold ferrule, pivoted where it meets the rod.</summary>
    private static Canvas Pommel()
    {
        var c = new Canvas(13, 15);
        c.Ball(5.5, 7.5, 5, 6, Palette.Wood, ambient: 0.2);
        for (var y = 2; y < 13; y++)
        {
            for (var x = 8; x < 12; x++)
            {
                c.Put(x, y, Palette.Gold, 0.85 - (0.06 * y) - (x == 11 ? 0.2 : 0));
            }
        }

        c.Put(3, 4, Palette.Gold, 0.9);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>The staff's head: a gold collar, the rod flaring into two claws that hold a burning arcane orb.</summary>
    private static Canvas StaffHead()
    {
        const double Ox = 21.5;
        const double Oy = 14.5;
        var c = new Canvas(32, 29);
        for (var y = 0; y < c.Height; y++)
        {
            for (var x = 0; x < 12; x++)
            {
                var half = 4 + (x * x / 16.0);
                if (Math.Abs(y + 0.5 - Oy) <= half && x < 4)
                {
                    c.Put(x, y, Palette.Gold, 0.9 - (0.04 * y));
                }
                else if (Math.Abs(y + 0.5 - Oy) <= half * 0.7)
                {
                    c.Put(x, y, Palette.Wood, 0.8 - (0.035 * y));
                }
            }
        }

        // The claws: gold arcs round the orb, open to the right.
        for (var y = 0; y < c.Height; y++)
        {
            for (var x = 8; x < c.Width; x++)
            {
                var (dx, dy) = (x + 0.5 - Ox, y + 0.5 - Oy);
                var r = Math.Sqrt((dx * dx) + (dy * dy));
                if (r is > 9 and <= 11.5 && dx < 4)
                {
                    c.Put(x, y, Palette.Gold, 0.75 - (0.025 * (dx + dy)));
                }
            }
        }

        c.Ball(Ox, Oy, 8, 8, Palette.Arcane, ambient: 0.45, bias: 0.15);
        c.Put(18, 11, Palette.Arcane, 1);
        c.Put(19, 11, Palette.Arcane, 1);
        c.Put(18, 12, Palette.Arcane, 1);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A place's setting: an octagonal gold bezel with a claw at each corner round a dark hollow sunk into the staff.</summary>
    private static Canvas Setting()
    {
        const int Size = 28;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (Cut(x - 3, y - 3, Size - 6, 3))
                {
                    Hollow(c, x, y, Size / 2.0);
                }
                else if (Cut(x, y, Size, 6))
                {
                    c.Put(x, y, Palette.Gold, 0.8 - (0.018 * (x + y)) + (x < 3 || y < 3 ? 0.1 : 0));
                }
            }
        }

        foreach (var (x, y) in ((int, int)[])[(3, 3), (Size - 5, 3), (3, Size - 5), (Size - 5, Size - 5)])
        {
            c.Put(x, y, Palette.Gold, 1);
            c.Put(x + 1, y, Palette.Gold, 0.8);
            c.Put(x, y + 1, Palette.Gold, 0.8);
            c.Put(x + 1, y + 1, Palette.Gold, 0.6);
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A Socket: a round gold bezel round a dark hollow.</summary>
    private static Canvas SocketRing()
    {
        const int Size = 20;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var (dx, dy) = (x + 0.5 - (Size / 2.0), y + 0.5 - (Size / 2.0));
                var r = Math.Sqrt((dx * dx) + (dy * dy));
                if (r <= 7)
                {
                    Hollow(c, x, y, Size / 2.0);
                }
                else if (r <= 9.6)
                {
                    c.Put(x, y, Palette.Gold, 0.6 - (0.3 * (dx + dy) / r) - (r < 8.2 ? 0.15 : 0));
                }
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A Projectile's gem: an octagon cut in dark wine red, its crown facets lit from the top left, its table kept dark for the icon.</summary>
    private static Canvas CutGem()
    {
        const int Size = 20;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (!Cut(x, y, Size, 4))
                {
                    continue;
                }

                var (dx, dy) = (x + 0.5 - (Size / 2.0), y + 0.5 - (Size / 2.0));
                var facet = dx + dy < 0 ? (Math.Abs(dx) > Math.Abs(dy) ? 0.62 : 0.52) : (Math.Abs(dx) > Math.Abs(dy) ? 0.28 : 0.2);
                c.Put(x, y, Palette.Blood, Cut(x - 4, y - 4, Size - 8, 3) ? 0.2 - (0.006 * (x + y)) : facet);
            }
        }

        return c;
    }

    /// <summary>A round cabochon of <paramref name="ramp"/>, dark so an icon reads over it, with a glint at the top left.</summary>
    private static Canvas Cabochon(Ramp ramp)
    {
        var c = new Canvas(14, 14);
        c.Ball(7, 7, 7, 7, ramp, ambient: 0.05, bias: -0.3);
        c.Put(3, 3, ramp, 0.9);
        c.Put(4, 3, ramp, 0.7);
        return c;
    }

    /// <summary>Chain links stamped from <paramref name="rows"/> in gold (h lightest).</summary>
    private static Canvas Links(string[] rows)
    {
        var c = new Canvas(rows[0].Length, rows.Length);
        c.Stamp(0, 0, rows, ch => ch switch
        {
            'h' => Palette.Gold[4],
            'L' => Palette.Gold[3],
            'M' => Palette.Gold[2],
            _ => null,
        });
        return c;
    }

    /// <summary>The drop well: a round void ringed with eight red runes, brighter on the lit side.</summary>
    private static Canvas DropWell()
    {
        const int Size = 22;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var (dx, dy) = (x + 0.5 - (Size / 2.0), y + 0.5 - (Size / 2.0));
                var r = Math.Sqrt((dx * dx) + (dy * dy));
                if (r > 10.6)
                {
                    continue;
                }

                // Eight notches, on the axes and the diagonals, split the ring into runes.
                var notch = Math.Abs(dx) < 1 || Math.Abs(dy) < 1 || Math.Abs(Math.Abs(dx) - Math.Abs(dy)) < 1.2;
                if (r > 7.4 && !notch)
                {
                    c.Put(x, y, Palette.Blood, 0.75 - (0.25 * (dx + dy) / r));
                }
                else
                {
                    c.Put(x, y, Palette.Night, Math.Max(0, (r - 3) / 12));
                }
            }
        }

        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A pixel of a dark hollow centered at <paramref name="center"/>, shadowed along its top left rim and lit on its bottom right.</summary>
    private static void Hollow(Canvas c, int x, int y, double center) =>
        c.Put(x, y, Palette.Panel, 0.12 + (0.03 * (x + y + 1 - (2 * center))));

    /// <summary>Whether (x, y) lies in a square of <paramref name="size"/> with its corners cut <paramref name="cut"/> deep.</summary>
    private static bool Cut(int x, int y, int size, int cut) =>
        x >= 0 && y >= 0 && x < size && y < size
        && x + y >= cut && (size - 1 - x) + y >= cut && x + (size - 1 - y) >= cut && (size - 1 - x) + (size - 1 - y) >= cut;

    /// <summary>A cut blue gem, lit from the top left, a glint on its crown.</summary>
    private static Canvas ManaGem()
    {
        var c = new Canvas(7, 7);
        c.Fill((x, y) => Math.Abs(x - 3) + Math.Abs(y - 3) <= 3, Palette.Frost, (x, y) => 0.85 - (0.09 * (x + y - 3)));
        c.Put(2, 2, Palette.Frost, 1);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A minimap mark stamped from <paramref name="rows"/> in the top three colors of <paramref name="ramp"/> (h lightest), outlined.</summary>
    private static Canvas Mark(string[] rows, Ramp ramp)
    {
        var c = new Canvas(rows[0].Length + 2, rows.Length + 2);
        c.Stamp(1, 1, rows, ch => ch switch
        {
            'h' => ramp[ramp.Count - 1],
            'L' => ramp[ramp.Count - 2],
            _ => ramp[ramp.Count - 3],
        });
        c.Outline(Palette.Outline);
        return c;
    }

    // A tileable 4x4 grain: which pixels of a surface take the next ramp color.
    private static bool Grain(int x, int y) => Bayer.Threshold(x, y) == 3;

    private static Canvas Panel(Ramp fill, Ramp gold, bool goldRim = false)
    {
        const int Size = 16;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var edge = Math.Min(Math.Min(x, y), Math.Min(Size - 1 - x, Size - 1 - y));
                Rgba32 color = edge switch
                {
                    0 => Palette.Outline,
                    1 when goldRim => x == 1 || y == 1 ? gold[3] : gold[1],
                    1 => x == 1 || y == 1 ? fill[5] : fill[3],
                    2 => x == 2 || y == 2 ? fill[1] : fill[3],
                    _ => Grain(x, y) ? fill[3] : fill[2],
                };
                c.Set(x, y, color);
            }
        }

        // Gold rivets in the corners.
        foreach (var (x, y) in ((int, int)[])[(2, 2), (Size - 3, 2), (2, Size - 3), (Size - 3, Size - 3)])
        {
            c.Set(x, y, gold[goldRim ? 4 : 2]);
        }

        return c;
    }

    private static Canvas Well()
    {
        const int Size = 6;
        var c = new Canvas(Size, Size);
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var edge = Math.Min(Math.Min(x, y), Math.Min(Size - 1 - x, Size - 1 - y));
                c.Set(x, y, edge == 0 ? Palette.Outline : y == Size - 2 || x == Size - 2 ? Palette.Panel[3] : Palette.Panel[0]);
            }
        }

        return c;
    }

    private static Canvas Cursor()
    {
        var c = new Canvas(9, 12);
        string[] rows =
        [
            "h......",
            "hh.....",
            "hLh....",
            "hLLh...",
            "hLLLh..",
            "hLLLMh.",
            "hLLMMMh",
            "hLMhhhh",
            "hMh....",
            "hh.....",
        ];
        c.Stamp(1, 1, rows, ch => ch switch
        {
            'h' => Palette.Bone[4],
            'L' => Palette.Bone[3],
            _ => Palette.Bone[2],
        });
        c.Outline(Palette.Outline);
        return c;
    }
}
