using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The enemies, all facing right (the view mirrors them toward the Wizard), each with two walk
/// frames and a pale hit flash: the chaser, a hooded crimson wretch with ember eyes and bone claws;
/// the runner, a low rust-furred hound with a spiked back.
/// </summary>
internal static class EnemyScripts
{
    public static IEnumerable<Sprite> Draw(ulong seed)
    {
        var rng = Rng.Stream(seed, "art.enemies");
        (string Name, Func<int, Rng, Canvas> Draw, int PivotX, int PivotY)[] enemies = [("chaser", Chaser, 6, 12), ("runner", Runner, 7, 9)];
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
    }

    private static Canvas Chaser(int frame, Rng rng)
    {
        var c = new Canvas(14, 14);
        var bob = frame == 1 ? -1 : 0;

        // Ragged cloak, the hem torn in a different place each frame.
        c.Cone(6.5, 5 + bob, 12, 2.4, 5.2, Palette.Blood, ambient: 0.12, bias: -0.04);
        for (var x = 1; x < 13; x++)
        {
            if ((x + frame) % 3 == 0)
            {
                c.Erase(x, 12);
            }
        }

        // Clawed arm reaching forward.
        c.Ball(9.8, 8.4 + bob, 2.0, 1.4, Palette.Blood, ambient: 0.25);
        c.Put(12, 8 + bob + frame, Palette.Bone, 0.8);
        c.Put(12, 9 + bob, Palette.Bone, 0.5);
        c.Put(11, 10 + bob - frame, Palette.Bone, 0.4);

        // Hood with a dark opening and two ember eyes.
        c.Ball(7, 4.6 + bob, 3.4, 3.2, Palette.Blood, ambient: 0.15, bias: 0.02);
        c.Ball(8.4, 5.4 + bob, 1.9, 1.7, Palette.Night, ambient: 0, bias: -0.3);
        c.Set(8, 5 + bob, Palette.Fire[5]);
        c.Set(10, 5 + bob, Palette.Fire[4]);
        if (rng.NextBool())
        {
            c.Put(4, 2 + bob, Palette.Blood, 0.2);
        }

        return c;
    }

    private static Canvas Runner(int frame, Rng rng)
    {
        var c = new Canvas(15, 10);
        var stride = frame == 0 ? 1 : -1;

        // Legs first so the body covers their tops; front and back pairs swing opposite.
        c.Line(4 - stride, 6, 3 - stride, 9, Palette.Rust[1]);
        c.Line(5 + stride, 6, 6 + stride, 9, Palette.Rust[2]);
        c.Line(9 + stride, 6, 10 + stride, 9, Palette.Rust[1]);
        c.Line(10 - stride, 6, 10 - stride, 9, Palette.Rust[2]);
        c.Line(1, 3 - frame, 2, 4, Palette.Rust[2]);
        c.Ball(6.8, 5.0, 4.6, 2.2, Palette.Rust, ambient: 0.2);
        c.Ball(11.6, 3.8, 2.3, 1.9, Palette.Rust, ambient: 0.25, bias: 0.05);
        c.Put(14, 4, Palette.Rust, 0.5);
        c.Put(13, 5, Palette.Bone, 0.9);

        // Spines along the back and a pointed ear.
        c.Put(4, 2, Palette.Bone, 0.3);
        c.Put(6, 2, Palette.Bone, 0.45);
        c.Put(8, 2, Palette.Bone, 0.35);
        c.Put(11, 1, Palette.Rust, 0.3);
        c.Set(12, 3, Palette.Fire[5]);
        if (rng.NextBool())
        {
            c.Put(7, 4, Palette.Rust, 0.2);
        }

        return c;
    }
}
