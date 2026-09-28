using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Wizard's look, the Dreadlord: the dungeon's old master, beaten by a Hero. A closed helm of black iron trimmed in
/// gold, red eyes burning in its visor, two great bronze horns curving out and up from it; black armored robes belted
/// and hemmed in gold under spiked pauldrons; a crimson cloak behind, hemmed in gold; gauntleted hands, empty: the Wand
/// floats by itself (<see cref="WandScripts"/>). Also the Dreadlord fallen, struck down on its back.
/// </summary>
internal static class DreadlordScript
{
    private const int Width = WizardScript.Width;
    private const int PivotX = WizardScript.PivotX;
    private const double Center = WizardScript.Center;

    public static Canvas Pose(WizardFacing facing, Gait gait)
    {
        var c = new Canvas(Width, WizardScript.Height);
        var (bob, stride, sway) = (gait.Bob, gait.Stride, gait.Sway);
        switch (facing)
        {
            case WizardFacing.Down:
                Front(c, bob, stride, sway, back: false);
                break;
            case WizardFacing.Up:
                Front(c, bob, stride, sway, back: true);
                break;
            default:
                Side(c, bob, stride, gait.Walking);
                break;
        }

        return c;
    }

    /// <summary>
    /// The Dreadlord struck down, lying on its back along the ground: its horned helm to the left, face up, one horn
    /// foreshortened; its black-robed body; its crimson cloak spilling out below and to the right with a ragged, notched
    /// hem; one arm flung up and out, the other along its side; its boots splayed. <paramref name="waking"/> relights its
    /// eyes; otherwise they are out.
    /// </summary>
    public static Canvas Fallen(bool waking)
    {
        var c = new Canvas(29, 17);

        // The cloak spills below and right of the body only, its hem notched.
        (double X, double Y)[] cloak = [(10, 9), (22, 8), (27, 10), (25, 12), (27, 14), (22, 13), (20, 16), (16, 14), (13, 16), (10, 13)];
        c.Polygon(cloak, Palette.Blood, (x, y) => 0.3 - (0.008 * x) + ((x + y) % 4 == 0 ? 0.05 : 0));

        // The body, the arms as two-pixel sleeves, the gauntlets at their ends.
        c.Ball(16, 8.5, 6.5, 2.6, Palette.Night, ambient: 0.1, bias: 0.22);
        c.Line(11, 7, 8, 3, Palette.Night[2]);
        c.Line(12, 7, 9, 3, Palette.Night[1]);
        c.Ball(8, 2, 1.3, 1.1, Palette.Stone, ambient: 0.2, bias: 0.05);
        c.Line(13, 11, 19, 12, Palette.Night[1]);
        c.Ball(20, 12, 1.2, 1.0, Palette.Stone, ambient: 0.1, bias: -0.05);

        // Boots splayed in a V at the foot.
        foreach (var (x, y) in ((int, int)[])[(23, 6), (23, 10)])
        {
            c.Put(x, y, Palette.Stone, 0.35);
            c.Put(x + 1, y, Palette.Stone, 0.25);
            c.Put(x, y + 1, Palette.Stone, 0.25);
            c.Put(x + 1, y + (y < 8 ? -1 : 1), Palette.Stone, 0.2);
        }

        // The helm face up: the visor slit across it, the eyes in it; one horn full, one foreshortened.
        c.Ball(7, 8.5, 3.0, 2.8, Palette.Night, ambient: 0.2, bias: 0.25);
        for (var y = 7; y <= 10; y++)
        {
            c.Set(7, y, Palette.Outline);
        }

        c.Set(7, 7, waking ? Palette.Fire[5] : Palette.Outline);
        c.Set(7, 10, waking ? Palette.Fire[5] : Palette.Outline);
        Horn(c, 6, 6, -1, -1);
        c.Put(5, 11, Palette.Gold, 0.35);
        c.Put(4, 12, Palette.Gold, 0.5);
        return c;
    }

    /// <summary>The Dreadlord on one knee, pushing up from the floor: the body low, a gauntlet flat on the ground, the head bowed.</summary>
    public static Canvas Kneeling()
    {
        var c = new Canvas(Width, WizardScript.Height);
        Front(c, 4, 0, 0, back: false);
        c.Ball(3.5, 20.5, 1.4, 1.0, Palette.Stone, ambient: 0.2, bias: 0.05);
        return c;
    }

    private static void Front(Canvas c, int bob, int stride, int sway, bool back)
    {
        // The cloak behind: its sides show past the body from the front, and it covers the back.
        if (!back)
        {
            c.Cone(Center, 11 + bob, 20, 4.2, 7.2, Palette.Blood, ambient: 0.12, bias: -0.08);
        }

        Feet(c, stride, side: false);

        // Black armored robes, belted in gold, and spiked pauldrons edged in gold.
        c.Cone(Center + (stride * 0.3), 11 + bob, 20, 3.0, 5.2, Palette.Night, ambient: 0.1, bias: 0.2);
        for (var x = 4; x <= 13; x++)
        {
            if (c.Filled(x, 15 + bob))
            {
                c.Put(x, 15 + bob, Palette.Gold, x < PivotX ? 0.5 : 0.35);
            }
        }

        if (!back)
        {
            for (var y = 16 + bob; y <= 19; y++)
            {
                c.Put(PivotX, y, Palette.Gold, 0.4);
            }
        }

        // Arms in armored sleeves, the gauntlets showing.
        c.Ball(4.0, 15.0 + bob, 1.7, 2.8, Palette.Night, ambient: 0.1, bias: 0.2);
        c.Ball(4.0, 17.5 + bob + sway, 1.2, 1.1, Palette.Stone, ambient: 0.2, bias: 0.05);
        c.Ball(13.0, 15.0 + bob, 1.7, 2.8, Palette.Night, ambient: 0.12, bias: 0.18);
        c.Ball(13.0, 17.5 + bob + sway, 1.2, 1.1, Palette.Stone, ambient: 0.2, bias: 0);

        if (back)
        {
            // The cloak over the back, hemmed in gold, swinging against the step.
            c.Cone(Center - (stride * 0.4), 10 + bob, 20, 3.6, 6.2, Palette.Blood, ambient: 0.15, bias: 0.05);
            for (var x = 0; x < Width; x++)
            {
                if (c.Filled(x, 20))
                {
                    c.Put(x, 20, Palette.Gold, x < PivotX ? 0.5 : 0.35);
                }
            }
        }
        else
        {
            Hem(c);
        }

        foreach (var side in (int[])[-1, 1])
        {
            var x = Center + (side * 4.4);
            c.Ball(x, 11.4 + bob, 2.2, 1.6, Palette.Night, ambient: 0.15, bias: 0.25);
            c.Put((int)x, 10 + bob, Palette.Gold, side < 0 ? 0.6 : 0.4);
            c.Put((int)x + side, 9 + bob, Palette.Night, 0.45);
        }

        Helm(c, Center, bob, visor: !back);
    }

    private static void Side(Canvas c, int bob, int stride, bool walking)
    {
        // The cloak streams behind, its hem lifting with the stride.
        var lift = walking && stride == 0 ? 1 : 0;
        c.Cone(5.5, 11 + bob, 20 - lift, 1.8, 3.4 + lift, Palette.Blood, ambient: 0.15, bias: 0.05);
        Feet(c, stride, side: true, walking);
        c.Cone(Center - 0.5, 11 + bob, 20, 2.6, 4.6, Palette.Night, ambient: 0.1, bias: 0.2);
        for (var x = 5; x <= 12; x++)
        {
            if (c.Filled(x, 15 + bob))
            {
                c.Put(x, 15 + bob, Palette.Gold, 0.45);
            }
        }

        // The arm along the body, the gauntlet at the hip, a pauldron over the shoulder.
        c.Ball(9.8, 15.0 + bob, 1.6, 2.6, Palette.Night, ambient: 0.14, bias: 0.2);
        c.Ball(10.2, 17.6 + bob, 1.2, 1.1, Palette.Stone, ambient: 0.2, bias: 0.05);
        c.Ball(9.5, 11.4 + bob, 2.2, 1.6, Palette.Night, ambient: 0.15, bias: 0.25);
        c.Put(9, 10 + bob, Palette.Gold, 0.55);
        Hem(c);
        Helm(c, Center + 0.8, bob, visor: true, side: true);
    }

    // A gold hem along the robe.
    private static void Hem(Canvas c)
    {
        for (var x = 0; x < Width; x++)
        {
            if (c.Filled(x, 20) && c.Get(x, 20) != Palette.Blood[0])
            {
                c.Put(x, 20, Palette.Gold, x < PivotX ? 0.5 : 0.35);
            }
        }
    }

    /// <summary>
    /// A closed helm of black iron, a gold band across its brow, its visor a dark slit with the eyes burning red in it,
    /// and a great bronze horn curving out and up from each side. <paramref name="side"/>: in profile, one horn in front.
    /// </summary>
    private static void Helm(Canvas c, double cx, int bob, bool visor, bool side = false)
    {
        c.Ball(cx, 8.8 + bob, 3.2, 3.2, Palette.Night, ambient: 0.2, bias: 0.25);
        for (var x = (int)(cx - 3); x <= (int)(cx + 2); x++)
        {
            c.Put(x, 7 + bob, Palette.Gold, x < cx ? 0.6 : 0.4);
        }

        if (visor)
        {
            var (from, to) = side ? ((int)cx, (int)cx + 3) : ((int)cx - 2, (int)cx + 1);
            for (var x = from; x <= to; x++)
            {
                c.Set(x, 9 + bob, Palette.Outline);
            }

            // Red eyes, their glow bleeding into the row below.
            foreach (var x in side ? (int[])[(int)cx + 2] : [(int)cx - 2, (int)cx + 1])
            {
                c.Set(x, 9 + bob, Palette.Fire[2]);
                c.Set(x, 10 + bob, Palette.Blood[3]);
            }
        }

        if (side)
        {
            Horn(c, (int)cx - 2, 7 + bob, -1, -1);
            Horn(c, (int)cx + 1, 7 + bob, 1, -1);
            return;
        }

        Horn(c, (int)(cx - 3), 7 + bob, -1, -1);
        Horn(c, (int)(cx + 2), 7 + bob, 1, -1);
    }

    /// <summary>
    /// A bronze horn from (x, y), thick at its root, sweeping out along <paramref name="dx"/>, then curving up along
    /// <paramref name="dy"/> to a tip that turns back in, dark at the root and bright gold at the tip.
    /// </summary>
    private static void Horn(Canvas c, int x, int y, int dx, int dy)
    {
        (int X, int Y, bool Thick)[] steps = [(0, 0, true), (dx, 0, true), (2 * dx, dy, true), (3 * dx, 2 * dy, true), (3 * dx, 3 * dy, false), (3 * dx, 4 * dy, false), (2 * dx, 5 * dy, false)];
        for (var i = 0; i < steps.Length; i++)
        {
            var (sx, sy, thick) = steps[i];
            c.Put(x + sx, y + sy, Palette.Gold, 0.3 + (0.09 * i));
            if (thick)
            {
                c.Put(x + sx, y + sy + dy, Palette.Gold, 0.2 + (0.09 * i));
            }
        }
    }

    private static void Feet(Canvas c, int stride, bool side, bool walking = false)
    {
        var shoe = Palette.Stone;
        if (side)
        {
            var (front, rear) = !walking ? (10, 7) : stride > 0 ? (12, 5) : stride < 0 ? (10, 6) : (9, 8);
            c.Put(front, 21, shoe, 0.3);
            c.Put(front + 1, 21, shoe, 0.2);
            c.Put(rear, 21, shoe, 0.15);
            return;
        }

        if (stride >= 0)
        {
            c.Put(6, 21, shoe, 0.3);
            c.Put(7, 21, shoe, 0.2);
        }

        if (stride <= 0)
        {
            c.Put(9, 21, shoe, 0.25);
            c.Put(10, 21, shoe, 0.15);
        }
    }
}
