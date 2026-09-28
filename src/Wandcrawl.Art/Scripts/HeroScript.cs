using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Hero who beat the Wizard and took its hoard and power: a knight in dark gunmetal plate, a closed great helm with
/// a cross of dark slits for a visor, gold trim at the belt and the brow, a crimson cape hemmed in gold, a long sword
/// with a gold guard in the right hand. Seen from the front, behind and the side (left mirrors it), standing and through
/// a four-frame walk, and from behind with the sword raised for the blow and swung down through it. The Wizard's frame
/// size and pivot, so the two read at one scale. The walk (<see cref="Gait"/>): frames 0 and 2 plant a foot with the
/// legs apart, 1 and 3 pass with the body a pixel higher; the arms swing against the legs, and the cape trails.
/// </summary>
internal static class HeroScript
{
    private const int Width = WizardScript.Width;
    private const int PivotX = WizardScript.PivotX;
    private const double Center = WizardScript.Center;

    /// <summary>Rows the blow's frame reaches above the others, for the smear through the Wizard.</summary>
    private const int SwingReach = 8;

    public static IEnumerable<Sprite> Draw()
    {
        foreach (var facing in Enum.GetValues<WizardFacing>())
        {
            for (var f = 0; f < SpriteNames.HeroFrames; f++)
            {
                var gait = f == 0 ? new Gait(false, 0) : new Gait(true, f - 1);
                yield return Finished(SpriteNames.Hero(facing, f), Pose(facing, gait));
            }
        }

        yield return Finished(SpriteNames.HeroStrike, Strike());
        var swing = Swing();
        swing.Rim(0.35);
        swing.Outline(Palette.Outline);
        yield return new Sprite(SpriteNames.HeroSwing, swing, WizardScript.PivotX, WizardScript.PivotY + SwingReach);
    }

    private static Sprite Finished(string name, Canvas c)
    {
        c.Rim(0.35);
        c.Outline(Palette.Outline);
        return new Sprite(name, c, WizardScript.PivotX, WizardScript.PivotY);
    }

    private static Canvas Pose(WizardFacing facing, Gait gait, bool sword = true)
    {
        var c = new Canvas(Width, WizardScript.Height);
        if (facing == WizardFacing.Side)
        {
            Side(c, gait);
        }
        else
        {
            Front(c, gait, back: facing == WizardFacing.Up, sword);
        }

        return c;
    }

    private static void Front(Canvas c, Gait gait, bool back, bool sword)
    {
        var (bob, stride) = (gait.Bob, gait.Stride);

        // From the front the cape's edges show past the body; from behind it hangs over the back (drawn last).
        if (!back)
        {
            c.Cone(Center, 11 + bob, 19, 5.0, 6.6, Palette.Blood, ambient: 0.1, bias: -0.1);
        }

        // Greaves and sabatons: the leading leg planted and long, the other lifted mid-step; both planted when passing.
        foreach (var (x, lead) in ((double, int)[])[(6.5, 1), (10.5, -1)])
        {
            var lifted = stride == -lead ? 2 : 0;
            c.Cone(x, 17 + bob, 21 - lifted, 1.2, 1.5, Palette.Stone, ambient: 0.15, bias: lifted > 0 ? -0.08 : 0);
            c.Put((int)x, 21 - lifted, Palette.Night, 0.35);
        }

        // Plate: a breastplate, a skirt of lames, a gold belt, pauldrons.
        c.Cone(Center, 10 + bob, 18 + bob, 3.4, 4.4, Palette.Stone, ambient: 0.1, bias: -0.1);
        for (var x = 5; x <= 12; x++)
        {
            c.Put(x, 15 + bob, Palette.Gold, x < 8 ? 0.6 : 0.4);
            c.Put(x, 17 + bob, Palette.Stone, 0.15);
        }

        if (!back)
        {
            // A ridge down the breastplate, catching the light.
            for (var y = 11; y <= 14; y++)
            {
                c.Put(8, y + bob, Palette.Stone, 0.7);
            }
        }

        c.Ball(4.4, 11.6 + bob, 2.1, 1.7, Palette.Stone, ambient: 0.2, bias: 0.12);
        c.Ball(12.6, 11.6 + bob, 2.1, 1.7, Palette.Stone, ambient: 0.15, bias: 0.05);

        // The arms swing against the legs; the sword hangs point down from the right hand.
        var swing = stride;
        var (swordX, freeX) = back ? (13, 4) : (4, 13);
        var (swordY, freeY) = (bob - swing, bob + swing);
        c.Ball(swordX, 14.5 + swordY, 1.4, 2.4, Palette.Stone, ambient: 0.15, bias: 0.05);
        c.Ball(freeX, 14.5 + freeY, 1.4, 2.4, Palette.Stone, ambient: 0.15, bias: 0);
        if (sword)
        {
            for (var y = 17; y <= 22; y++)
            {
                c.Put(swordX, y + swordY, Palette.Stone, 0.95 - (0.06 * (y - 17)));
            }

            c.Put(swordX - 1, 16 + swordY, Palette.Gold, 0.7);
            c.Put(swordX, 16 + swordY, Palette.Gold, 0.9);
            c.Put(swordX + 1, 16 + swordY, Palette.Gold, 0.6);
        }

        if (back)
        {
            c.Cone(Center + (stride * 0.6), 10 + bob, 19, 3.2, 5.0, Palette.Blood, ambient: 0.08, bias: -0.12);
            for (var y = 12 + bob; y <= 18; y++)
            {
                c.Put(PivotX + 1 + stride, y, Palette.Blood, 0.55);
            }
            for (var x = 0; x < Width; x++)
            {
                if (c.Filled(x, 19) && c.Filled(x, 18))
                {
                    c.Put(x, 19, Palette.Gold, x < 8 ? 0.5 : 0.35);
                }
            }
        }

        Helm(c, Center, bob, side: false, back);
    }

    private static void Side(Canvas c, Gait gait)
    {
        var bob = gait.Bob;

        // The cape streams behind, its hem flicking up as the body rises.
        var flick = gait.Walking && gait.Frame is 1 or 3 ? 1 : 0;
        c.Cone(5, 11 + bob, 19 - flick, 1.6, 3.0 + flick, Palette.Blood, ambient: 0.12, bias: 0);

        // Legs in profile: apart on a plant, one forward and one back; together as they pass. The far leg is darker.
        var (near, far) = !gait.Walking ? (10, 7) : gait.Frame switch
        {
            0 => (12, 5),
            1 => (9, 8),
            2 => (5, 12),
            _ => (8, 9),
        };
        foreach (var (x, tone) in ((int, double)[])[(far, -0.1), (near, 0.05)])
        {
            var lean = (x - 8.5) * 0.35;
            c.Cone(8.5 + lean, 17 + bob, 21, 1.1, 1.4, Palette.Stone, ambient: 0.15, bias: tone);
            c.Put(x, 21, Palette.Night, 0.35);
            c.Put(x + 1, 21, Palette.Night, 0.25);
        }

        c.Cone(Center - 0.5, 10 + bob, 18 + bob, 2.8, 3.6, Palette.Stone, ambient: 0.1, bias: -0.1);
        for (var x = 6; x <= 12; x++)
        {
            c.Put(x, 15 + bob, Palette.Gold, 0.5);
        }

        // The sword arm swings forward and back, the blade angled down ahead of the hand.
        var swing = !gait.Walking ? 0 : gait.Frame switch { 0 => -1, 2 => 1, _ => 0 };
        c.Ball(10.5, 11.6 + bob, 2.1, 1.7, Palette.Stone, ambient: 0.2, bias: 0.12);
        var hand = 10 + swing;
        c.Ball(hand, 14.5 + bob, 1.3, 2.2, Palette.Stone, ambient: 0.15, bias: 0.05);
        for (var i = 1; i <= 5 && hand + i < Width; i++)
        {
            c.Put(hand + i, 16 + bob + i, Palette.Stone, 0.95 - (0.04 * i));
        }

        c.Put(hand + 1, 15 + bob, Palette.Gold, 0.9);
        c.Put(hand, 17 + bob, Palette.Gold, 0.7);
        Helm(c, Center + 0.5, bob, side: true, back: false);
    }

    /// <summary>The Hero from behind, the sword raised high over the right shoulder for the blow.</summary>
    private static Canvas Strike()
    {
        var c = Pose(WizardFacing.Up, new Gait(true, 0), sword: false);
        // A bright edge along the blade, so it reads against dark armor behind it.
        for (var i = 0; i <= 8; i++)
        {
            c.Put(12 + (i / 3), 9 - i, Palette.Stone, 0.98 - (0.03 * i));
            c.Put(13 + (i / 3), 9 - i, Palette.Bone, 0.95);
        }

        c.Put(11, 10, Palette.Gold, 0.8);
        c.Put(12, 10, Palette.Gold, 0.95);
        c.Put(13, 10, Palette.Gold, 0.7);
        return c;
    }

    /// <summary>
    /// The Hero from behind at the end of its blow, in a frame taller than its others so the blow can reach: the sword
    /// swung down and across to the left, a two-pixel smear of pale steel arcing from high over its head, where the blade
    /// passed through the Wizard before it, down to the blade.
    /// </summary>
    private static Canvas Swing()
    {
        var body = Pose(WizardFacing.Up, new Gait(true, 2), sword: false);
        var c = new Canvas(Width, WizardScript.Height + SwingReach);
        for (var y = 0; y < WizardScript.Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (body.Filled(x, y))
                {
                    c.Set(x, y + SwingReach, body.Get(x, y));
                }
            }
        }

        var r = SwingReach;
        for (var i = 0; i <= 6; i++)
        {
            c.Put(6 - i, r + 13 + (i / 2), Palette.Stone, 0.98 - (0.04 * i));
        }

        c.Put(7, r + 12, Palette.Gold, 0.9);
        c.Put(7, r + 14, Palette.Gold, 0.7);
        (int X, int Y)[] arc = [(13, 1), (11, 0), (9, 0), (7, 1), (5, 3), (4, 6), (3, 9), (3, 12), (3, 15), (4, 18)];
        for (var i = 0; i < arc.Length; i++)
        {
            var tone = 0.95 - (0.05 * i);
            c.Put(arc[i].X, arc[i].Y, Palette.Bone, tone);
            c.Put(arc[i].X + 1, arc[i].Y + 1, Palette.Bone, tone - 0.2);
        }

        return c;
    }

    /// <summary>A closed great helm of dark steel: a flat-topped drum with a gold band at the brow and a cross of dark slits for a visor.</summary>
    private static void Helm(Canvas c, double cx, int bob, bool side, bool back)
    {
        c.Ball(cx, 7.8 + bob, 3.1, 3.3, Palette.Stone, ambient: 0.15, bias: 0.02);
        for (var x = (int)(cx - 3); x <= (int)(cx + 2); x++)
        {
            c.Put(x, 5 + bob, Palette.Stone, x < cx ? 0.6 : 0.4);
            c.Put(x, 7 + bob, Palette.Stone, 0.85);
        }

        // A dull gold band across the brow, whole, so its ends never read as eyes.
        for (var x = (int)(cx - 3); x <= (int)(cx + 2); x++)
        {
            c.Put(x, 6 + bob, Palette.Gold, x < cx ? 0.4 : 0.3);
        }

        if (back)
        {
            return;
        }

        if (side)
        {
            c.Set((int)cx + 1, 8 + bob, Palette.Outline);
            c.Set((int)cx + 2, 8 + bob, Palette.Outline);
            c.Set((int)cx + 2, 9 + bob, Palette.Outline);
            return;
        }

        for (var x = (int)cx - 2; x <= (int)cx + 1; x++)
        {
            c.Set(x, 8 + bob, Palette.Outline);
        }

        c.Set((int)cx, 9 + bob, Palette.Outline);
        c.Set((int)cx, 10 + bob, Palette.Outline);
    }
}
