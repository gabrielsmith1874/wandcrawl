using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The enemies, all facing right (the view mirrors them toward the Wizard), each with two walk
/// frames and a pale hit flash: the chaser, a drowned wraith drifting in a black shroud, a grey face
/// half hidden behind long wet hair and bone-thin arms hanging to its knees; the runner, a corpse
/// crawling on all fours, its limbs bent up above its back like a spider's, head hung low; the spitter,
/// a swollen bile-green toad with a gaping mouth and blistered hide; and the Brood Mother, a Boss, a
/// bloated violet brood-spider dragging a sac of glowing eggs, drawn also rearing for an attack and fallen.
/// </summary>
internal static class EnemyScripts
{
    public static IEnumerable<Sprite> Draw(ulong seed)
    {
        var rng = Rng.Stream(seed, "art.enemies");
        (string Name, Func<int, Rng, Canvas> Draw, int PivotX, int PivotY)[] enemies = [("chaser", (f, _) => Chaser(f), 7, 20), ("runner", (f, _) => Runner(f), 10, 11), ("spitter", Spitter, 7, 11)];
        foreach (var (name, draw, px, py) in enemies)
        {
            Canvas? first = null;
            for (var f = 0; f < SpriteNames.EnemyFrames; f++)
            {
                var canvas = draw(f, rng);
                canvas.Rim();
                canvas.Outline(Palette.Outline);

                first ??= canvas;
                yield return new Sprite(SpriteNames.Enemy(name, f), canvas, px, py);
            }

            yield return new Sprite(SpriteNames.EnemyHit(name), first!.Flash(Palette.Outline), px, py);
        }

        const string Mother = "brood-mother";
        const int MotherX = 23, MotherY = 30;
        Canvas? pulse = null;
        for (var f = 0; f < SpriteNames.EnemyFrames; f++)
        {
            var canvas = Finished(BroodMother(f == 1 ? Pose.Swell : Pose.Rest));
            pulse ??= canvas;
            yield return new Sprite(SpriteNames.Enemy(Mother, f), canvas, MotherX, MotherY);
        }

        yield return new Sprite(SpriteNames.EnemyHit(Mother), pulse!.Flash(Palette.Outline), MotherX, MotherY);
        yield return new Sprite(SpriteNames.EnemyWindup(Mother), Finished(BroodMother(Pose.Rear)), MotherX, MotherY);
        yield return new Sprite(SpriteNames.EnemyDead(Mother), Finished(BroodMother(Pose.Fallen)), MotherX, MotherY);
    }

    private enum Pose
    {
        Rest,
        Swell,
        Rear,
        Fallen,
    }

    private static Canvas Finished(Canvas canvas)
    {
        canvas.Rim();
        canvas.Outline(Palette.Outline);
        return canvas;
    }

    /// <summary>
    /// The Brood Mother, 46x32, facing right: eight jointed legs splayed round a violet carapace, a huge
    /// sac of bile-lit eggs behind, a cluster of ember eyes and bone fangs in front.
    /// </summary>
    private static Canvas BroodMother(Pose pose)
    {
        var c = new Canvas(46, 32);
        var (lift, swell, fallen) = pose switch
        {
            Pose.Swell => (0, 0.8, false),
            Pose.Rear => (-3, 1.2, false),
            Pose.Fallen => (4, -1.5, true),
            _ => (0, 0.0, false),
        };

        // Legs arch over the body, each a thigh up to its knee and a shin down to its foot: the far
        // ones dark behind the body, the near ones over it. Rearing, the front pairs rise to strike;
        // fallen, they curl up in the air.
        (int Hip, int KneeX, int KneeY, int FootX, int FootY)[] legs = fallen
            ? [(20, 13, 7, 17, 4), (23, 19, 5, 22, 3), (28, 31, 5, 28, 3), (31, 38, 7, 34, 4)]
            : [(20, 9, 7, 3, 28), (23, 17, 5, 12, 29), (28, 33, 5, 35, 29), (31, 40, 7, 43, 27)];
        void Legs(bool near)
        {
            var (shade, dx, dy) = near ? (2, 1, 1) : (1, -1, 0);
            for (var i = 0; i < legs.Length; i++)
            {
                var (hip, kx, ky, fx, fy) = legs[i];
                var rise = pose == Pose.Rear && i >= 2 ? 6 : 0;
                var (hy, knee, foot) = (17 + lift, ky + lift + dy - rise, fy + dy - (rise * 2));
                c.Line(hip + dx, hy, kx + dx, knee, Palette.Hat[shade]);
                c.Line(hip + dx, hy + 1, kx + dx, knee + 1, Palette.Hat[shade]);
                c.Line(kx + dx, knee, fx + dx + (rise / 2), foot, Palette.Hat[shade + 1]);
                c.Set(fx + dx + (rise / 2), foot, Palette.Bone[near ? 2 : 1]);
            }
        }

        Legs(near: false);

        // The egg sac behind, swelling, its eggs glowing through the skin.
        c.Ball(13, 16 + lift + (fallen ? 3 : 0), 11 + swell, 9 + (swell / 2) - (fallen ? 2 : 0), Palette.Bile, ambient: fallen ? 0.02 : 0.1, bias: fallen ? -0.3 : -0.12);
        (double X, double Y, double R)[] eggs = [(9, 13, 2.2), (14, 11, 2.0), (16, 17, 2.4), (10, 19, 1.8), (19, 12, 1.6), (6, 16, 1.5)];
        foreach (var (ex, ey, er) in eggs)
        {
            c.Ball(ex, ey + lift + (fallen ? 3 : 0), er + (swell / 3), er + (swell / 3), Palette.Bile, ambient: fallen ? 0.2 : 0.55, bias: fallen ? -0.2 : 0.2 + (swell / 6));
        }

        // The carapace, with a ridge of bone spines, and the head leaning forward.
        c.Ball(26, 18 + lift, 8.5, 6.5, Palette.Hat, ambient: 0.14, bias: fallen ? -0.2 : 0);
        foreach (var (sx, sy) in (ReadOnlySpan<(int, int)>)[(22, 11), (25, 10), (28, 11)])
        {
            c.Put(sx, sy + lift, Palette.Bone, fallen ? 0.2 : 0.5);
            c.Put(sx, sy + lift + 1, Palette.Hat, 0.6);
        }

        Legs(near: true);
        c.Ball(34, 19 + lift + (pose == Pose.Rear ? -2 : 0), 5, 4.2, Palette.Hat, ambient: 0.18, bias: 0.05);

        // Eyes: two big and four small embers, dark once it has fallen.
        var head = 19 + lift + (pose == Pose.Rear ? -2 : 0);
        foreach (var (ex, ey, big) in (ReadOnlySpan<(int, int, bool)>)[(36, head - 2, true), (38, head - 1, true), (34, head - 3, false), (37, head - 3, false), (35, head, false), (39, head + 1, false)])
        {
            c.Set(ex, ey, fallen ? Palette.Night[2] : Palette.Fire[big ? 6 : 4]);
        }

        // Fangs: closed at rest, flung wide as it rears, drooping once fallen.
        var open = pose == Pose.Rear ? 3 : pose == Pose.Swell ? 1 : 0;
        c.Line(38, head + 2, 41, head + 3 - open, Palette.Bone[3]);
        c.Line(38, head + 3, 41, head + 5 + open, Palette.Bone[2]);
        if (pose == Pose.Rear)
        {
            c.Ball(41, head + 3, 1.6, 1.4, Palette.Blood, ambient: 0.1, bias: -0.2);
        }

        return c;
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

    private static Canvas Spitter(int frame, Rng rng)
    {
        var c = new Canvas(15, 12);
        var swell = frame == 1 ? 0.5 : 0;

        // Stubby legs splayed under a swollen body, the back hunched high.
        c.Line(3, 9, 2, 11, Palette.Bile[1]);
        c.Line(9, 9, 10, 11, Palette.Bile[1]);
        c.Ball(6.5, 6.6, 5.4 + swell, 4.4 + (swell / 2), Palette.Bile, ambient: 0.08, bias: -0.12);

        // Blisters on the back.
        c.Put(4, 3, Palette.Bile, 1);
        c.Put(7, 3, Palette.Bile, 0.9);
        c.Put(2, 6, Palette.Bile, 0.8);
        c.Put(5, 5, Palette.Bile, 0.85);

        // The gaping mouth to the front, raw inside, and a pale eye with a slit over it.
        c.Ball(11.8, 7.2, 2.2, 1.4 + (frame * 0.4), Palette.Blood, ambient: 0.1, bias: -0.25);
        c.Set(13, 7, Palette.Night[0]);
        c.Set(12, 7 + frame, Palette.Night[1]);
        c.Set(10, 4, Palette.Bone[4]);
        c.Set(11, 4, Palette.Night[0]);
        if (rng.NextBool())
        {
            c.Put(4, 8, Palette.Bile, 0.3);
        }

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
