using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The enemies of the crypt, all facing right (the view mirrors them toward the Wizard), each with
/// two walk frames and a pale hit flash: the chaser, a drowned wraith drifting in a black shroud,
/// a grey face half hidden behind long wet hair and bone-thin arms hanging to its knees; the runner,
/// a corpse crawling on all fours, its limbs bent up above its back like a spider's, head hung low.
/// </summary>
internal static class EnemyScripts
{
    public static IEnumerable<Sprite> Draw()
    {
        (string Name, Func<int, Canvas> Draw, int PivotX, int PivotY)[] enemies = [("chaser", Chaser, 7, 20), ("runner", Runner, 10, 11)];
        foreach (var (name, draw, px, py) in enemies)
        {
            Canvas? first = null;
            for (var f = 0; f < SpriteNames.EnemyFrames; f++)
            {
                var canvas = draw(f);
                canvas.Rim();
                canvas.Outline(Palette.Outline);

                first ??= canvas;
                yield return new Sprite(SpriteNames.Enemy(name, f), canvas, px, py);
            }

            yield return new Sprite(SpriteNames.EnemyHit(name), first!.Flash(Palette.Outline), px, py);
        }
    }

    private static Canvas Chaser(int frame)
    {
        var c = new Canvas(16, 22);
        var bob = frame == 1 ? -1 : 0;

        // A black shroud with no feet beneath it, its hem trailing off in rags that sway each frame.
        c.Cone(7.5, 8 + bob, 17, 2.4, 4.6, Palette.Grave, ambient: 0.1, bias: -0.14);
        for (var x = 3; x <= 12; x += 2)
        {
            var length = 2 + ((x + frame) % 3);
            var sway = (x / 2) % 2 == frame ? 1 : 0;
            c.Line(x, 17, x + sway, 17 + length + bob, Palette.Grave[x < 8 ? 2 : 1]);
        }

        // The far arm, hanging behind.
        c.Line(4, 9 + bob, 3, 15 + bob, Palette.Bone[0]);
        c.Line(3, 16 + bob, 2 + frame, 17 + bob, Palette.Bone[0]);

        // A mass of wet black hair falling past the shoulders, parted on a grey face: one staring
        // eye, a long slack mouth.
        c.Ball(8, 4.4 + bob, 3.2, 3.4, Palette.Night, ambient: 0.1, bias: 0.05);
        foreach (var (x, top, bottom) in ((int, int, int)[])[(5, 5, 12), (6, 7, 13), (10, 7, 12), (11, 5, 10)])
        {
            c.Line(x, top + bob, x + ((x + frame) % 2 == 0 ? 0 : -1), bottom + bob, Palette.Night[x is 5 or 11 ? 2 : 1]);
        }

        c.Fill((x, y) => x >= 8 && x <= 9 && y >= 4 + bob && y <= 9 + bob && !(x == 9 && y == 9 + bob), Palette.Bone, (x, y) => x == 8 ? 0.5 : 0.35);
        c.Set(8, 5 + bob, Palette.Frost[5]);
        c.Set(9, 5 + bob, Palette.Night[0]);
        c.Set(8, 7 + bob, Palette.Night[0]);
        c.Set(8, 8 + bob, Palette.Night[0]);

        // The near arm, bone-thin, hanging to the knee, long fingers curling in turn.
        c.Line(11, 9 + bob, 12, 15 + bob, Palette.Bone[1]);
        c.Put(11, 9 + bob, Palette.Bone, 0.3);
        c.Set(12, 16 + bob, Palette.Bone[2]);
        c.Set(13, 16 + bob + frame, Palette.Bone[1]);
        c.Set(11, 17 + bob, Palette.Bone[1]);
        c.Set(12, 17 + bob - frame, Palette.Bone[1]);

        return c;
    }

    private static Canvas Runner(int frame)
    {
        var c = new Canvas(21, 13);
        var step = frame == 0 ? 1 : -1;

        // Far limbs first, darker, so the near ones cross over them.
        Limb(c, (7, 7), (5 + step, 2), (3 + step, 11), Palette.Bone[0]);
        Limb(c, (12, 7), (13 - step, 2), (17 - step, 11), Palette.Bone[0]);

        // A starved grey back, the spine standing out in knobs.
        c.Ball(9.5, 7.2, 4.8, 1.9, Palette.Grave, ambient: 0.1, bias: -0.05);
        foreach (var x in (int[])[6, 8, 10, 12])
        {
            c.Put(x, 5 + (x is 8 or 10 ? 0 : 1), Palette.Bone, 0.5);
        }

        // Near limbs, jointed high above the back, the feet and hands stepping opposite.
        Limb(c, (6, 8), (3 - step, 3), (1 - step, 11), Palette.Bone[1]);
        Limb(c, (13, 8), (15 + step, 3), (19 + step, 11), Palette.Bone[1]);

        // The head hung low between the arms, wet hair hanging to the ground, one cold eye showing.
        c.Ball(15, 8.4, 1.8, 1.7, Palette.Night, ambient: 0.1, bias: 0.05);
        c.Line(14, 9, 14 - frame, 11, Palette.Night[1]);
        c.Line(16, 9, 16, 11, Palette.Night[1]);
        c.Put(15, 9, Palette.Bone, 0.4);
        c.Put(15, 10, Palette.Bone, 0.3);
        c.Set(15, 9, Palette.Frost[5]);

        return c;
    }

    /// <summary>A two-segment limb from the body up to a raised joint and down to the ground, one pixel wide.</summary>
    private static void Limb(Canvas c, (int X, int Y) root, (int X, int Y) joint, (int X, int Y) end, Rgba32 color)
    {
        c.Line(root.X, root.Y, joint.X, joint.Y, color);
        c.Line(joint.X, joint.Y, end.X, end.Y, color);
    }
}
