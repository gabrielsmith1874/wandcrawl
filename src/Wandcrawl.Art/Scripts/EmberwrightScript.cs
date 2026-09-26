using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Wizard's look, the Emberwright: a tall bent hat with a gold band, a white beard under the brim, a deep indigo
/// robe and a staff crowned with a burning orb, held on the right.
/// </summary>
internal static class EmberwrightScript
{
    private const int Width = WizardScript.Width;
    private const int PivotX = WizardScript.PivotX;
    private const double Center = WizardScript.Center;

    public static Canvas Pose(WizardFacing facing, Gait gait)
    {
        var c = new Canvas(Width, WizardScript.Height);
        var (bob, stride, tip, glow) = (gait.Bob, gait.Stride, gait.Sway, gait.Glow);
        switch (facing)
        {
            case WizardFacing.Down:
                Front(c, bob, stride, tip, glow, back: false);
                break;
            case WizardFacing.Up:
                Front(c, bob, stride, tip, glow, back: true);
                break;
            default:
                Side(c, bob, stride, tip, glow, gait.Walking);
                break;
        }

        return c;
    }

    private static void Front(Canvas c, int bob, int stride, int tip, double glow, bool back)
    {
        Staff(c, 13, bob, stride);
        Feet(c, stride, side: false);
        c.Cone(Center + (stride * 0.3), 11 + bob, 20, 3.2, 5.4, Palette.Robe, ambient: 0.16);
        c.Ball(Center, 12.6 + bob, 4.2, 2.1, Palette.Robe, ambient: 0.2);
        if (back)
        {
            // A darker fold down the back of the robe.
            for (var y = 14 + bob; y <= 19; y++)
            {
                c.Set(PivotX, y, Palette.Robe[1]);
            }
        }

        // The far arm hangs in its sleeve; the near arm reaches out to the staff.
        c.Ball(4.4, 15.2 + bob, 1.7, 2.6, Palette.Robe, ambient: 0.14);
        c.Put(4, 17 + bob, Palette.Skin, 0.4);
        c.Ball(11.6, 14.4 + bob, 1.8, 2.0, Palette.Robe, ambient: 0.2);

        Sash(c, 5, 11, bob);

        if (back)
        {
            c.Ball(Center, 10.2 + bob, 2.6, 1.7, Palette.Bone, ambient: 0.25, bias: -0.15);
        }
        else
        {
            c.Ball(Center, 10.0 + bob, 2.5, 1.9, Palette.Skin, ambient: 0.1, bias: -0.22);
            Beard(c, Center, bob);
            c.Set(7, 10 + bob, Palette.Outline);
            c.Set(10, 10 + bob, Palette.Outline);
            c.Put(8, 13 + bob, Palette.Gold, 0.7);
            c.Put(9, 13 + bob, Palette.Gold, 0.5);
        }

        c.Ball(13.2, 15.3 + bob, 1.2, 1.2, Palette.Skin, ambient: 0.3);
        Hat(c, Center, 0, bob, tip, lean: -1.6);
        StaffHead(c, 13.5, 8.5 + bob, glow);
    }

    private static void Side(Canvas c, int bob, int stride, int tip, double glow, bool walking)
    {
        Staff(c, 13, bob, stride);
        Feet(c, stride, side: true, walking);
        c.Cone(Center - 0.5, 11 + bob, 20, 2.6, 4.6, Palette.Robe, ambient: 0.16);
        c.Ball(Center - 0.5, 12.8 + bob, 3.2, 2.2, Palette.Robe, ambient: 0.2);
        c.Ball(Center + 1, 10.0 + bob, 2.2, 1.9, Palette.Skin, ambient: 0.12, bias: -0.18);
        c.Put(11, 10 + bob, Palette.Skin, 0.8);
        c.Set(10, 10 + bob, Palette.Outline);
        Beard(c, Center + 1.6, bob, side: true);

        // The arm reaches forward along the body to the staff.
        c.Ball(10.8, 14.6 + bob, 2.4, 1.6, Palette.Robe, ambient: 0.22);
        Sash(c, 5, 10, bob);

        c.Ball(13.2, 15.3 + bob, 1.2, 1.2, Palette.Skin, ambient: 0.3);
        Hat(c, Center + 0.6, -0.4, bob, tip, lean: -3.2);
        StaffHead(c, 13.5, 8.5 + bob, glow);
    }

    // A dark sash at the waist and a gold trim along the hem.
    private static void Sash(Canvas c, int left, int right, int bob)
    {
        for (var x = 0; x < Width; x++)
        {
            if (x >= left && x <= right && c.Filled(x, 16 + bob))
            {
                c.Put(x, 16 + bob, Palette.Robe, 0.08);
            }

            if (c.Filled(x, 20) && x != 13)
            {
                c.Put(x, 20, Palette.Gold, x < PivotX ? 0.42 : 0.26);
            }
        }
    }

    private static void Beard(Canvas c, double cx, int bob, bool side = false)
    {
        (double X, double Y)[] shape = side
            ? [(cx - 1.4, 11.0 + bob), (cx + 2.4, 11.0 + bob), (cx + 1.8, 14.2 + bob), (cx + 0.2, 15.6 + bob)]
            : [(cx - 2.4, 11.0 + bob), (cx + 2.4, 11.0 + bob), (cx + 1.2, 14.4 + bob), (cx, 15.8 + bob), (cx - 1.2, 14.4 + bob)];
        c.Polygon(shape, Palette.Bone, (x, y) =>
        {
            var nx = (x + 0.5 - cx) / 3.0;
            var ny = (y + 0.5 - (12.2 + bob)) / 3.4;
            return 0.3 + (0.7 * Canvas.Lambert(nx, ny, Math.Sqrt(Math.Max(0.05, 1 - (nx * nx) - (ny * ny)))));
        });
    }

    /// <summary>The hat: a wide brim, then a cone whose tip bends by <paramref name="lean"/> pixels, with a gold band.</summary>
    private static void Hat(Canvas c, double cx, double brimShift, int bob, int tip, double lean)
    {
        c.Ball(cx + brimShift, 8.3 + bob, 5.3, 1.4, Palette.Hat, ambient: 0.14, bias: 0.08);
        const double Base = 8.0;
        const double Top = 0.6;
        var tipX = cx + lean + tip;
        c.Fill(
            (x, y) =>
            {
                var py = y + 0.5 - bob;
                if (py < Top || py > Base)
                {
                    return false;
                }

                var t = (py - Top) / (Base - Top);
                var bend = t * t;
                var center = tipX + ((cx - tipX) * Math.Sqrt(t));
                var half = 0.5 + (3.3 * bend) + (0.4 * t);
                return Math.Abs(x + 0.5 - center) <= half;
            },
            Palette.Hat,
            (x, y) =>
            {
                var t = (y + 0.5 - bob - Top) / (Base - Top);
                var center = tipX + ((cx - tipX) * Math.Sqrt(t));
                var half = 0.6 + (3.3 * t * t) + (0.4 * t);
                var nx = Math.Clamp((x + 0.5 - center) / half, -1, 1);
                return 0.2 + (0.85 * Canvas.Lambert(nx, -0.35, Math.Sqrt(1 - (nx * nx))));
            });

        for (var x = 0; x < Width; x++)
        {
            if (c.Filled(x, 7 + bob) && Math.Abs(x + 0.5 - cx) < 4.2)
            {
                c.Put(x, 7 + bob, Palette.Gold, 0.35 + (0.1 * (cx - x)));
            }
        }

        c.Put((int)(cx + 1), 4 + bob, Palette.Gold, 0.9);
    }

    private static void Staff(Canvas c, int x, int bob, int stride)
    {
        var top = 9 + bob;
        for (var y = top; y <= 21; y++)
        {
            var sx = x + (y > 17 ? stride : 0);
            c.Put(sx, y, Palette.Wood, 0.75 - (0.4 * (y - top) / (21.0 - top)));
        }
    }

    private static void StaffHead(Canvas c, double x, double y, double glow)
    {
        c.Put((int)x - 1, (int)y - 1, Palette.Wood, 0.6);
        c.Put((int)x + 1, (int)y - 1, Palette.Wood, 0.4);
        WizardScript.Glow(c, x, y + 0.2, 1.5, Palette.Fire, glow);
        c.Set((int)x - 1, (int)y, Palette.Fire[Palette.Fire.Count - 1]);
    }

    private static void Feet(Canvas c, int stride, bool side, bool walking = false)
    {
        var shoe = Palette.Night;
        if (side)
        {
            // Profile: the front foot reaches forward, the back foot trails.
            var (front, rear) = !walking ? (10, 7) : stride > 0 ? (12, 5) : stride < 0 ? (10, 6) : (9, 8);
            c.Put(front, 21, shoe, 0.6);
            c.Put(front + 1, 21, shoe, 0.4);
            c.Put(rear, 21, shoe, 0.3);
            return;
        }

        var left = stride < 0 ? 0 : 1;
        var right = stride > 0 ? 0 : 1;
        if (left > 0)
        {
            c.Put(6, 21, shoe, 0.55);
            c.Put(7, 21, shoe, 0.35);
        }

        if (right > 0)
        {
            c.Put(9, 21, shoe, 0.5);
            c.Put(10, 21, shoe, 0.3);
        }
    }
}
