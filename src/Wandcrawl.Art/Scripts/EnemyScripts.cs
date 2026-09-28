using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The enemies, all facing right (the view mirrors them toward the Wizard), each with two walk
/// frames and a pale hit flash: the chaser, a drowned wraith drifting in a black shroud, a grey face
/// half hidden behind long wet hair and bone-thin arms hanging to its knees; the runner, a corpse
/// crawling on all fours, its limbs bent up above its back like a spider's, head hung low; the spitter,
/// a swollen bile-green toad with a gaping mouth and blistered hide; the Brood Mother, a Boss, a
/// bloated violet brood-spider dragging a sac of glowing eggs, drawn also rearing for an attack and fallen;
/// the Ember Depths' own: the cinderling, a scuttling imp of charcoal split by glowing cracks under a
/// crest of flame; the slag brute, a hunched hulk of cooled slag, molten through its seams, a glob of it
/// hefted in one fist; the ash wraith, a drifting shroud of pale ash round a smouldering heart; and the
/// Cinder Colossus, a Boss, a hunched stone giant bound in iron with a furnace burning in its belly, drawn
/// also rearing and fallen; the Rime Hollows' own: the shardling, a skittering shard of living ice on blade
/// legs; the frost wisp, a drifting flame of pale frost round a burning-cold core; the rime hurler, a hunched
/// hulk of frost-rimed stone hefting a boulder of ice; and the Rime Lich, a Boss, a gaunt skeletal lich in
/// tattered robes under a crown of ice, a staff of ice in its hand, drawn also rearing and fallen;
/// the Storm Foundry's own: the spark mite, a scuttling beetle of iron with lightning in the glass bulb of its back;
/// the coil sentry, an iron turret on three legs under a copper coil and a crackling brass ball; the lodestone
/// brute, a hunched hulk of lodestone holding out a copper horseshoe magnet; and the Tempest Engine, a Boss, a
/// towering walking dynamo of iron and brass with a globe of lightning in its chest and coils on its shoulders,
/// drawn also rearing and fallen; the Blight
/// Gardens' own: the puffball, a waddling spore cap speckled pale on stubby feet; the thornvine, a knot of
/// thorny vines on a clump of roots under a bulb ringed in thorns; the husk, a fungus-hollowed corpse, moss
/// and toadstools on its shoulders, eyes glowing bile-green; and the Carrion Bloom, a Boss, a huge rotting
/// flower rooted in a tangle of roots, its spotted petals half open round a hollow heart of violet light and
/// teeth of bone, drawn also flung open and fallen.
/// </summary>
internal static class EnemyScripts
{
    public static IEnumerable<Sprite> Draw(ulong seed)
    {
        var rng = Rng.Stream(seed, "art.enemies");
        (string Name, Func<int, Rng, Canvas> Draw, int PivotX, int PivotY)[] enemies = [("chaser", (f, _) => Chaser(f), 7, 20), ("runner", (f, _) => Runner(f), 10, 11), ("spitter", Spitter, 7, 11), ("cinderling", (f, _) => Cinderling(f), 6, 11), ("slag-brute", (f, _) => SlagBrute(f), 10, 19), ("ash-wraith", (f, _) => AshWraith(f), 7, 20), ("shardling", (f, _) => Shardling(f), 6, 11), ("frost-wisp", (f, _) => FrostWisp(f), 7, 18), ("rime-hurler", (f, _) => RimeHurler(f), 10, 19), ("spark-mite", (f, _) => SparkMite(f), 6, 11), ("coil-sentry", (f, _) => CoilSentry(f), 7, 19), ("lodestone-brute", (f, _) => LodestoneBrute(f), 9, 19), ("puffball", (f, _) => Puffball(f), 6, 11), ("thornvine", (f, _) => Thornvine(f), 8, 19), ("husk", (f, _) => Husk(f), 7, 20)];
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

        const string Colossus = "cinder-colossus";
        const int ColossusX = 21, ColossusY = 35;
        Canvas? stand = null;
        for (var f = 0; f < SpriteNames.EnemyFrames; f++)
        {
            var canvas = Finished(CinderColossus(f == 1 ? Pose.Swell : Pose.Rest));
            stand ??= canvas;
            yield return new Sprite(SpriteNames.Enemy(Colossus, f), canvas, ColossusX, ColossusY);
        }

        yield return new Sprite(SpriteNames.EnemyHit(Colossus), stand!.Flash(Palette.Outline), ColossusX, ColossusY);
        yield return new Sprite(SpriteNames.EnemyWindup(Colossus), Finished(CinderColossus(Pose.Rear)), ColossusX, ColossusY);
        yield return new Sprite(SpriteNames.EnemyDead(Colossus), Finished(CinderColossus(Pose.Fallen)), ColossusX, ColossusY);

        const string Lich = "rime-lich";
        const int LichX = 18, LichY = 37;
        Canvas? hover = null;
        for (var f = 0; f < SpriteNames.EnemyFrames; f++)
        {
            var canvas = Finished(RimeLich(f == 1 ? Pose.Swell : Pose.Rest));
            hover ??= canvas;
            yield return new Sprite(SpriteNames.Enemy(Lich, f), canvas, LichX, LichY);
        }

        yield return new Sprite(SpriteNames.EnemyHit(Lich), hover!.Flash(Palette.Outline), LichX, LichY);
        yield return new Sprite(SpriteNames.EnemyWindup(Lich), Finished(RimeLich(Pose.Rear)), LichX, LichY);
        yield return new Sprite(SpriteNames.EnemyDead(Lich), Finished(RimeLich(Pose.Fallen)), LichX, LichY);

        const string Engine = "tempest-engine";
        const int EngineX = 22, EngineY = 39;
        Canvas? idle = null;
        for (var f = 0; f < SpriteNames.EnemyFrames; f++)
        {
            var canvas = Finished(TempestEngine(f == 1 ? Pose.Swell : Pose.Rest));
            idle ??= canvas;
            yield return new Sprite(SpriteNames.Enemy(Engine, f), canvas, EngineX, EngineY);
        }

        yield return new Sprite(SpriteNames.EnemyHit(Engine), idle!.Flash(Palette.Outline), EngineX, EngineY);
        yield return new Sprite(SpriteNames.EnemyWindup(Engine), Finished(TempestEngine(Pose.Rear)), EngineX, EngineY);
        yield return new Sprite(SpriteNames.EnemyDead(Engine), Finished(TempestEngine(Pose.Fallen)), EngineX, EngineY);

        const string Bloom = "carrion-bloom";
        const int BloomX = 24, BloomY = 42;
        Canvas? breathe = null;
        for (var f = 0; f < SpriteNames.EnemyFrames; f++)
        {
            var canvas = Finished(CarrionBloom(f == 1 ? Pose.Swell : Pose.Rest));
            breathe ??= canvas;
            yield return new Sprite(SpriteNames.Enemy(Bloom, f), canvas, BloomX, BloomY);
        }

        yield return new Sprite(SpriteNames.EnemyHit(Bloom), breathe!.Flash(Palette.Outline), BloomX, BloomY);
        yield return new Sprite(SpriteNames.EnemyWindup(Bloom), Finished(CarrionBloom(Pose.Rear)), BloomX, BloomY);
        yield return new Sprite(SpriteNames.EnemyDead(Bloom), Finished(CarrionBloom(Pose.Fallen)), BloomX, BloomY);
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

    /// <summary>
    /// The Cinder Colossus, 44x36, facing right: a hunched mass of grey stone bound in rusted iron, two
    /// chimneys smoking on its back, a small head sunk low in front with ember eyes, huge arms hanging to
    /// fists on the ground, and a furnace grate in its belly glowing through the bars. Rearing, it lifts
    /// its fists over its head and its furnace blazes; fallen, it lies in a heap, the furnace gone dark.
    /// </summary>
    private static Canvas CinderColossus(Pose pose)
    {
        var c = new Canvas(44, 36);
        var (lift, heat, fallen, rear) = pose switch
        {
            Pose.Swell => (-1, 0.12, false, false),
            Pose.Rear => (-2, 0.3, false, true),
            Pose.Fallen => (9, -0.5, true, false),
            _ => (0, 0.0, false, false),
        };

        // A thick stone limb: balls packed along it, from shoulder to fist.
        void Limb((double X, double Y) from, (double X, double Y) to, double radius, double bias)
        {
            var steps = (int)Math.Ceiling(Math.Max(Math.Abs(to.X - from.X), Math.Abs(to.Y - from.Y)));
            for (var i = 0; i <= steps; i++)
            {
                var t = steps == 0 ? 0 : (double)i / steps;
                c.Ball(from.X + ((to.X - from.X) * t), from.Y + ((to.Y - from.Y) * t), radius, radius * 1.1, Palette.Stone, ambient: 0.1, bias: bias);
            }
        }

        // The far arm behind the body: hanging to a fist on the ground, or raised overhead as it rears.
        var (farElbow, farFist) = fallen ? ((8.0, 30.0), (4.0, 32.0)) : rear ? ((9.0, 10.0), (8.0, 4.0)) : ((10.0, 22.0), (9.0, 30.0));
        Limb((14, 14 + lift), farElbow, 2.6, -0.2);
        Limb(farElbow, farFist, 2.8, -0.18);
        c.Ball(farFist.Item1, farFist.Item2, 3.8, 3.2, Palette.Stone, ambient: 0.08, bias: -0.14);

        // Stumpy legs, the far one darker.
        if (!fallen)
        {
            c.Ball(15, 30, 3.8, 5, Palette.Stone, ambient: 0.06, bias: -0.16);
            c.Ball(24, 30, 4.2, 5.2, Palette.Stone, ambient: 0.12, bias: -0.04);
            c.Line(11, 35, 18, 35, Palette.Stone[1]);
            c.Line(20, 35, 28, 35, Palette.Stone[2]);
        }

        // Chimneys on its back, rusted iron, embers smouldering in their mouths.
        foreach (var (x, top) in (ReadOnlySpan<(int, int)>)[(10, 4), (15, 2)])
        {
            c.Cone(x, top + lift, top + lift + 7, 1.4, 2.2, Palette.Rust, ambient: 0.06, bias: -0.3);
            c.Set(x, top + lift, fallen ? Palette.Night[2] : Palette.Fire[4]);
        }

        // The hunched body of stone, heaviest at the shoulders.
        c.Ball(20, 18 + lift, 13, fallen ? 7.5 : 11, Palette.Stone, ambient: 0.12, bias: -0.06);

        // Iron bands across it, riveted.
        foreach (var dy in (ReadOnlySpan<int>)[-5, 3])
        {
            for (var x = 9; x <= 31; x++)
            {
                var y = 18 + lift + dy + ((x - 20) / 8);
                if (c.Filled(x, y))
                {
                    c.Put(x, y, Palette.Rust, x % 5 == 0 ? 0.6 : 0.3);
                }
            }
        }

        // Glowing seams cracked through the stone.
        if (!fallen)
        {
            c.Line(10, 12 + lift, 13, 15 + lift, Palette.Fire[2 + (pose == Pose.Swell ? 1 : 0)]);
            c.Line(13, 15 + lift, 11, 19 + lift, Palette.Fire[2]);
            c.Line(22, 10 + lift, 24, 12 + lift, Palette.Fire[1]);
        }

        // The furnace in its belly: a dark mouth, coals glowing in it behind the grate, blazing as it rears.
        c.Ball(20, 21 + lift, 4.6, 4, Palette.Night, ambient: 0.1, bias: -0.2);
        c.Ball(20, 22 + lift, 3.6, 2.6, Palette.Fire, ambient: 0.35 + heat, bias: -0.25 + (heat * 2) + (fallen ? -0.4 : 0));
        foreach (var x in (ReadOnlySpan<int>)[18, 20, 22])
        {
            c.Line(x, 18 + lift, x, 24 + lift, Palette.Stone[1]);
        }

        // The small head, sunk low between the shoulders, with a brow of iron and ember eyes.
        var (hx, hy) = fallen ? (33, 28) : (31, 10 + lift);
        c.Ball(hx, hy, 4.2, 3.6, Palette.Stone, ambient: 0.16, bias: 0.04);
        c.Line(hx - 3, hy - 2, hx + 3, hy - 2, Palette.Rust[1]);
        c.Set(hx + 1, hy, fallen ? Palette.Night[2] : Palette.Fire[6]);
        c.Set(hx + 3, hy, fallen ? Palette.Night[2] : Palette.Fire[5]);
        if (rear)
        {
            c.Line(hx + 1, hy + 2, hx + 3, hy + 2, Palette.Fire[5]);
        }

        // The near arm over the body: a massive arm down to a fist on the ground, or raised as it rears.
        var shoulder = (X: 26.0, Y: 13.0 + lift);
        var (elbow, fist) = fallen ? ((36.0, 30.0), (40.0, 32.0)) : rear ? ((33.0, 9.0), (36.0, 4.0)) : ((33.0, 21.0), (36.0, 30.0));
        Limb(shoulder, elbow, 3, 0.02);
        Limb(elbow, fist, 3.2, 0.04);
        c.Ball(shoulder.X, shoulder.Y, 4.4, 4, Palette.Stone, ambient: 0.18, bias: 0.06);
        c.Ball(fist.Item1, fist.Item2, 4.4, 3.8, Palette.Stone, ambient: 0.16, bias: 0.06);
        c.Put((int)fist.Item1 - 1, (int)fist.Item2 - 3, Palette.Rust, 0.4);
        c.Put((int)fist.Item1 + 1, (int)fist.Item2 - 3, Palette.Rust, 0.4);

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

    private static Canvas Cinderling(int frame)
    {
        var c = new Canvas(13, 12);
        var step = frame == 0 ? 1 : -1;

        // Four spindly legs skittering in pairs, the far ones darker.
        Limb(c, (4, 8), (2 + step, 7), (1 + step, 11), Palette.Cinder[1]);
        Limb(c, (7, 8), (9 - step, 7), (10 - step, 11), Palette.Cinder[1]);

        // A hunched charcoal body, split by cracks that glow from inside.
        c.Ball(5.8, 7, 3.8, 2.8, Palette.Cinder, ambient: 0.12, bias: -0.08);
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(4, 6), (5, 7), (6, 7), (7, 8), (3, 8)])
        {
            c.Set(x, y, Palette.Fire[x == 5 || x == 6 ? 5 : 3]);
        }

        Limb(c, (5, 9), (3 - step, 8), (2 - step, 11), Palette.Cinder[2]);
        Limb(c, (8, 9), (10 + step, 8), (11 + step, 11), Palette.Cinder[2]);

        // The head thrust forward, two white-hot eyes, and a crest of flame licking back off it.
        c.Ball(9.5, 5.6, 2.2, 2, Palette.Cinder, ambient: 0.14, bias: -0.02);
        c.Set(10, 5, Palette.Fire[6]);
        c.Set(11, 5, Palette.Fire[5]);
        foreach (var (x, top, tone) in (ReadOnlySpan<(int, int, int)>)[(8, 1 + frame, 3), (9, 2 - frame, 4), (7, 3, 3), (6, 4 - frame, 2)])
        {
            c.Line(x, top, x, 4, Palette.Fire[tone]);
            c.Set(x, top, Palette.Fire[tone + 2]);
        }

        return c;
    }

    private static Canvas SlagBrute(int frame)
    {
        var c = new Canvas(21, 20);
        var bob = frame == 1 ? 1 : 0;

        // Stumpy legs planted wide, stepping in turn.
        c.Rect(5, 15, 3, 4 + bob, Palette.Cinder[1]);
        c.Rect(11, 15 + bob, 3, 4 - bob, Palette.Cinder[2]);

        // A hunched hulk of cooled slag, its seams still molten, a furnace glowing in its belly.
        c.Ball(9.5, 10 + bob, 7, 6.4, Palette.Cinder, ambient: 0.12, bias: -0.04);
        c.Ball(10.5, 12 + bob, 2.6, 2.2, Palette.Fire, ambient: 0.5, bias: 0.25);
        foreach (var (x0, y0, x1, y1) in (ReadOnlySpan<(int, int, int, int)>)[(5, 7, 8, 11), (13, 6, 15, 9), (7, 14, 9, 15), (4, 11, 5, 13)])
        {
            c.Line(x0, y0 + bob, x1, y1 + bob, Palette.Fire[3]);
        }

        // A small head sunk between the shoulders, two ember eyes.
        c.Ball(13, 4.6 + bob, 2.8, 2.4, Palette.Cinder, ambient: 0.14, bias: 0.04);
        c.Set(14, 4 + bob, Palette.Fire[6]);
        c.Set(15, 4 + bob, Palette.Fire[4]);

        // The far arm hanging, the near one raised, a glob of molten slag hefted in its fist.
        c.Line(4, 9 + bob, 2, 15 + bob, Palette.Cinder[2]);
        c.Ball(2, 15.5 + bob, 1.6, 1.4, Palette.Cinder, ambient: 0.2);
        c.Line(15, 9 + bob, 17, 5 - bob, Palette.Cinder[3]);
        c.Ball(17.5, 3.4 - bob, 2.2, 2.2, Palette.Fire, ambient: 0.55, bias: 0.2);

        return c;
    }

    private static Canvas AshWraith(int frame)
    {
        var c = new Canvas(15, 21);
        var bob = frame == 1 ? -1 : 0;

        // A shroud of pale ash with no feet beneath it, crumbling at the hem into drifting flakes.
        c.Cone(7, 6 + bob, 16 + bob, 2.6, 5.2, Palette.Cinder, ambient: 0.3, bias: 0.1);
        for (var x = 2; x <= 12; x += 2)
        {
            var length = 1 + ((x + frame) % 3);
            c.Line(x, 17 + bob, x + ((x / 2) % 2 == frame ? 1 : 0), 17 + length + bob, Palette.Cinder[x < 7 ? 4 : 3]);
        }

        c.Set(3 + frame, 20, Palette.Cinder[5]);
        c.Set(11 - frame, 19, Palette.Cinder[4]);

        // A cowl over a hollow face, two ember eyes in the dark.
        c.Ball(7.5, 4.6 + bob, 3.4, 3.4, Palette.Cinder, ambient: 0.3, bias: 0.12);
        c.Ball(8.5, 5.2 + bob, 1.8, 1.8, Palette.Cinder, ambient: 0, bias: -0.6);
        c.Set(8, 5 + bob, Palette.Fire[5]);
        c.Set(10, 5 + bob, Palette.Fire[4]);

        // The smouldering heart showing through the shroud, and the arms held out from it.
        c.Ball(7.5, 11 + bob, 1.8, 2.2, Palette.Fire, ambient: 0.5, bias: 0.2 + (frame * 0.1));
        c.Line(3, 10 + bob, 1, 13 + bob, Palette.Cinder[4]);
        c.Line(11, 10 + bob, 13, 12 + bob - frame, Palette.Cinder[5]);

        return c;
    }

    /// <summary>
    /// The Rime Lich, 38x38, facing right: a gaunt skeleton hovering in tattered robes of deep blue that fray
    /// into wisps of frost, a skull under a crown of ice shards with cold eyes burning in it, a bony hand
    /// reaching out in front and a staff of ice held behind, a frozen crystal at its head. Rearing, it lifts
    /// both arms high and the crystal and its eyes blaze; fallen, it lies in a heap of robes, the crown
    /// broken off beside it and the crystal dark.
    /// </summary>
    private static Canvas RimeLich(Pose pose)
    {
        var c = new Canvas(38, 38);
        var rear = pose == Pose.Rear;
        var (lift, glow) = pose switch
        {
            Pose.Swell => (-1, 0.1),
            Pose.Rear => (-2, 0.3),
            _ => (0, 0.0),
        };

        if (pose == Pose.Fallen)
        {
            // A heap of robes, a skull lolling out of it, the crown and the staff broken beside it.
            c.Ball(18, 31, 13, 5, Palette.Robe, ambient: 0.08, bias: -0.1);
            c.Ball(12, 30, 6, 3.4, Palette.Night, ambient: 0.1, bias: -0.05);
            c.Line(2, 35, 30, 33, Palette.Frost[2]);
            c.Ball(31.5, 32.5, 2, 2, Palette.Frost, ambient: 0.1, bias: -0.3);
            c.Ball(26, 29, 3.4, 3, Palette.Bone, ambient: 0.2, bias: -0.1);
            c.Set(27, 29, Palette.Night[0]);
            c.Set(25, 29, Palette.Night[0]);
            foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(33, 28), (35, 29), (34, 26)])
            {
                c.Line(x, y, x, y + 3, Palette.Frost[3]);
            }

            return c;
        }

        // The staff of ice behind it, a crystal frozen at its head, blazing as it rears.
        var (staffX, staffTop) = rear ? (8, 2) : (6, 6 + lift);
        c.Line(staffX, staffTop + 4, staffX + 1, 36, Palette.Frost[2]);
        c.Line(staffX + 1, staffTop + 4, staffX + 2, 36, Palette.Frost[1]);
        c.Polygon([(staffX - 2.5, staffTop + 3.5), (staffX + 0.5, staffTop - 2), (staffX + 3.5, staffTop + 3.5), (staffX + 0.5, staffTop + 6)], Palette.Frost, (x, y) => 0.55 + glow + ((staffX - x) * 0.06));
        c.Set(staffX, staffTop + 2, Palette.Frost[5]);

        // The far arm, holding the staff.
        c.Line(12, 14 + lift, staffX + 2, rear ? 10 : 18 + lift, Palette.Bone[1]);

        // The robes: a tall cone of deep blue hanging from bony shoulders, fraying into wisps of frost.
        c.Cone(18, 11 + lift, 31 + lift, 4, 9, Palette.Robe, ambient: 0.1, bias: -0.06 + (glow / 2));
        for (var x = 10; x <= 26; x += 2)
        {
            var length = 2 + ((x + (pose == Pose.Swell ? 1 : 0)) % 4);
            c.Line(x, 31 + lift, x + ((x / 2) % 2 == 0 ? 1 : -1), 31 + lift + length, Palette.Frost[x < 18 ? 2 : 3]);
        }

        // A hood draped back off the skull, and a sash of frost down the robe.
        c.Ball(19, 10 + lift, 5.2, 4.8, Palette.Robe, ambient: 0.1, bias: -0.1);
        c.Line(19, 15 + lift, 17, 30 + lift, Palette.Frost[2]);
        c.Line(20, 15 + lift, 18, 30 + lift, Palette.Frost[3]);

        // The skull, bone-white, cold light burning in the sockets.
        c.Ball(21, 10 + lift, 3.6, 3.6, Palette.Bone, ambient: 0.25, bias: 0.05);
        c.Set(22, 10 + lift, Palette.Frost[rear ? 5 : 4]);
        c.Set(24, 10 + lift, Palette.Frost[rear ? 5 : 4]);
        c.Set(23, 13 + lift, Palette.Night[1]);
        c.Line(21, 13 + lift, 24, 13 + lift, Palette.Bone[1]);

        // The crown of ice: jagged shards standing up round the brow.
        foreach (var (x, height) in (ReadOnlySpan<(int, int)>)[(17, 3), (19, 5), (21, 4), (23, 6), (25, 3)])
        {
            c.Line(x, 6 + lift - height, x, 6 + lift, Palette.Frost[4]);
            c.Set(x, 6 + lift - height, Palette.Frost[5]);
        }

        // The near arm: a bony hand reaching out, or flung up as it rears.
        var (elbow, hand) = rear ? ((27, 8), (29, 2)) : ((26, 17 + lift), (31, 18 + lift));
        c.Line(23, 15 + lift, elbow.Item1, elbow.Item2, Palette.Bone[2]);
        c.Line(elbow.Item1, elbow.Item2, hand.Item1, hand.Item2, Palette.Bone[3]);
        foreach (var dx in (ReadOnlySpan<int>)[-1, 0, 1])
        {
            c.Set(hand.Item1 + dx + 1, hand.Item2 + (rear ? -1 : dx), Palette.Bone[3]);
        }

        if (rear || pose == Pose.Swell)
        {
            // Frost gathering round the reaching hand.
            c.Put(hand.Item1 + 2, hand.Item2 - 1, Palette.Frost, 0.9);
            c.Put(hand.Item1 + 3, hand.Item2 + 1, Palette.Frost, 0.8);
        }

        return c;
    }

    /// <summary>A skittering shard of living ice, 13x12, facing right: a jagged crystal body on four blade legs, one cold eye.</summary>
    private static Canvas Shardling(int frame)
    {
        var c = new Canvas(13, 12);
        var step = frame == 0 ? 1 : -1;

        Limb(c, (4, 8), (2 + step, 8), (1 + step, 11), Palette.Frost[1]);
        Limb(c, (7, 8), (9 - step, 8), (10 - step, 11), Palette.Frost[1]);

        // A jagged crystal body, leaning into its skate, lit on its top-left faces.
        c.Polygon([(1.5, 7.5), (4, 2.5), (6.5, 4), (8, 1), (11.5, 6.5), (9, 9.5), (3, 9.5)], Palette.Frost, (x, y) => 0.75 - (x * 0.03) - (y * 0.05));
        c.Line(4, 3, 6, 8, Palette.Frost[2]);
        c.Line(8, 2, 9, 7, Palette.Frost[2]);

        Limb(c, (5, 9), (3 - step, 9), (2 - step, 11), Palette.Frost[2]);
        Limb(c, (8, 9), (10 + step, 9), (11 + step, 11), Palette.Frost[2]);

        c.Set(10, 5, Palette.Night[0]);
        c.Set(10, 4, Palette.Frost[5]);
        return c;
    }

    /// <summary>A drifting flame of pale frost, 15x19, facing right: no feet, a burning-cold core showing through, wisps trailing off it.</summary>
    private static Canvas FrostWisp(int frame)
    {
        var c = new Canvas(15, 19);
        var bob = frame == 1 ? -1 : 0;

        // A tall tongue of frost, tapering up to a flickering tip, trailing wisps below.
        c.Cone(7, 2 + bob, 14 + bob, 0.8, 5, Palette.Frost, ambient: 0.35, bias: 0.05);
        c.Line(7 + frame, 1 + bob, 7, 3 + bob, Palette.Frost[4]);
        for (var x = 3; x <= 11; x += 2)
        {
            var length = 1 + ((x + frame) % 3);
            c.Line(x, 15 + bob, x + ((x / 2) % 2 == frame ? 1 : -1), 15 + length + bob, Palette.Frost[x < 7 ? 3 : 2]);
        }

        // The core, white-cold, and two dark eyes above it.
        c.Ball(7.5, 10 + bob, 2, 2.4, Palette.Frost, ambient: 0.8, bias: 0.3);
        c.Set(8, 6 + bob, Palette.Night[0]);
        c.Set(10, 6 + bob, Palette.Night[0]);
        return c;
    }

    /// <summary>A hunched hulk of frost-rimed stone, 21x20, facing right, a boulder of ice hefted over its head in both fists.</summary>
    private static Canvas RimeHurler(int frame)
    {
        var c = new Canvas(21, 20);
        var bob = frame == 1 ? 1 : 0;

        c.Rect(5, 15, 3, 4 + bob, Palette.Stone[1]);
        c.Rect(11, 15 + bob, 3, 4 - bob, Palette.Stone[2]);

        // The hunched body, rimed in frost across the shoulders.
        c.Ball(9.5, 11 + bob, 7, 5.8, Palette.Stone, ambient: 0.12, bias: -0.04);
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(5, 6), (7, 5), (9, 5), (11, 5), (13, 6), (4, 8)])
        {
            c.Put(x, y + bob, Palette.Frost, 0.8);
        }

        // A small head thrust forward, two cold eyes.
        c.Ball(15, 9 + bob, 2.6, 2.4, Palette.Stone, ambient: 0.14, bias: 0.04);
        c.Set(16, 9 + bob, Palette.Frost[5]);
        c.Set(17, 9 + bob, Palette.Frost[4]);

        // Both arms raised, a boulder of ice hefted over its head.
        c.Line(6, 8 + bob, 7, 4 - bob, Palette.Stone[3]);
        c.Line(13, 8 + bob, 12, 4 - bob, Palette.Stone[3]);
        c.Ball(9.5, 3 - bob, 4, 2.6, Palette.Frost, ambient: 0.35, bias: 0.1);
        c.Set(8, 2 - bob, Palette.Frost[5]);
        return c;
    }

    /// <summary>A scuttling spark mite, 13x12, facing right: a beetle of blackened iron, lightning crackling in the glass bulb of its back, copper feelers tipped with sparks.</summary>
    private static Canvas SparkMite(int frame)
    {
        var c = new Canvas(13, 12);
        var step = frame == 0 ? 1 : -1;

        Limb(c, (4, 8), (3 + step, 9), (2 + step, 11), Palette.Stone[1]);
        Limb(c, (8, 8), (9 - step, 9), (10 - step, 11), Palette.Stone[1]);

        // The glass bulb of its back, lightning forking through it, banded in brass.
        c.Ball(5, 6, 4.4, 3.4, Palette.Storm, ambient: 0.2, bias: 0.05);
        c.Line(3 + frame, 4, 5, 6, Palette.Storm[5]);
        c.Line(5, 6, 4, 8 - frame, Palette.Storm[4]);
        c.Line(5, 6, 7, 5, Palette.Storm[4]);
        c.Line(1, 8, 9, 8, Palette.Gold[2]);

        // The iron head, one cold blue eye.
        c.Ball(9.5, 7.5, 2.4, 2, Palette.Stone, ambient: 0.14, bias: 0.02);
        c.Set(10, 7, Palette.Storm[5]);

        // Copper feelers, sparks at their tips.
        c.Line(9, 5, 11, 2 + frame, Palette.Rust[3]);
        c.Line(10, 6, 12, 4 - frame, Palette.Rust[2]);
        c.Set(11, 1 + frame, Palette.Storm[5]);
        c.Set(12, 3 - frame, Palette.Storm[4]);

        Limb(c, (5, 9), (4 - step, 10), (3 - step, 11), Palette.Stone[2]);
        Limb(c, (9, 9), (10 + step, 10), (11 + step, 11), Palette.Stone[2]);
        return c;
    }

    /// <summary>A coil sentry, 15x20, facing right: an iron turret on three legs, a copper coil wound up its mast to a brass ball crackling blue, one blue eye slit.</summary>
    private static Canvas CoilSentry(int frame)
    {
        var c = new Canvas(15, 20);

        // Three splayed legs, feet of brass.
        c.Line(5, 13, 2, 18, Palette.Stone[2]);
        c.Line(9, 13, 12, 18, Palette.Stone[3]);
        c.Line(7, 14, 7, 18, Palette.Stone[1]);
        foreach (var x in (ReadOnlySpan<int>)[2, 7, 12])
        {
            c.Line(x - 1, 19, x + 1, 19, Palette.Gold[1]);
        }

        // The squat iron body, riveted in brass, its eye slit glowing.
        c.Ball(7, 11, 4.6, 3.2, Palette.Stone, ambient: 0.14, bias: 0.02);
        c.Line(9, 11, 11, 11, Palette.Storm[frame == 1 ? 5 : 4]);
        c.Set(4, 10, Palette.Gold[3]);
        c.Set(7, 13, Palette.Gold[2]);

        // The copper coil wound up the mast, band on band.
        for (var y = 3; y <= 8; y++)
        {
            c.Line(5, y, 9, y, Palette.Rust[y % 2 == 0 ? 3 : 2]);
            c.Set(5, y, Palette.Rust[1]);
        }

        // The brass ball at its crown, its charge crackling.
        c.Ball(7, 1.6, 1.8, 1.6, Palette.Gold, ambient: 0.3, bias: 0.05);
        c.Set(frame == 0 ? 5 : 9, 1, Palette.Storm[4]);
        c.Set(7, 1, Palette.Storm[5]);
        return c;
    }

    /// <summary>A lodestone brute, 21x20, facing right: a hunched hulk of dark lodestone, a great copper horseshoe magnet held out before it in both fists, its tips glowing blue.</summary>
    private static Canvas LodestoneBrute(int frame)
    {
        var c = new Canvas(21, 20);
        var bob = frame == 1 ? 1 : 0;

        c.Rect(4, 15, 4, 4 + bob, Palette.Stone[1]);
        c.Rect(10, 15 + bob, 4, 4 - bob, Palette.Stone[2]);

        // The hunched body of lodestone, heaped in lumps, heaviest at the shoulders.
        c.Ball(8.5, 10 + bob, 7.4, 6, Palette.Stone, ambient: 0.06, bias: -0.24);
        c.Ball(6, 5 + bob, 3.4, 2.6, Palette.Stone, ambient: 0.08, bias: -0.18);
        c.Ball(11, 4.5 + bob, 3, 2.4, Palette.Stone, ambient: 0.08, bias: -0.16);

        // A small head sunk between the shoulders, one blue eye.
        c.Ball(13.5, 7 + bob, 2.4, 2.2, Palette.Stone, ambient: 0.1, bias: -0.14);
        c.Set(14, 7 + bob, Palette.Storm[4]);

        // The horseshoe magnet held out before it, copper, its tips blue.
        c.Rect(11, 8 + bob, 3, 9, Palette.Rust[2]);
        c.Line(11, 8 + bob, 11, 16 + bob, Palette.Rust[4]);
        c.Rect(11, 8 + bob, 7, 3, Palette.Rust[3]);
        c.Line(11, 8 + bob, 17, 8 + bob, Palette.Rust[5]);
        c.Rect(11, 14 + bob, 7, 3, Palette.Rust[2]);
        c.Line(11, 14 + bob, 17, 14 + bob, Palette.Rust[4]);
        c.Rect(18, 8 + bob, 3, 3, Palette.Storm[frame == 0 ? 4 : 5]);
        c.Rect(18, 14 + bob, 3, 3, Palette.Storm[frame == 0 ? 5 : 4]);

        // Its fist round the magnet's bend.
        c.Ball(10.5, 12 + bob, 2.4, 2.2, Palette.Stone, ambient: 0.12, bias: -0.08);
        return c;
    }

    /// <summary>
    /// The Tempest Engine, 44x40, facing right: a towering walking dynamo of iron banded in brass, a globe of
    /// lightning in its chest, a copper coil rising from each shoulder to a brass ball, smokestacks on its back,
    /// piston arms down to iron fists and short thick legs.
    /// </summary>
    private static Canvas TempestEngine(Pose pose)
    {
        var c = new Canvas(44, 40);
        var (lift, charge, rear) = pose switch
        {
            Pose.Swell => (-1, 0.1, false),
            Pose.Rear => (-2, 0.3, true),
            _ => (0, 0.0, false),
        };

        if (pose == Pose.Fallen)
        {
            // Toppled on its back, the globe cracked and dark, a coil snapped off beside it.
            c.Ball(22, 33, 15, 6, Palette.Stone, ambient: 0.1, bias: -0.08);
            c.Ball(24, 31, 5, 3.6, Palette.Storm, ambient: 0.1, bias: -0.4);
            c.Line(21, 29, 27, 33, Palette.Night[3]);
            c.Line(8, 36, 36, 36, Palette.Gold[1]);
            for (var x = 34; x <= 41; x++)
            {
                c.Set(x, 34 - ((x - 34) / 3), Palette.Rust[x % 2 == 0 ? 3 : 2]);
            }

            c.Ball(42, 31.5, 1.6, 1.6, Palette.Gold, ambient: 0.2, bias: -0.1);
            c.Ball(9, 35, 4, 3, Palette.Stone, ambient: 0.12, bias: -0.04);
            return c;
        }

        // Smokestacks on its back, embers in their mouths.
        foreach (var (x, top) in (ReadOnlySpan<(int, int)>)[(8, 7), (12, 5)])
        {
            c.Rect(x - 1, top + lift, 3, 9, Palette.Stone[1]);
            c.Set(x, top + lift, Palette.Fire[4]);
        }

        // The coils rising from its shoulders, copper band on band, a brass ball on each, crackling as it charges.
        foreach (var (x, top) in (ReadOnlySpan<(int, int)>)[(15, 0), (32, 2)])
        {
            for (var y = top + 3; y <= top + 12; y++)
            {
                c.Line(x - 2, y + lift, x + 2, y + lift, Palette.Rust[y % 2 == 0 ? 4 : 2]);
                c.Set(x - 2, y + lift, Palette.Rust[1]);
            }

            c.Ball(x, top + 1.5 + lift, 2, 1.8, Palette.Gold, ambient: 0.3, bias: 0.05);
            if (pose != Pose.Rest)
            {
                c.Set(x - 2, top + lift, Palette.Storm[5]);
                c.Set(x + 2, top - 1 + lift, Palette.Storm[4]);
            }
        }

        // Short thick legs, brass at the knee.
        c.Ball(16, 34, 4.4, 5, Palette.Stone, ambient: 0.05, bias: -0.3);
        c.Ball(27, 34, 4.8, 5.2, Palette.Stone, ambient: 0.08, bias: -0.2);
        c.Line(11, 39, 20, 39, Palette.Stone[1]);
        c.Line(22, 39, 32, 39, Palette.Stone[2]);
        c.Set(27, 32, Palette.Gold[3]);

        // The far arm behind the body: a piston down to a fist, or raised as it rears.
        var farFist = rear ? (8.0, 8.0) : (7.0, 30.0);
        c.Line(12, 16 + lift, (int)farFist.Item1, (int)farFist.Item2, Palette.Stone[2]);
        c.Ball(farFist.Item1, farFist.Item2, 4, 3.6, Palette.Stone, ambient: 0.05, bias: -0.3);

        // The barrel of its body, iron banded in brass.
        c.Ball(22, 20 + lift, 13, 11, Palette.Stone, ambient: 0.08, bias: -0.22);
        foreach (var dy in (ReadOnlySpan<int>)[-7, 8])
        {
            for (var x = 10; x <= 34; x++)
            {
                if (c.Filled(x, 20 + lift + dy))
                {
                    c.Put(x, 20 + lift + dy, Palette.Gold, x % 4 == 0 ? 0.7 : 0.45);
                }
            }
        }

        // The globe in its chest, ringed in brass, lightning forking through it, blazing as it charges.
        c.Ball(26, 20 + lift, 6.6, 6.6, Palette.Gold, ambient: 0.2, bias: 0);
        c.Ball(26, 20 + lift, 5.4, 5.4, Palette.Storm, ambient: 0.25 + charge, bias: -0.05 + charge);
        c.Line(23, 16 + lift, 26, 20 + lift, Palette.Storm[5]);
        c.Line(26, 20 + lift, 24, 24 + lift, Palette.Storm[4]);
        c.Line(26, 20 + lift, 29, 18 + lift, Palette.Storm[5]);
        c.Line(29, 18 + lift, 30, 22 + lift, Palette.Storm[4]);

        // The small head: a helm of iron with a slit of blue light.
        c.Ball(24, 8 + lift, 4, 3.4, Palette.Stone, ambient: 0.1, bias: -0.14);
        c.Line(24, 8 + lift, 27, 8 + lift, Palette.Storm[rear ? 5 : 4]);
        c.Line(21, 5 + lift, 27, 5 + lift, Palette.Gold[2]);

        // The near arm: a piston from the shoulder down to a great iron fist, or thrust up as it rears.
        var (elbow, fist) = rear ? ((38.0, 12.0), (40.0, 5.0)) : ((37.0, 22.0), (38.0, 30.0));
        c.Ball(33, 14 + lift, 4.6, 4.2, Palette.Stone, ambient: 0.1, bias: -0.12);
        c.Line(33, 14 + lift, (int)elbow.Item1, (int)elbow.Item2, Palette.Stone[4]);
        c.Line(34, 15 + lift, (int)elbow.Item1 + 1, (int)elbow.Item2 + 1, Palette.Stone[3]);
        c.Line((int)elbow.Item1, (int)elbow.Item2, (int)fist.Item1, (int)fist.Item2, Palette.Gold[3]);
        c.Ball(fist.Item1, fist.Item2, 4.4, 4, Palette.Stone, ambient: 0.1, bias: -0.1);
        c.Set((int)fist.Item1, (int)fist.Item2 - 3, Palette.Gold[3]);
        return c;
    }

    private static Canvas Puffball(int frame)
    {
        var c = new Canvas(13, 12);
        var step = frame == 0 ? 1 : 0;

        // Stubby feet waddling in turn under a swollen cap.
        c.Rect(3, 9 + step, 2, 2 - step, Palette.Moss[1]);
        c.Rect(8, 10 - step, 2, 1 + step, Palette.Moss[2]);
        c.Ball(6.5, 8.6, 3.6, 1.6, Palette.Moss, ambient: 0.25, bias: 0.1);
        c.Ball(6.2, 5.4 - (step * 0.4), 5.4, 4.6, Palette.Bile, ambient: 0.14, bias: -0.06);

        // Pale spots over the cap, and a small dark mouth toward the way it faces.
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(4, 3), (5, 3), (8, 2), (2, 6), (7, 6), (10, 5)])
        {
            c.Set(x, y - step, Palette.Bone[4]);
        }

        c.Set(9, 8, Palette.Outline);
        c.Set(10, 8, Palette.Outline);
        return c;
    }

    private static Canvas Thornvine(int frame)
    {
        var c = new Canvas(17, 20);
        var sway = frame == 1 ? 1 : 0;

        // A clump of roots gripping the ground.
        foreach (var (x0, x1) in (ReadOnlySpan<(int, int)>)[(8, 2), (8, 5), (9, 12), (9, 15), (8, 8)])
        {
            c.Line(x0, 15, x1, 19, Palette.Wood[x1 < 8 ? 2 : 3]);
        }

        // Vines knotting up from them into a stalk, two leaves spread off it.
        c.Line(7, 16, 8 + sway, 9, Palette.Moss[2]);
        c.Line(9, 16, 9 + sway, 9, Palette.Moss[3]);
        c.Line(6, 14, 10, 11, Palette.Moss[1]);
        c.Polygon([(7.5, 11), (2, 8.5), (1, 12), (5, 12.5)], Palette.Moss, (x, y) => 0.8 - (x * 0.03) - (y * 0.03));
        c.Polygon([(10, 11), (15, 8.5 + sway), (16, 12), (12, 12.5)], Palette.Moss, (x, y) => 0.55 - (x * 0.02) - (y * 0.03));

        // The bulb of a head, ringed in thorns.
        c.Ball(8.5 + sway, 5.5, 4.2, 4, Palette.Bile, ambient: 0.14, bias: -0.04);
        c.Line(8 + sway, 3, 8 + sway, 7, Palette.Moss[2]);
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(8, 0), (3, 3), (14, 3), (2, 7), (15, 7), (5, 1), (12, 1)])
        {
            c.Set(x + sway, y, Palette.Wood[4]);
        }

        c.Set(10 + sway, 4, Palette.Bile[5]);
        return c;
    }

    private static Canvas Husk(int frame)
    {
        var c = new Canvas(15, 21);
        var step = frame == 0 ? 1 : -1;

        // Bone-thin legs shambling in turn under a rag of a loincloth.
        Limb(c, (6, 13), (5 + step, 16), (5 + step, 20), Palette.Bone[1]);
        Limb(c, (8, 13), (9 - step, 16), (9 - step, 20), Palette.Bone[2]);
        c.Rect(5, 12, 5, 3, Palette.Wood[2]);

        // A hunched torso of grey skin over ribs, moss grown over the shoulders.
        c.Ball(7, 9, 3.6, 3.8, Palette.Grave, ambient: 0.2, bias: 0.04);
        c.Line(6, 9, 9, 9, Palette.Grave[1]);
        c.Line(6, 11, 9, 11, Palette.Grave[1]);
        c.Ball(7, 6.6, 5, 2.2, Palette.Moss, ambient: 0.22, bias: 0.12);

        // Arms hanging past the knees, the far one darker.
        c.Line(3, 7, 2, 15 + (frame == 0 ? 0 : 1), Palette.Bone[1]);
        c.Line(11, 7, 12, 15 + (frame == 0 ? 1 : 0), Palette.Bone[2]);

        // A skull of a head thrust forward, its sockets glowing bile-green, toadstools sprouting from it.
        c.Ball(8.4, 3.6, 2.8, 2.8, Palette.Grave, ambient: 0.25, bias: 0.12);
        c.Set(9, 3, Palette.Bile[5]);
        c.Set(11, 3, Palette.Bile[5]);
        c.Set(10, 5, Palette.Outline);
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(6, 0), (2, 4), (12, 5)])
        {
            c.Set(x, y, Palette.Wood[4]);
            c.Set(x + 1, y, Palette.Wood[3]);
            c.Set(x, y + 1, Palette.Bone[2]);
        }

        return c;
    }

    /// <summary>
    /// The Carrion Bloom, 48x44, facing right: a tangle of roots spread over the ground, a thick stalk, and a
    /// huge rotting flower of five spotted petals half open round a hollow heart of violet light ringed with
    /// teeth of bone, vines drooping from under its petals. Swelling, the heart glows brighter; rearing, the
    /// petals fling wide and the heart blazes; fallen, the petals droop shut over a dark heart.
    /// </summary>
    private static Canvas CarrionBloom(Pose pose)
    {
        var c = new Canvas(48, 44);
        var (open, glow) = pose switch
        {
            Pose.Swell => (1.0, 0.15),
            Pose.Rear => (3.0, 0.35),
            Pose.Fallen => (-3.0, -1.0),
            _ => (0.0, 0.0),
        };

        // Roots spread over the ground.
        foreach (var (x0, x1, y1) in (ReadOnlySpan<(int, int, int)>)[(22, 3, 42), (22, 10, 43), (24, 18, 43), (25, 31, 43), (26, 38, 43), (26, 45, 41), (21, 1, 38), (27, 47, 37)])
        {
            c.Line(x0, 33, x1, y1, Palette.Wood[x1 < 24 ? 2 : 3]);
            c.Line(x0 + 1, 33, x1 + 1, y1, Palette.Wood[1]);
        }

        // A thick stalk, and vines drooping off it.
        c.Cone(24, 26, 36, 4, 6, Palette.Moss, ambient: 0.15, bias: -0.05);
        foreach (var (x, top, length) in (ReadOnlySpan<(int, int, int)>)[(7, 18, 12), (10, 22, 9), (40, 18, 13), (37, 23, 8)])
        {
            c.Line(x, top, x - 1, top + length, Palette.Moss[x < 24 ? 3 : 2]);
            c.Set(x - 1, top + length + 1, Palette.Bile[3]);
        }

        if (pose == Pose.Fallen)
        {
            // Petals drooped shut in a wilted heap over the stalk.
            c.Ball(24, 28, 17, 8, Palette.Bile, ambient: 0.05, bias: -0.3);
            c.Ball(18, 30, 8, 5, Palette.Moss, ambient: 0.1, bias: -0.1);
            c.Ball(31, 31, 8, 4.4, Palette.Moss, ambient: 0.05, bias: -0.2);
            foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(14, 25), (22, 23), (30, 26), (35, 28), (19, 31)])
            {
                c.Set(x, y, Palette.Wood[1]);
            }

            c.Set(24, 29, Palette.Grave[1]);
            return c;
        }

        // The back petals, then the hollow heart, then the front petals over it, spotted with rot.
        c.Polygon([(24, 2 - open), (18, 9), (24, 16), (30, 9)], Palette.Bile, (x, y) => 0.9 - (x * 0.008) - (y * 0.02));
        c.Polygon([(9 - open, 6), (6 - open, 16), (15, 22), (19, 12)], Palette.Bile, (x, y) => 1.0 - (x * 0.01) - (y * 0.02));
        c.Polygon([(39 + open, 6), (42 + open, 16), (33, 22), (29, 12)], Palette.Bile, (x, y) => 0.7 - (x * 0.006) - (y * 0.015));
        c.Ball(24, 16, 6 + open, 5.4 + (open / 2), Palette.Arcane, ambient: 0, bias: -0.6 + glow);
        c.Ball(24, 16.5, 2.2, 1.8, Palette.Arcane, ambient: 0.3 + glow, bias: 0.1 + glow);
        foreach (var (x, y, length) in (ReadOnlySpan<(int, int, int)>)[(20, 11, 2), (22, 11, 3), (24, 11, 2), (26, 11, 3), (28, 11, 2), (21, 21, -2), (24, 21, -3), (27, 21, -2)])
        {
            c.Line(x, y, x, y + length, Palette.Bone[length > 0 ? 3 : 2]);
        }

        c.Polygon([(8 - open, 18), (12, 30), (22, 30), (21, 20)], Palette.Bile, (x, y) => 0.95 - (x * 0.012) - (y * 0.012));
        c.Polygon([(40 + open, 18), (36, 30), (26, 30), (27, 20)], Palette.Bile, (x, y) => 0.75 - (x * 0.008) - (y * 0.012));
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(12, 22), (15, 26), (18, 23), (32, 23), (35, 26), (30, 27), (10, 10), (13, 14), (37, 11), (34, 15), (24, 5)])
        {
            c.Set(x, y, Palette.Wood[1]);
            c.Set(x + 1, y, Palette.Wood[2]);
        }

        // Spores drifting up off it.
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(6, 3), (42, 2), (3, 12), (45, 10)])
        {
            c.Set(x, y - (int)open, Palette.Bile[4]);
        }

        return c;
    }

    /// <summary>A two-segment limb from the body up to a raised joint and down to the ground, one pixel wide.</summary>
    private static void Limb(Canvas c, (int X, int Y) root, (int X, int Y) joint, (int X, int Y) end, Rgba32 color)
    {
        c.Line(root.X, root.Y, joint.X, joint.Y, color);
        c.Line(joint.X, joint.Y, end.X, end.Y, color);
    }
}
