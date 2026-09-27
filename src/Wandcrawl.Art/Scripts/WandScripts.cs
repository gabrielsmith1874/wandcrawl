using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// What the Wand puts on screen: the Wand itself, floating by the Wizard pointing eight ways (a wooden rod with a gold
/// collar under a burning orb, pivoted on the orb), the Projectiles facing eight ways (a violet Spark Bolt with its
/// tail, the pale blue Spark Bolt With Trigger, the gold Bouncing Burst), each Spell's icon for the
/// interface, the aim's reticle and the straw training dummy with its hit flash.
/// </summary>
internal static class WandScripts
{
    // Projectiles are drawn about this pixel, their pivot.
    private const int Mid = 4;

    // The floating Wand's frame, square, drawn about its middle.
    private const int WandSize = 11;

    public static IEnumerable<Sprite> Draw()
    {
        for (var d = 0; d < SpriteNames.WandDirections; d++)
        {
            yield return Floating(d);
        }

        for (var d = 0; d < SpriteNames.ProjectileDirections; d++)
        {
            yield return new Sprite(SpriteNames.Projectile(SpriteNames.SparkLook, d), Streak(d, Palette.Arcane, 1.5), Mid, Mid);
            yield return new Sprite(SpriteNames.Projectile(SpriteNames.TriggerLook, d), Streak(d, Palette.Frost, 1.9), Mid, Mid);
            yield return new Sprite(SpriteNames.Projectile(SpriteNames.BurstLook, d), Burst(d), Mid, Mid);
        }

        foreach (var (name, icon) in Icons())
        {
            yield return new Sprite(SpriteNames.SpellIcon(name), icon, 4, 4);
        }

        yield return new Sprite(SpriteNames.Reticle, Reticle(), 5, 5);
        var dummy = Dummy();
        yield return new Sprite(SpriteNames.Dummy, dummy, 7, 21);
        yield return new Sprite(SpriteNames.DummyHit, dummy.Flash(Palette.Outline), 7, 21);
    }

    /// <summary>The way projectile direction <paramref name="d"/> points, y down: 0 east, clockwise.</summary>
    private static (double X, double Y) Heading(int d)
    {
        var (sin, cos) = Turns.SinCos((Turns.Whole / 4) + (d * Turns.Whole / SpriteNames.ProjectileDirections));
        return (sin, -cos);
    }

    /// <summary>The Wand pointing along direction <paramref name="d"/>: the rod running back from the orb, which burns bright even in its own shadow.</summary>
    private static Sprite Floating(int d)
    {
        const double Middle = (WandSize / 2) + 0.5;
        var c = new Canvas(WandSize, WandSize);
        var (hx, hy) = Heading(d);
        for (var t = -3.0; t <= 1.5; t += 0.25)
        {
            c.Put((int)Math.Floor(Middle + (t * hx)), (int)Math.Floor(Middle + (t * hy)), Palette.Wood, 0.4 + (0.08 * t));
        }

        c.Put((int)Math.Floor(Middle + (1.5 * hx)), (int)Math.Floor(Middle + (1.5 * hy)), Palette.Gold, 0.7);
        var (ox, oy) = (Middle + (3.0 * hx), Middle + (3.0 * hy));
        c.Ball(ox, oy, 1.5, 1.5, Palette.Fire, ambient: 0.45, bias: 0.05);
        c.Set((int)Math.Floor(ox - 0.5), (int)Math.Floor(oy - 0.5), Palette.Fire[^1]);
        c.Rim(0.35);
        c.Outline(Palette.Outline);
        return new Sprite(SpriteNames.Wand(d), c, (int)Math.Floor(ox), (int)Math.Floor(oy));
    }

    /// <summary>A bolt: a bright head with a tail thinning away behind it.</summary>
    private static Canvas Streak(int d, Ramp ramp, double head)
    {
        var c = new Canvas(9, 9);
        var (hx, hy) = Heading(d);
        for (var i = 4; i >= 1; i--)
        {
            var (x, y) = (Mid + 0.5 - (hx * i), Mid + 0.5 - (hy * i));
            c.Ball(x, y, 0.75, 0.75, ramp, ambient: 0.55 - (i * 0.1), bias: -i * 0.05);
        }

        c.Ball(Mid + 0.5, Mid + 0.5, head, head, ramp, ambient: 0.7, bias: 0.25);
        c.Set(Mid, Mid, ramp[^1]);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A gold orb with a spark trailing it.</summary>
    private static Canvas Burst(int d)
    {
        var c = new Canvas(9, 9);
        var (hx, hy) = Heading(d);
        c.Put((int)Math.Floor(Mid + 0.5 - (hx * 3.2)), (int)Math.Floor(Mid + 0.5 - (hy * 3.2)), Palette.Gold, 0.6);
        c.Ball(Mid + 0.5, Mid + 0.5, 2.2, 2.2, Palette.Gold, ambient: 0.5, bias: 0.2);
        c.Set(Mid - 1, Mid - 1, Palette.Gold[^1]);
        c.Outline(Palette.Outline);
        return c;
    }

    private static IEnumerable<(string Name, Canvas Icon)> Icons()
    {
        yield return (BaseSpells.SparkBolt, Glyph(Palette.Arcane, ["....hh.", "...hL..", "..hL...", ".LM....", "LM.....", "M......"]));
        yield return (BaseSpells.BouncingBurst, Glyph(Palette.Gold, [".......", "..hh...", ".hLLM..", ".LLMM..", "..MM...", "M.....M", ".M.M.M."]));
        yield return (BaseSpells.SparkBoltWithTrigger, Glyph(Palette.Frost, ["....hh.", "...hL..", "..hL...", ".LM....", "LM..hh.", "M...hh."]));
        yield return (BaseSpells.DamagePlus, Glyph(Palette.Blood, ["..hL...", "..LM...", "hhLMMM.", "LLMMMM.", "..MM...", "..MM..."]));
        yield return (BaseSpells.FireTrail, Glyph(Palette.Fire, ["...h...", "..hL...", "..LL.h.", ".hLMML.", ".LMMMM.", "MMMMMMM"]));
        yield return (BaseSpells.DoubleSpell, Glyph(Palette.Arcane, [".h...h.", "hLM.hLM", "LMM.LMM", ".M...M.", ".......", "hhhhhhh"]));
    }

    /// <summary>A 9x9 icon from a 7-wide glyph: h the highlight, L light, M the middle of <paramref name="ramp"/>, outlined.</summary>
    private static Canvas Glyph(Ramp ramp, string[] rows)
    {
        var c = new Canvas(9, 9);
        c.Stamp(1, 1, rows, ch => ch switch
        {
            'h' => ramp[^1],
            'L' => ramp[^2],
            _ => ramp[^3],
        });
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A pale ring with four ticks toward its middle and a dot there.</summary>
    private static Canvas Reticle()
    {
        var c = new Canvas(11, 11);
        for (var y = 0; y < c.Height; y++)
        {
            for (var x = 0; x < c.Width; x++)
            {
                var (dx, dy) = (x - 5, y - 5);
                var r = (dx * dx) + (dy * dy);
                var tick = (dx == 0 || dy == 0) && r is >= 4 and <= 9;
                if ((r is >= 12 and <= 20 && dx != 0 && dy != 0) || tick)
                {
                    c.Put(x, y, Palette.Bone, dy < 0 || dx < 0 ? 0.95 : 0.7);
                }
            }
        }

        c.Set(5, 5, Palette.Bone[^1]);
        c.Outline(Palette.Outline);
        return c;
    }

    /// <summary>A straw man bound to a post, a burlap head, a red target stitched on its chest.</summary>
    private static Canvas Dummy()
    {
        var c = new Canvas(15, 23);
        const double Cx = 7.5;

        // Post, crossbar and a foot of pegs.
        c.Rect(7, 12, 1, 10, Palette.Wood[2]);
        c.Rect(8, 12, 1, 10, Palette.Wood[1]);
        c.Line(5, 21, 10, 21, Palette.Wood[1]);
        c.Line(1, 8, 13, 8, Palette.Wood[2]);
        c.Line(1, 9, 13, 9, Palette.Wood[1]);

        // Straw body and arms bound along the bar, a burlap head.
        c.Ball(Cx, 11.5, 3.6, 4.4, Palette.Gold, ambient: 0.2, bias: -0.05);
        c.Ball(2.5, 8.5, 1.4, 1.3, Palette.Gold, ambient: 0.25);
        c.Ball(12.5, 8.5, 1.4, 1.3, Palette.Gold, ambient: 0.2, bias: -0.08);
        c.Ball(Cx, 4.2, 2.8, 3, Palette.Rust, ambient: 0.3, bias: 0.12);
        c.Line(6, 15, 9, 15, Palette.Rust[1]);

        // Target: a ring and a bull on the chest.
        foreach (var (x, y) in ((int, int)[])[(6, 10), (7, 9), (8, 9), (9, 10), (9, 12), (8, 13), (7, 13), (6, 12)])
        {
            c.Put(x, y, Palette.Blood, 0.55);
        }

        c.Put(7, 11, Palette.Blood, 0.85);
        c.Put(8, 11, Palette.Blood, 0.7);
        c.Set(6, 4, Palette.Night[0]);
        c.Set(9, 4, Palette.Night[0]);
        c.Rim(0.3);
        c.Outline(Palette.Outline);
        return c;
    }
}
