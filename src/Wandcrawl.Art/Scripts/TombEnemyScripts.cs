using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Sunken Tombs' enemies, all facing right, each with two walk frames, a pale hit flash, a frame rearing
/// for an attack and a fallen one: the tomb shroud, a shambling mummy reaching out with both arms, fallen into a
/// heap of loose wrappings; the dune lurker, an eyeless sand eel arching out of a mound of sand, a round mouth
/// ringed in bone teeth, fallen to only its ridged back showing above the sand; the sand seer, a floating priest
/// in a deep blue robe fraying into sand, a gold jackal mask, an hourglass in its hands, fallen into a heap of
/// robes; and the Hollow Pharaoh, a Boss, a wrapped king under a striped headdress of gold and lapis and a gold
/// death mask, crook and flail in its hands, fallen into a heap of wrappings with its mask face up.
/// </summary>
internal static class TombEnemyScripts
{
    public static IEnumerable<Sprite> Draw()
    {
        (string Name, Func<int, Canvas> Draw, int PivotX, int PivotY)[] enemies =
        [
            ("tomb-shroud", TombShroud, 7, 21),
            ("dune-lurker", DuneLurker, 9, 11),
            ("sand-seer", SandSeer, 8, 21),
            ("hollow-pharaoh", HollowPharaoh, 21, 39),
        ];
        foreach (var (name, draw, px, py) in enemies)
        {
            Canvas? first = null;
            for (var f = 0; f < SpriteNames.EnemyFrames; f++)
            {
                var canvas = Finished(draw(f));
                first ??= canvas;
                yield return new Sprite(SpriteNames.Enemy(name, f), canvas, px, py);
            }

            yield return new Sprite(SpriteNames.EnemyHit(name), first!.Flash(Palette.Outline), px, py);
            yield return new Sprite(SpriteNames.EnemyWindup(name), Finished(draw(Rear)), px, py);
            yield return new Sprite(SpriteNames.EnemyDead(name), Finished(draw(Fallen)), px, py);
        }
    }

    // The frames past the two walk frames.
    private const int Rear = 2;
    private const int Fallen = 3;

    private static Canvas Finished(Canvas canvas)
    {
        canvas.Rim();
        canvas.Outline(Palette.Outline);
        return canvas;
    }

    /// <summary>Bands of wrapping across a body from row <paramref name="top"/> to <paramref name="bottom"/>, every other row a shade darker where it overlaps.</summary>
    private static void Wrap(Canvas c, int left, int right, int top, int bottom, int salt)
    {
        for (var y = top; y <= bottom; y++)
        {
            if ((y + salt) % 3 == 0)
            {
                for (var x = left; x <= right; x++)
                {
                    if (c.Filled(x, y) && (x + y + salt) % 5 != 0)
                    {
                        c.Set(x, y, Palette.Cinder[3]);
                    }
                }
            }
        }
    }

    /// <summary>The tomb shroud, 14x22: a mummy shambling right, both arms reaching out, a loose end of wrapping trailing behind.</summary>
    private static Canvas TombShroud(int frame)
    {
        var c = new Canvas(14, 22);
        if (frame == Fallen)
        {
            // A heap of loose wrappings, a dark gap of a face and two glints looking out of it.
            c.Ball(7, 18.5, 6.4, 3.2, Palette.Cinder, ambient: 0.25, bias: 0.05);
            c.Ball(4, 17, 2.6, 2, Palette.Cinder, ambient: 0.3, bias: 0.1);
            Wrap(c, 0, 13, 15, 21, 1);
            c.Line(8, 13, 10, 15, Palette.Cinder[4]);
            c.Set(10, 18, Palette.Night[0]);
            c.Set(11, 18, Palette.Night[0]);
            c.Set(11, 17, Palette.Gold[3]);
            return c;
        }

        var step = frame == 1 ? 1 : 0;
        var reach = frame == Rear ? -3 : 0;

        // Legs, one striding ahead of the other.
        c.Line(4 + step, 15, 3 + step, 21, Palette.Cinder[2]);
        c.Line(5 + step, 15, 4 + step, 21, Palette.Cinder[2]);
        c.Line(7 - step, 15, 8 - step, 21, Palette.Cinder[4]);
        c.Line(8 - step, 15, 9 - step, 21, Palette.Cinder[4]);

        // The far arm reaching out, then the wrapped body, hunched forward.
        c.Line(7, 8, 12, 9 + reach, Palette.Cinder[2]);
        c.Cone(6, 6, 16, 2.5, 3.2, Palette.Cinder, ambient: 0.2, bias: 0.08);
        Wrap(c, 3, 10, 7, 16, 0);

        // A loose end of wrapping trailing off the shoulder.
        c.Line(3, 7, 0, 10 + step, Palette.Cinder[4]);
        c.Line(0, 10 + step, 1, 12 + step, Palette.Cinder[3]);

        // The head, wrapped, a dark gap across the face and two gold glints in it.
        c.Ball(7, 4, 3, 3.2, Palette.Cinder, ambient: 0.28, bias: 0.12);
        c.Line(7, 4, 9, 4, Palette.Night[0]);
        c.Set(8, 4, Palette.Gold[frame == Rear ? 4 : 3]);
        c.Set(9, 4, Palette.Gold[frame == Rear ? 4 : 3]);
        c.Line(5, 2, 9, 2, Palette.Cinder[3]);

        // The near arm reaching out, fingers dangling.
        c.Line(8, 9, 13, 10 + reach, Palette.Cinder[5]);
        c.Line(13, 10 + reach, 13, 12 + reach, Palette.Cinder[4]);
        return c;
    }

    /// <summary>The dune lurker, 18x12: an eyeless sand eel arching out of a mound of sand, ridged along its back, a round mouth of bone teeth facing right.</summary>
    private static Canvas DuneLurker(int frame)
    {
        var c = new Canvas(18, 12);

        // The mound of sand it heaves out of.
        c.Ball(8, 11, 8, 2, Palette.Cinder, ambient: 0.35, bias: 0.15);
        if (frame == Fallen)
        {
            // Only its ridged back showing above the sand.
            c.Ball(9, 10, 5, 2.2, Palette.Gold, ambient: 0.2, bias: -0.15);
            for (var x = 6; x <= 12; x += 2)
            {
                c.Set(x, 8, Palette.Rust[2]);
                c.Set(x + 1, 8, Palette.Rust[3]);
            }

            return c;
        }

        var (rise, gape) = frame switch
        {
            1 => (1, 0),
            Rear => (2, 1),
            _ => (0, 0),
        };

        // The body in an arch, belly lit pale, ridges of rust along its back.
        c.Polygon([(2, 11), (4, 5 - rise), (9, 2 - rise), (13, 3 - rise), (15, 6 - rise), (12, 7 - rise), (9, 6 - rise), (7, 8), (7, 11)], Palette.Gold, (x, y) => 0.55 - (y * 0.03) - (x * 0.01));
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(4, 5), (6, 3), (8, 2), (10, 2), (12, 3)])
        {
            c.Set(x, y - rise - 1, Palette.Rust[2]);
            c.Set(x + 1, y - rise - 1, Palette.Rust[3]);
        }

        // The round mouth, dark inside, ringed in bone teeth.
        c.Ball(15, 5 - rise, 2 + gape, 2.2 + gape, Palette.Rust, ambient: 0.1, bias: -0.3);
        c.Set(15, 5 - rise, Palette.Night[0]);
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(15, 2), (17, 4), (17, 6), (15, 8), (13, 6)])
        {
            c.Set(x + (x > 15 ? gape : 0), y - rise + (y < 5 ? -gape : y > 5 ? gape : 0), Palette.Bone[4]);
        }

        return c;
    }

    /// <summary>The sand seer, 16x22: a floating priest in a deep blue robe fraying into sand, a gold jackal mask, an hourglass held before it.</summary>
    private static Canvas SandSeer(int frame)
    {
        var c = new Canvas(16, 22);
        if (frame == Fallen)
        {
            // A heap of robes, the mask face up on it.
            c.Ball(8, 18.5, 7, 3, Palette.Robe, ambient: 0.1, bias: -0.05);
            c.Ball(10, 16.5, 2.4, 2, Palette.Gold, ambient: 0.3, bias: 0.05);
            c.Set(12, 15, Palette.Gold[4]);
            c.Set(11, 17, Palette.Night[0]);
            return c;
        }

        var bob = frame == 1 ? -1 : 0;
        var rear = frame == Rear;

        // The robe, a tall cone of deep blue with a gold stole, fraying into drifting sand.
        c.Cone(7, 7 + bob, 17 + bob, 2.5, 5.5, Palette.Robe, ambient: 0.12, bias: -0.02);
        c.Line(8, 9 + bob, 8, 16 + bob, Palette.Gold[2]);
        for (var x = 3; x <= 12; x += 2)
        {
            var length = 1 + ((x + frame) % 3);
            c.Line(x, 18 + bob, x + ((x / 2) % 2 == 0 ? 1 : -1), 18 + bob + length, Palette.Cinder[x < 8 ? 3 : 4]);
        }

        // The jackal mask: a long gold snout, two tall ears, a glowing eye.
        c.Ball(8, 5 + bob, 2.6, 2.4, Palette.Gold, ambient: 0.3, bias: 0.05);
        c.Polygon([(9, 4.5 + bob), (13.5, 5.5 + bob), (13.5, 6.5 + bob), (9, 7 + bob)], Palette.Gold, (x, y) => 0.7 - (y * 0.02));
        c.Line(7, 3 + bob, 7, 0 + bob, Palette.Gold[3]);
        c.Line(9, 3 + bob, 10, 0 + bob, Palette.Gold[2]);
        c.Set(10, 5 + bob, rear ? Palette.Gold[4] : Palette.Night[0]);

        if (rear)
        {
            // Both arms flung wide, sand streaming off the hands.
            c.Line(5, 9 + bob, 1, 7 + bob, Palette.Robe[3]);
            c.Line(10, 9 + bob, 15, 7 + bob, Palette.Robe[4]);
            c.Put(0, 6 + bob, Palette.Cinder, 0.8);
            c.Put(15, 6 + bob, Palette.Cinder, 0.8);
            return c;
        }

        // An hourglass held out in both hands.
        c.Line(10, 10 + bob, 12, 10 + bob, Palette.Robe[4]);
        c.Line(12, 9 + bob, 14, 9 + bob, Palette.Gold[3]);
        c.Line(12, 13 + bob, 14, 13 + bob, Palette.Gold[2]);
        c.Line(13, 10 + bob, 13, 12 + bob, Palette.Cinder[5]);
        return c;
    }

    /// <summary>
    /// The Hollow Pharaoh, 42x40: a wrapped king, a striped headdress of gold and lapis over a gold death mask, a
    /// broad gold collar, a crook in its far hand and a flail hanging from its near one; rearing, it raises the
    /// crook and flings the flail wide, its eyes blazing.
    /// </summary>
    private static Canvas HollowPharaoh(int frame)
    {
        var c = new Canvas(42, 40);
        if (frame == Fallen)
        {
            // A heap of wrappings, the crook and flail fallen across it, the mask face up at its end.
            c.Ball(18, 34, 15, 5, Palette.Cinder, ambient: 0.22, bias: 0.04);
            Wrap(c, 3, 33, 29, 39, 2);
            c.Line(4, 38, 26, 30, Palette.Gold[2]);
            c.Line(8, 30, 14, 38, Palette.Robe[3]);
            c.Ball(34, 33, 4, 3.4, Palette.Robe, ambient: 0.2, bias: 0);
            c.Ball(34, 32, 3, 2.6, Palette.Gold, ambient: 0.35, bias: 0.1);
            c.Set(33, 31, Palette.Night[0]);
            c.Set(35, 31, Palette.Night[0]);
            return c;
        }

        var rear = frame == Rear;
        var lift = frame switch
        {
            1 => -1,
            Rear => -2,
            _ => 0,
        };

        // The far arm with its crook, raised high as it rears.
        var (crookX, crookTop) = rear ? (30, 1) : (29, 12 + lift);
        c.Line(23, 18 + lift, crookX, rear ? 8 : 22 + lift, Palette.Cinder[2]);
        for (var y = crookTop + 2; y <= crookTop + (rear ? 18 : 22); y++)
        {
            c.Set(crookX, y, (y / 2) % 2 == 0 ? Palette.Gold[2] : Palette.Robe[2]);
        }

        c.Line(crookX, crookTop + 2, crookX + 2, crookTop, Palette.Gold[3]);
        c.Line(crookX + 2, crookTop, crookX + 4, crookTop + 1, Palette.Gold[3]);
        c.Set(crookX + 4, crookTop + 2, Palette.Gold[2]);

        // Legs, wrapped, planted apart.
        c.Rect(14, 30, 4, 9, Palette.Cinder[2]);
        c.Rect(21, 30, 4, 9, Palette.Cinder[3]);
        c.Line(14, 39, 18, 39, Palette.Cinder[1]);
        c.Line(21, 39, 25, 39, Palette.Cinder[2]);

        // The wrapped body, trailing loose ends.
        c.Cone(19.5, 14 + lift, 31, 6, 7, Palette.Cinder, ambient: 0.2, bias: 0.06);
        Wrap(c, 12, 27, 16 + lift, 31, 0);
        c.Line(12, 20 + lift, 7, 28, Palette.Cinder[4]);
        c.Line(7, 28, 9, 33, Palette.Cinder[3]);
        c.Line(27, 24, 31, 33, Palette.Cinder[4]);

        // The broad collar, bands of gold and lapis.
        c.Ball(19.5, 15 + lift, 7.5, 3, Palette.Gold, ambient: 0.35, bias: 0.05);
        c.Line(13, 15 + lift, 26, 15 + lift, Palette.Robe[3]);
        c.Line(14, 17 + lift, 25, 17 + lift, Palette.Robe[2]);

        // The headdress: a striped cloth of lapis and gold over the crown, flaring out into lappets on the shoulders.
        c.Polygon([(14, 1 + lift), (25, 1 + lift), (27, 7 + lift), (29, 17 + lift), (10, 17 + lift), (12, 7 + lift)], Palette.Robe, (x, y) => 0.75 - (x * 0.012) - (y * 0.012));
        for (var y = 2 + lift; y <= 16 + lift; y += 2)
        {
            for (var x = 10; x <= 29; x++)
            {
                if (c.Filled(x, y))
                {
                    c.Put(x, y, Palette.Gold, 0.72 - (x * 0.012));
                }
            }
        }

        // The cobra rearing on the brow.
        c.Line(20, 0 + lift, 21, 2 + lift, Palette.Gold[4]);

        // The death mask, gold, set in the headdress, a band across the brow, a long beard below; its eyes blaze as it rears.
        c.Ball(20.5, 9 + lift, 3.4, 4.2, Palette.Gold, ambient: 0.4, bias: 0.12);
        c.Line(17, 5 + lift, 24, 5 + lift, Palette.Robe[3]);
        c.Line(20, 13 + lift, 21, 17 + lift, Palette.Gold[2]);
        c.Set(21, 17 + lift, Palette.Robe[2]);
        var eye = rear ? Palette.Fire[5] : Palette.Gold[4];
        c.Line(18, 8 + lift, 19, 8 + lift, Palette.Night[0]);
        c.Line(22, 8 + lift, 23, 8 + lift, Palette.Night[0]);
        c.Set(19, 8 + lift, eye);
        c.Set(23, 8 + lift, eye);
        c.Set(21, 11 + lift, Palette.Gold[1]);

        // The near arm and its flail: three striped thongs hanging, or flung out as it rears.
        var hand = rear ? (37, 12) : (27, 25 + lift);
        c.Line(25, 18 + lift, hand.Item1, hand.Item2, Palette.Cinder[5]);
        foreach (var d in (ReadOnlySpan<int>)[-1, 1, 3])
        {
            var end = rear ? (hand.Item1 + 3 + (d / 2), hand.Item2 + 5 + d) : (hand.Item1 + 1 + d, hand.Item2 + 8);
            c.Line(hand.Item1, hand.Item2, end.Item1, end.Item2, (d & 2) == 0 ? Palette.Gold[3] : Palette.Robe[3]);
        }

        return c;
    }
}
