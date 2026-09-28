using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How a fight looks: each enemy facing the Wizard, walking, flashing as it is hit, squashing and
/// glowing through its attack's Telegraph with the line it will strike along, stretched as it rushes
/// with dust kicked up behind, and alight while it burns, shedding embers and smoke; the ring of
/// sigils where one is about to spawn, sized to its body, glinting as it rises from it; the Shots with
/// their glow, dripping bile, and their splash where they end; a slain enemy's blast in its Telegraph's
/// color. A Boss rears in its own frame through a Telegraph, shows the spokes of the ring of Shots it
/// winds up to (the gap among them left open), and lies fallen a while when slain; its Lobs arc through
/// the air over a ring on the ground where they will land, and splash there. A Boss that descends
/// drops through its Boss Intro on a thread of silk over its sigils, lands in a cloud of dust and rears
/// with a roar; one that emerges glows up through its sigils, bursts out of the floor in fire and rubble
/// and rears with a roar; one that gathers condenses out of a swirl of frost and mist over its sigils and
/// rears with a roar; one unearthed shows as the sand drains away into its sigils, then bursts up out of
/// it. A charging body slams into a wall in a ring of dust and chips, and one stunned sags and sways,
/// sparks circling over it. A buried body shows only its back, or nothing, and a wake of sand, bursting up
/// in a spray of it; a Boss about to erupt shows a ring of cracks. One winding up a Wall shows the line of
/// it, its gap left open; one fading thins away and vanishes in a puff of sand; one fallen to rise again
/// lies in its own frame, stirring as it rises. One struck down is hammered out of a storm of bolts onto its sigils,
/// lands in a last great bolt, white-hot, and rears with a roar. A body dragging the Wizard toward it draws a line
/// of marching sparks from the Wizard to it, a body shocked spits sparks, and a Lob of Sparks falls as a bolt of
/// lightning onto its ring. Presentation only.
/// </summary>
internal sealed class EnemyView
{
    private const int RiseTicks = 15;
    private const int LineReach = 64;
    private const int Sub = Position.SubCells;

    // How high over its feet a slain enemy bursts, how far its blast reaches, in Cells, and its Light
    // Flash, kept dim and short so it never washes out the Shots and enemies round it.
    private const int Torso = 6;
    private const int KillBlast = 16;
    private const int KillPeak = 300;
    private const int KillLight = 28;

    // How long a fallen Boss lies before it sinks away, and how long it sinks.
    private const int FallenTicks = EncounterSystem.BossFallTicks - SinkTicks;
    private const int SinkTicks = 20;

    // Ticks of a hit's flash that show the white frame; the squash runs its whole length.
    private const int FlashShown = 3;

    // The spokes of a ring about to burst: how far past the body they start, how long they are.
    private const int SpokeGap = 4;
    private const int SpokeLength = 26;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();
    private static readonly QueryDescription Burning = new QueryDescription().WithAll<Health, Position>();
    private static readonly QueryDescription Shots = new QueryDescription().WithAll<Shot, Position>();
    private static readonly Rgba32 SigilLight = new(170, 120, 255);

    // The hot pink light of everything an enemy fires (Palette.Threat in the Art Scripts) and of the ring
    // where a Lob will land: a hue no Spell uses, so enemy fire never reads as the Wizard's.
    private static readonly Rgba32 Threat = new(255, 60, 120);
    private static readonly Rgba32 Silk = new(214, 210, 228);
    private static readonly Rgba32 SilkShade = new(14, 10, 22);

    // Rows from a Boss's feet to the top of its body, where its thread is tied, and how fast a snapped thread whips up.
    private const int Crown = 26;
    private const int Whip = 14;

    // Ticks a landed Boss squashes, and an emerging one takes to burst up to its full height.
    private const int LandSquash = 8;
    private const int EmergeTicks = 8;

    // Ticks a gathering Boss takes to swell to its full size once it has formed.
    private const int GatherTicks = 12;

    // Ticks a Boss struck down shows white-hot as it lands, and how far above the ground a bolt falls from, in Cells.
    private const int StrikeFlash = 6;
    private const int BoltDrop = 90;
    private static readonly EffectLook Oil = EffectLook.Of(new Rgba32(150, 110, 60));
    private static readonly EffectLook Slag = EffectLook.Of(new Rgba32(255, 130, 50));
    private static readonly QueryDescription Lobs = new QueryDescription().WithAll<Lob, Position>();
    private static readonly Rgba32[] Flames = [Rgba32.FromRgb(0xfff6c8), Rgba32.FromRgb(0xffe07a), Rgba32.FromRgb(0xffb24a), Rgba32.FromRgb(0xf07a34), Rgba32.FromRgb(0xc8442a)];

    private readonly Registry<EnemyKindId, EnemyKind> _kinds;
    private readonly Effects _effects;
    private readonly int[][] _looks;
    private readonly EffectLook[] _blasts;
    private readonly int _spit;
    private readonly int _sigil;
    private readonly List<(int X, int Y, EnemyKindId Kind, long Tick)> _slain = [];
    private readonly List<(int Room, Position At, Rgba32 Color)> _feeders = [];
    private readonly List<(int Room, Position At)> _fed = [];

    // Each kind's frames: two walk frames, the hit flash, then the windup and fallen frames of a Boss, -1 when it has none.
    private const int Hit = 2;
    private const int Windup = 3;
    private const int Fallen = 4;

    public EnemyView(SpriteAtlas atlas, Registry<EnemyKindId, EnemyKind> kinds, Effects effects)
    {
        _kinds = kinds;
        _effects = effects;
        int Optional(string name) => atlas.Contains(name) ? atlas.IndexOf(name) : -1;
        _looks = [.. kinds.All.Select(k => (int[])[atlas.IndexOf(SpriteNames.Enemy(k.Sprite, 0)), atlas.IndexOf(SpriteNames.Enemy(k.Sprite, 1)), atlas.IndexOf(SpriteNames.EnemyHit(k.Sprite)), Optional(SpriteNames.EnemyWindup(k.Sprite)), Optional(SpriteNames.EnemyDead(k.Sprite))])];
        _blasts = [.. kinds.All.Select(k => EffectLook.Of(k.Telegraph))];
        _spit = atlas.IndexOf(SpriteNames.Spit);
        _sigil = atlas.IndexOf(SpriteNames.SpawnSigil);
    }

    /// <summary>
    /// Emits the VFX of tick <paramref name="tick"/>: a blast for every enemy slain, flames or steam where
    /// a body caught fire or was put out, a splash where a Shot ended, and what the bodies and Shots of
    /// <paramref name="world"/> shed as they burn, rush, rise and fly.
    /// </summary>
    public void Record(World world, IReadOnlyList<(BodyEvent What, int X, int Y, EnemyKindId? Kind)> events, IReadOnlyList<(ShotEnd End, int X, int Y)> ends, long tick, IReadOnlyList<(int X, int Y, MaterialId Material)>? splashes = null)
    {
        for (var i = _slain.Count - 1; i >= 0; i--)
        {
            if (tick - _slain[i].Tick >= Lying(_slain[i].Kind))
            {
                _slain.RemoveAt(i);
            }
        }

        for (var i = 0; i < events.Count; i++)
        {
            var (what, x, y, kind) = events[i];
            if (what == BodyEvent.Slain && kind is { } k)
            {
                _slain.Add((x, y, k, tick));
            }

            Body(what, x, y, kind);
        }

        for (var i = 0; i < ends.Count; i++)
        {
            var (end, x, y) = ends[i];
            Splash(end, x, y);
        }

        foreach (var (x, y, material) in splashes ?? [])
        {
            var (sx, sy) = ((x * Sub) + (Sub / 2), (y * Sub) + (Sub / 2));
            if (material == MaterialId.Spark)
            {
                _effects.Arc(EffectLook.Storm, x, y - BoltDrop, x, y, 0, 10);
                _effects.Burst(EffectLook.Storm, sx, sy, Sub, 12, 12, BurstParts.Core | BurstParts.Ring, 30, 260);
                continue;
            }

            var look = material switch
            {
                MaterialId.Fire => Slag,
                MaterialId.Ice => EffectLook.Crystal,
                _ => Oil,
            };
            _effects.Burst(look, sx, sy, Sub, 10, 12, BurstParts.Core | BurstParts.Ring, 20, 160);
            _effects.Spray(MoteKind.Debris, look, sx, sy, Sub * 2, 14, 220, 0, Turns.Whole, 28, lift: 120);
        }

        Shed(world, tick);
    }

    /// <summary>How long a slain enemy of <paramref name="kind"/> shows: a Boss lies fallen, then sinks; others burst at once.</summary>
    private int Lying(EnemyKindId kind) => _kinds[kind].IsBoss && _looks[kind.Index][Fallen] >= 0 ? FallenTicks + SinkTicks : RiseTicks;

    /// <summary>How big a body of <paramref name="kind"/> is, out of 4 for a common enemy and at most twice that: blasts and sigils grow with it.</summary>
    private int Size(EnemyKindId kind) => Math.Clamp(_kinds[kind].Radius, 4, 8);
    /// <summary>What a body throws at world Cell (x, y) when <paramref name="what"/> befalls it: a slain enemy of <paramref name="kind"/> blasts in its Telegraph's color as its glints rise, one set alight flares, one put out steams.</summary>
    internal void Body(BodyEvent what, int x, int y, EnemyKindId? kind)
    {
        var (sx, sy) = ((x * Sub) + (Sub / 2), (y * Sub) + (Sub / 2));
        switch (what)
        {
            case BodyEvent.Slain when kind is { } k:
                var size = Size(k);
                _effects.Blast(_blasts[k.Index], x, y, Torso, KillBlast * size / 4, KillPeak, KillLight * size / 4);
                _effects.Spray(MoteKind.Glint, _blasts[k.Index], sx, sy, Torso * Sub, 5 * size / 4, 60, 0, Turns.Whole, 26, lift: 90, size: 2);
                break;
            case BodyEvent.Ignited:
                _effects.Burst(EffectLook.Fire, sx, sy, Torso * Sub, 5, 10, BurstParts.Core | BurstParts.Ring, 26, 260);
                _effects.Spray(MoteKind.Flame, EffectLook.Fire, sx, sy, Sub * 2, 12, 240, 0, Turns.Whole, 18, lift: 110);
                _effects.Spray(MoteKind.Ember, EffectLook.Fire, sx, sy, Torso * Sub, 6, 90, 0, Turns.Whole, 30, lift: 80);
                break;
            case BodyEvent.Quenched:
                _effects.Spray(MoteKind.Smoke, EffectLook.Steam, sx, sy, Sub * 3, 10, 90, 0, Turns.Whole, 36, lift: 70, size: 3);
                break;
            case BodyEvent.Shocked:
                _effects.Spray(MoteKind.Spark, EffectLook.Storm, sx, sy, Torso * Sub, 8, 180, 0, Turns.Whole, 12, lift: 80);
                _effects.Burst(EffectLook.Storm, sx, sy, Torso * Sub, 4, 8, BurstParts.Core, 22, 220);
                break;
            case BodyEvent.Downed:
                _effects.Spray(MoteKind.Smoke, EffectLook.Sand, sx, sy, Sub * 2, 8, 60, 0, Turns.Whole, 36, lift: 30, size: 3);
                _effects.Spray(MoteKind.Debris, EffectLook.Sand, sx, sy, Torso * Sub, 10, 160, 0, Turns.Whole, 26, lift: 100);
                break;
        }
    }

    /// <summary>Where a Shot ended at world Cell (x, y): steam dissolving it, or a splash of bile.</summary>
    internal void Splash(ShotEnd end, int x, int y)
    {
        var (sx, sy) = ((x * Sub) + (Sub / 2), (y * Sub) + (Sub / 2));
        if (end == ShotEnd.Steam)
        {
            _effects.Spray(MoteKind.Smoke, EffectLook.Steam, sx, sy, Shot.Height * Sub, 3, 50, 0, Turns.Whole, 26, lift: 40, size: 2);
            return;
        }

        _effects.Burst(EffectLook.Bile, sx, sy, Shot.Height * Sub, 6, 10, BurstParts.Core | BurstParts.Ring, 18, 200);
        _effects.Spray(MoteKind.Debris, EffectLook.Bile, sx, sy, Shot.Height * Sub, 10, 200, 0, Turns.Whole, 26, lift: 110);
    }

    /// <summary>
    /// Queues the enemies, the Shots and their light for a frame <paramref name="blend"/> of the way to tick
    /// <paramref name="tick"/>, the Wizard at <paramref name="wizard"/>. A hit enemy squashes, and with
    /// <paramref name="flashes"/> a hit or slain one flashes white.
    /// </summary>
    public void Queue(WorldRenderer renderer, World world, Motion motion, int blend, long tick, Position wizard, bool flashes = true)
    {
        var (sprites, lights) = (renderer.Sprites, renderer.Lights);
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var healths = chunk.GetSpan<Health>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var entity = chunk.Entities[i];
                var (enemy, health) = (enemies[i], healths[i]);
                var kind = _kinds[enemy.Kind];
                var look = _looks[enemy.Kind.Index];
                var at = motion.At(entity, positions[i], blend);
                var (x, y) = (at.CellX, at.CellY);
                var flip = wizard.X < at.X;
                if (!enemy.Active)
                {
                    var grown = (kind.RiseTicks - enemy.Timer) * SpriteBatch.FullScale / kind.RiseTicks;
                    var size = Size(enemy.Kind);
                    sprites.Add(_sigil, x, y, SpriteLayer.Ground, scaleX: (128 + (grown / 2)) * size / 4, scaleY: (128 + (grown / 2)) * size / 4);
                    lights.Add(x, y - 2, (10 + (grown / 16)) * size / 4, SigilLight, 90 + (grown / 2));
                    if (kind.Arrival == Arrival.Descend)
                    {
                        Descend(sprites, lights, kind, look, enemy.Timer, x, y, flip, tick, blend);
                    }
                    else if (kind.Arrival is Arrival.Emerge or Arrival.Sprout)
                    {
                        Emerge(sprites, lights, kind, look, enemy.Timer, x, y, flip, tick);
                    }
                    else if (kind.Arrival == Arrival.Gather)
                    {
                        Gather(sprites, lights, kind, look, enemy.Timer, x, y, flip, tick);
                    }
                    else if (kind.Arrival == Arrival.Unearth)
                    {
                        Emerge(sprites, lights, kind, look, enemy.Timer, x, y, flip, tick);
                    }
                    else if (kind.Arrival == Arrival.Strike)
                    {
                        Strike(sprites, lights, kind, look, enemy.Timer, x, y, flip, tick);
                    }
                    else if (enemy.Timer < RiseTicks)
                    {
                        sprites.Add(look[2], x, y, flip, scaleY: (RiseTicks - enemy.Timer) * SpriteBatch.FullScale / RiseTicks);
                    }

                    continue;
                }

                if (kind.Brain.Hidden(enemy) || (kind.Brain.Buried(enemy) && (kind.IsBoss || look[Fallen] < 0)))
                {
                    continue;
                }

                if (kind.Brain.Buried(enemy) || kind.Brain.Downed(enemy))
                {
                    // Only its back shows above the sand, or it lies in a heap, stirring as it is about to rise.
                    var stir = kind.Brain.Downed(enemy) && enemy.Timer < 30 && (tick & 2) == 0 ? 1 : 0;
                    sprites.Add(look[Fallen], x + stir, y, flip);
                    continue;
                }

                // The white flash shows only the first ticks of a hit, so a body hit again and again still reads.
                var flashing = health.Flash > Health.FlashTicks - FlashShown && flashes;
                var frame = look[flashing ? Hit : (int)(((tick / 10) + entity.Id) % 2)];
                var windup = kind.Brain.Telegraph(enemy);
                if (windup >= 0 && look[Windup] >= 0 && !flashing)
                {
                    frame = look[Windup];
                }

                if (windup >= 0)
                {
                    // Squat and tremble, glowing brighter toward the strike.
                    var shake = (tick & 2) == 0 ? 1 : -1;
                    sprites.Add(frame, x + shake, y, flip, SpriteBatch.FullScale + (windup / 5), SpriteBatch.FullScale - (windup / 7));
                    lights.Add(x, y - 6, 14, kind.Telegraph, 80 + (windup / 2));
                }
                else if (kind.Brain.Rushing(enemy))
                {
                    sprites.Add(frame, x, y, flip, SpriteBatch.FullScale * 5 / 4, SpriteBatch.FullScale * 7 / 8);
                }
                else if (kind.Brain.Fading(enemy) is > 0 and var faded)
                {
                    // Thinning to a sliver as it fades.
                    sprites.Add(frame, x, y, flip, SpriteBatch.FullScale * (256 - faded) / 256, SpriteBatch.FullScale + (faded / 4));
                }
                else if (kind.Brain.Stunned(enemy))
                {
                    // Sagging low and swaying slowly, open to the Wizard.
                    var sway = (tick / 12 % 2) == 0 ? 1 : 0;
                    sprites.Add(flashing ? frame : look[0], x + sway, y, flip, (SpriteBatch.FullScale * 17 / 16) + (health.Flash * 8), (SpriteBatch.FullScale * 7 / 8) - (health.Flash * 6));
                }
                else
                {
                    // A hit squashes the body wide and low, springing back as the flash fades.
                    sprites.Add(frame, x, y, flip, SpriteBatch.FullScale + (health.Flash * 8), SpriteBatch.FullScale - (health.Flash * 6));
                }

                if (health.Burning > 0)
                {
                    lights.Add(x, y - 6, 22, LightColors.Fire, 140 + (int)((tick * 37) % 70));
                }
            }
        }

        foreach (ref var chunk in world.Query(Shots))
        {
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var at = motion.At(chunk.Entities[i], positions[i], blend);
                QueueShot(renderer, at.CellX, at.CellY);
            }
        }

        foreach (ref var chunk in world.Query(Lobs))
        {
            var lobs = chunk.GetSpan<Lob>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                // A Lob of Sparks is a bolt yet to fall: only its ring on the ground shows.
                if (lobs[i].Material == MaterialId.Spark)
                {
                    continue;
                }

                var at = motion.At(chunk.Entities[i], positions[i], blend);
                QueueLob(renderer, at.CellX, at.CellY, lobs[i].Height);
            }
        }

        foreach (var (x, y, kind, at) in _slain)
        {
            var age = (int)(tick - at);
            var look = _looks[kind.Index];
            if (look[Fallen] >= 0)
            {
                // A Boss lies fallen, flashing as it drops, then sinks into the floor.
                var sunk = Math.Clamp(age - FallenTicks, 0, SinkTicks);
                var frame = age < Health.FlashTicks && flashes ? look[Hit] : look[Fallen];
                sprites.Add(frame, x, y, false, SpriteBatch.FullScale, (SinkTicks - sunk) * SpriteBatch.FullScale / SinkTicks);
                continue;
            }

            var scale = (RiseTicks - age) * SpriteBatch.FullScale / RiseTicks;
            sprites.Add(look[flashes ? Hit : 0], x, y, false, SpriteBatch.FullScale + ((SpriteBatch.FullScale - scale) / 2), scale);
        }
    }

    /// <summary>
    /// A Boss that descends, with <paramref name="left"/> ticks of its rise left: hanging on its thread, its legs
    /// twitching, then squashed flat as it lands, then rearing and glowing as it roars.
    /// </summary>
    private static void Descend(SpriteBatch sprites, LightList lights, EnemyKind kind, int[] look, int left, int x, int y, bool flip, long tick, int blend)
    {
        var height = BossIntro.Height(kind.RiseTicks, left, blend);
        var roaring = left <= BossIntro.Roar && left > BossIntro.Outro && look[Windup] >= 0;
        var frame = roaring ? look[Windup] : look[(int)(tick / 12 % 2)];
        var squash = left <= BossIntro.Land ? Math.Max(0, LandSquash - (BossIntro.Land - left)) : 0;
        var shake = roaring && (tick & 2) == 0 ? 1 : 0;
        sprites.Add(frame, x + shake, y, SpriteLayer.Standing, flip, height, SpriteBatch.FullScale + (squash * 24), SpriteBatch.FullScale - (squash * 16));
        if (roaring)
        {
            lights.Add(x, y - 8, 34, kind.Telegraph, 200);
        }
    }

    /// <summary>
    /// A Boss that emerges, with <paramref name="left"/> ticks of its rise left: a glow welling up through its
    /// sigils, then its body bursting up out of the floor, then rearing and glowing as it roars.
    /// </summary>
    private static void Emerge(SpriteBatch sprites, LightList lights, EnemyKind kind, int[] look, int left, int x, int y, bool flip, long tick)
    {
        if (left > BossIntro.Land)
        {
            var heat = Math.Clamp((kind.RiseTicks - left) * 256 / Math.Max(1, kind.RiseTicks - BossIntro.Land), 0, 256);
            lights.Add(x, y - 2, 12 + (heat / 8), kind.Telegraph, 60 + (heat / 2) + (int)(tick * 29 % 30));
            return;
        }

        var up = Math.Min(EmergeTicks, BossIntro.Land - left + 1);
        var roaring = left <= BossIntro.Roar && left > BossIntro.Outro && look[Windup] >= 0;
        var frame = roaring ? look[Windup] : look[(int)(tick / 12 % 2)];
        var shake = roaring && (tick & 2) == 0 ? 1 : 0;
        sprites.Add(frame, x + shake, y, flip, SpriteBatch.FullScale + ((EmergeTicks - up) * 16), up * SpriteBatch.FullScale / EmergeTicks);
        if (roaring)
        {
            lights.Add(x, y - 8, 34, kind.Telegraph, 200);
        }
    }

    /// <summary>
    /// A Boss that gathers, with <paramref name="left"/> ticks of its rise left: a cold glow brightening over its
    /// sigils, then its body condensing out of it, swelling up to its full size, then rearing and glowing as it roars.
    /// </summary>
    private static void Gather(SpriteBatch sprites, LightList lights, EnemyKind kind, int[] look, int left, int x, int y, bool flip, long tick)
    {
        if (left > BossIntro.Land)
        {
            var cold = Math.Clamp((kind.RiseTicks - left) * 256 / Math.Max(1, kind.RiseTicks - BossIntro.Land), 0, 256);
            lights.Add(x, y - 8, 10 + (cold / 10), kind.Telegraph, 50 + (cold / 2) + (int)(tick * 13 % 20));
            return;
        }

        var grown = Math.Min(GatherTicks, BossIntro.Land - left + 1) * SpriteBatch.FullScale / GatherTicks;
        var roaring = left <= BossIntro.Roar && left > BossIntro.Outro && look[Windup] >= 0;
        var frame = roaring ? look[Windup] : look[(int)(tick / 12 % 2)];
        var shake = roaring && (tick & 2) == 0 ? 1 : 0;
        sprites.Add(frame, x + shake, y, flip, grown, grown);
        if (roaring)
        {
            lights.Add(x, y - 8, 34, kind.Telegraph, 200);
        }
    }

    /// <summary>
    /// A Boss struck down, with <paramref name="left"/> ticks of its rise left: light flickering over its sigils as
    /// the bolts fall, faster as the storm gathers, then its body there at once, white-hot, then rearing as it roars.
    /// </summary>
    private static void Strike(SpriteBatch sprites, LightList lights, EnemyKind kind, int[] look, int left, int x, int y, bool flip, long tick)
    {
        if (left > BossIntro.Land)
        {
            var storm = Math.Clamp((kind.RiseTicks - left) * 256 / Math.Max(1, kind.RiseTicks - BossIntro.Land), 0, 256);
            lights.Add(x, y - 4, 10 + (storm / 10), kind.Telegraph, 40 + (storm / 2) + (int)(tick * 53 % 60));
            return;
        }

        var roaring = left <= BossIntro.Roar && left > BossIntro.Outro && look[Windup] >= 0;
        var frame = BossIntro.Land - left < StrikeFlash ? look[Hit] : roaring ? look[Windup] : look[(int)(tick / 12 % 2)];
        var shake = roaring && (tick & 2) == 0 ? 1 : 0;
        sprites.Add(frame, x + shake, y, flip, SpriteBatch.FullScale, SpriteBatch.FullScale);
        if (roaring)
        {
            lights.Add(x, y - 8, 34, kind.Telegraph, 200);
        }
    }

    /// <summary>A body of <paramref name="kind"/> bursting up out of the sand at <paramref name="at"/>, or rising again from its wrappings: a ring of sand and a spray of it.</summary>
    internal void Erupt(Position at, EnemyKindId kind)
    {
        var size = Size(kind);
        _effects.Burst(EffectLook.Sand, at.X, at.Y, Sub, 5 * size, 20, BurstParts.Ring | BurstParts.Flat);
        _effects.Spray(MoteKind.Debris, EffectLook.Sand, at.X, at.Y, Sub * 2, 6 * size, 220, 0, Turns.Whole, 30, lift: 150);
        _effects.Spray(MoteKind.Smoke, EffectLook.Sand, at.X, at.Y, Sub, 3 * size, 80, 0, Turns.Whole, 36, lift: 40, size: 3);
    }

    /// <summary>A body of <paramref name="kind"/> vanishing, or sinking out of sight, at <paramref name="at"/>: a puff of sand.</summary>
    internal void Puff(Position at, EnemyKindId kind)
    {
        var size = Size(kind);
        _effects.Spray(MoteKind.Smoke, EffectLook.Sand, at.X, at.Y, Torso * Sub, 3 * size, 70, 0, Turns.Whole, 34, lift: 60, size: 3);
        _effects.Spray(MoteKind.Glint, _blasts[kind.Index], at.X, at.Y, Torso * Sub, 2 * size, 90, 0, Turns.Whole, 24, lift: 80, size: 2);
    }

    /// <summary>A body of <paramref name="kind"/> slamming into a wall at <paramref name="at"/>: a ring of dust and flying chips of stone.</summary>
    internal void Slam(Position at, EnemyKindId kind)
    {
        var size = Size(kind);
        _effects.Burst(EffectLook.Dust, at.X, at.Y, Sub, 5 * size, 20, BurstParts.Ring | BurstParts.Flat);
        _effects.Spray(MoteKind.Debris, EffectLook.Dust, at.X, at.Y, Torso * Sub, 5 * size, 200, 0, Turns.Whole, 28, lift: 130);
        _effects.Spray(MoteKind.Smoke, EffectLook.Dust, at.X, at.Y, Sub, 3 * size, 80, 0, Turns.Whole, 36, lift: 30, size: 3);
    }

    /// <summary>
    /// Draws over the lit world: the line each enemy winding up will strike along, the thread a descending
    /// Boss hangs on, and flames licking up every burning body (the Wizard's included).
    /// </summary>
    public void DrawOver(Framebuffer target, Camera camera, World world, Motion motion, int blend, long tick, Entity wizard)
    {
        Tethers(target, camera, world, motion, blend, tick);
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var healths = chunk.GetSpan<Health>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var enemy = enemies[i];
                var kind = _kinds[enemy.Kind];
                var at = motion.At(chunk.Entities[i], positions[i], blend);
                var windup = enemy.Active ? kind.Brain.Telegraph(enemy) : -1;
                if (!enemy.Active && kind.Arrival == Arrival.Descend)
                {
                    Thread(target, camera, at, kind.RiseTicks, enemy.Timer, blend);
                }

                if (enemy.Active && kind.Brain.Pulling(enemy))
                {
                    Tether(target, camera, at, motion.At(wizard, world.Get<Position>(wizard), blend), kind.Telegraph, tick);
                }

                if (enemy.Active && kind.Brain.Buried(enemy) && windup >= 0)
                {
                    Cracks(target, camera, at, kind.Radius + 4, kind.Telegraph, 90 + (windup * 2 / 3), tick);
                }

                if (enemy.Active && kind.Brain.WallAhead(enemy) is { } wall)
                {
                    Wall(target, camera, at, wall, kind.Telegraph, 70 + (windup * 3 / 4));
                }
                else if (enemy.Active && kind.Brain.RingAhead(enemy) is { } ring)
                {
                    Spokes(target, camera, at, ring, kind.Radius, kind.Telegraph, 70 + (windup * 3 / 4));
                }
                else if (windup >= 0 && (enemy.AimX != 0 || enemy.AimY != 0))
                {
                    Line(target, camera, at, enemy.AimX, enemy.AimY, kind.Telegraph, 60 + (windup * 3 / 4));
                }

                if (healths[i].Burning > 0)
                {
                    Burn(target, camera, at, tick, chunk.Entities[i].Id);
                }
            }
        }

        if (world.Get<Health>(wizard).Burning > 0)
        {
            Burn(target, camera, motion.At(wizard, world.Get<Position>(wizard), blend), tick, wizard.Id);
        }

        foreach (ref var chunk in world.Query(Lobs))
        {
            foreach (var lob in chunk.GetSpan<Lob>()[..chunk.Count])
            {
                Landing(target, camera, lob, tick);
            }
        }
    }

    /// <summary>A Shot with its ground point at world Cell (x, y) and its light.</summary>
    internal void QueueShot(WorldRenderer renderer, int x, int y)
    {
        renderer.Sprites.Add(_spit, x, y, SpriteLayer.Standing, lift: Shot.Height);
        renderer.Lights.Add(x, y - Shot.Height, 14, Threat, 170);
    }

    /// <summary>A Lob <paramref name="height"/> Cells over its ground point at world Cell (x, y), and its light.</summary>
    internal void QueueLob(WorldRenderer renderer, int x, int y, int height)
    {
        renderer.Sprites.Add(_spit, x, y, SpriteLayer.Standing, lift: height, scaleX: SpriteBatch.FullScale * 3 / 2, scaleY: SpriteBatch.FullScale * 3 / 2);
        renderer.Lights.Add(x, y - height, 12, Threat, 120);
    }

    /// <summary>The spokes of <paramref name="ring"/> round a body of <paramref name="radius"/> at <paramref name="at"/>: where each Shot will fly, the gap left open.</summary>
    private static void Spokes(Framebuffer target, Camera camera, Position at, RingOfShots ring, int radius, Rgba32 color, int alpha)
    {
        var (cx, cy) = (camera.ScreenX(at.CellX), camera.ScreenY(at.CellY - (Shot.Height / 2)));
        foreach (var angle in ring.Angles())
        {
            for (var r = radius + SpokeGap; r < radius + SpokeGap + SpokeLength; r += 2)
            {
                var (x, y) = IntMath.Around(cx, cy, r, angle);
                target.Blend(x, y, color, Math.Min(255, alpha * (radius + SpokeGap + SpokeLength - r) / SpokeLength + 40));
            }
        }
    }

    /// <summary>The line of <paramref name="wall"/> ahead of a body at <paramref name="at"/>: a dash where each Shot will fly from, the gap left open.</summary>
    private static void Wall(Framebuffer target, Camera camera, Position at, WallOfShots wall, Rgba32 color, int alpha)
    {
        var (sin, cos) = IntMath.SinCos(wall.Angle);
        var (cx, cy) = IntMath.Around(camera.ScreenX(at.CellX), camera.ScreenY(at.CellY), 12, wall.Angle);
        foreach (var offset in wall.Offsets())
        {
            for (var d = -2; d <= 2; d++)
            {
                var (x, y) = (cx + (int)IntMath.Scale(offset + d, cos), cy + (int)IntMath.Scale(offset + d, sin));
                target.Blend(x, y, color, Math.Min(255, alpha));
            }
        }
    }

    /// <summary>A ring of cracks round where a buried body at <paramref name="at"/> is about to burst up, flickering.</summary>
    private static void Cracks(Framebuffer target, Camera camera, Position at, int radius, Rgba32 color, int alpha, long tick)
    {
        var (cx, cy) = (camera.ScreenX(at.CellX), camera.ScreenY(at.CellY));
        const int Dots = 24;
        for (var i = 0; i < Dots; i++)
        {
            var jag = (int)(((i * 7) + (tick / 4)) % 3) - 1;
            var (x, y) = IntMath.Around(cx, cy, radius + jag, i * Turns.Whole / Dots);
            target.Blend(x, y, color, Math.Min(255, alpha));
        }
    }

    /// <summary>The thread a descending Boss standing at <paramref name="at"/> hangs on from the top of the view; once it snaps, its end whips up out of sight.</summary>
    private static void Thread(Framebuffer target, Camera camera, Position at, int rise, int left, int blend)
    {
        if (left <= BossIntro.Land - 4 || rise - left <= BossIntro.Lead)
        {
            return;
        }

        var x = camera.ScreenX(at.CellX);
        var tied = camera.ScreenY(at.CellY) - Math.Max(BossIntro.Height(rise, left, blend), BossIntro.Height(rise, BossIntro.Snap)) - Crown;
        var end = left > BossIntro.Snap ? tied : tied - ((BossIntro.Snap - left) * Whip);
        for (var y = 0; y <= Math.Min(end, target.Height - 1); y++)
        {
            target.Blend(x, y, Silk, 190);
            target.Blend(x + 1, y, SilkShade, 80);
        }
    }

    /// <summary>Where a Lob will land: a dotted ring the size of the splash that hurts, closing in and brightening as it falls.</summary>
    internal static void Landing(Framebuffer target, Camera camera, in Lob lob, long tick)
    {
        var (cx, cy) = (camera.ScreenX(lob.ToX >> Position.SubCellShift), camera.ScreenY(lob.ToY >> Position.SubCellShift));
        var near = lob.Flight <= 0 ? 256 : lob.Age * 256 / lob.Flight;
        var radius = Lob.Reach + ((256 - near) * 6 / 256);
        var alpha = 90 + (near * 150 / 256);
        const int Dots = 20;
        for (var i = 0; i < Dots; i++)
        {
            var (x, y) = IntMath.Around(cx, cy, radius, (i * Turns.Whole / Dots) + (int)(tick * 8 % Turns.Whole));
            target.Blend(x, y, Threat, alpha);
        }

        target.Blend(cx, cy, Threat, alpha);
    }

    /// <summary>What bodies and Shots shed on tick <paramref name="tick"/>: embers and smoke off a burning body, dust behind a rushing enemy, glints off a spawn sigil, bile dripping from a Shot.</summary>
    private void Shed(World world, long tick)
    {
        foreach (ref var chunk in world.Query(Burning))
        {
            var healths = chunk.GetSpan<Health>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var beat = tick + chunk.Entities[i].Id;
                if (healths[i].Burning > 0 && beat % 2 == 0)
                {
                    var p = positions[i];
                    _effects.Spray(MoteKind.Ember, EffectLook.Fire, p.X, p.Y, Torso * Sub, 1, 50, 0, Turns.Whole, 28, lift: 70);
                    if (beat % 6 == 0)
                    {
                        _effects.Spray(MoteKind.Smoke, EffectLook.Smoke, p.X, p.Y, Torso * Sub * 2, 1, 20, 0, Turns.Whole, 36, lift: 50, size: 2);
                    }
                }
            }
        }

        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (enemy, p, beat) = (enemies[i], positions[i], tick + chunk.Entities[i].Id);
                var kind = _kinds[enemy.Kind];
                if (!enemy.Active && kind.Arrival != Arrival.Rise)
                {
                    Stir(enemy.Kind, enemy.Timer, p, beat);
                }
                else if (enemy.Active && kind.Brain.Stunned(enemy) && beat % 5 == 0)
                {
                    _effects.Spray(MoteKind.Glint, EffectLook.Fire, p.X, p.Y, (Torso + kind.Radius + 4) * Sub, 1, 40, 0, Turns.Whole, 24, lift: 20, size: 2);
                }

                if (!enemy.Active && beat % 4 == 0)
                {
                    _effects.Spray(MoteKind.Glint, EffectLook.Arcane, p.X, p.Y, Sub, 1, 90, 0, Turns.Whole, 20, lift: 70, size: 2);
                }
                else if (enemy.Active && _kinds[enemy.Kind].Brain.Rushing(enemy) && beat % 3 == 0)
                {
                    _effects.Spray(MoteKind.Smoke, EffectLook.Dust, p.X, p.Y, Sub, 1, 30, 0, Turns.Whole, 22, lift: 20, size: 2);
                }
                else if (enemy.Active && kind.Brain.Buried(enemy) && beat % 2 == 0)
                {
                    // A wake of sand thrown up behind the swimmer.
                    _effects.Spray(MoteKind.Debris, EffectLook.Sand, p.X, p.Y, Sub, 1 + (kind.Radius / 4), 110, 0, Turns.Whole, 20, lift: 60);
                }
            }
        }

        foreach (ref var chunk in world.Query(Shots))
        {
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if ((tick + chunk.Entities[i].Id) % 4 == 0)
                {
                    _effects.Mote(MoteKind.Debris, EffectLook.Bile, positions[i].X, positions[i].Y, (Shot.Height * Sub) - (Sub * 2), 0, 0, 0, 24);
                }
            }
        }
    }

    /// <summary>
    /// What a descending, emerging, gathering or struck-down Boss stirs with <paramref name="left"/> ticks of its rise
    /// left: grit sifting down its thread as it drops, embers welling up through its sigils before it bursts out,
    /// frost and mist swirling up as it gathers, or bolts hammering down round its sigils; a ring of dust and flying
    /// chips as it lands (with a gout of fire as it bursts out), a burst of ice as it forms, or a last great bolt
    /// and a spray of sparks as it is struck down, and a flare as it roars.
    /// </summary>
    private void Stir(EnemyKindId id, int left, Position p, long beat)
    {
        var kind = _kinds[id];
        var sprouts = kind.Arrival == Arrival.Sprout;
        var emerges = kind.Arrival == Arrival.Emerge || sprouts;
        var gathers = kind.Arrival == Arrival.Gather;
        var strikes = kind.Arrival == Arrival.Strike;
        var unearths = kind.Arrival == Arrival.Unearth;
        var height = BossIntro.Height(kind.RiseTicks, left);
        if (kind.Arrival == Arrival.Descend && left > BossIntro.Land && height < BossIntro.DropHeight && beat % 3 == 0)
        {
            _effects.Mote(MoteKind.Debris, EffectLook.Dust, p.X + (int)((beat * 37 % 17) - 8) * Sub, p.Y, (height + Crown) * Sub, 0, 0, 0, 40);
        }

        // Embers (spores for a sprouting Boss) well up faster as the burst nears.
        if (sprouts && left > BossIntro.Land && beat % Math.Clamp((left - BossIntro.Land) / 20, 1, 6) == 0)
        {
            _effects.Spray(MoteKind.Glint, EffectLook.Bile, p.X, p.Y, Sub, 1, 60, 0, Turns.Whole, 30, lift: 110, size: 2);
        }
        else if (emerges && left > BossIntro.Land && beat % Math.Clamp((left - BossIntro.Land) / 20, 1, 6) == 0)
        {
            _effects.Spray(MoteKind.Ember, EffectLook.Fire, p.X, p.Y, Sub, 1, 60, 0, Turns.Whole, 30, lift: 110);
        }

        // Frost swirls up round the sigils, thicker as it gathers.
        if (gathers && left > BossIntro.Land && beat % Math.Clamp((left - BossIntro.Land) / 25, 1, 5) == 0)
        {
            _effects.Spray(MoteKind.Glint, _blasts[id.Index], p.X, p.Y, Torso * Sub * 2, 1, 70, 0, Turns.Whole, 30, lift: 60, size: 2);
            _effects.Spray(MoteKind.Smoke, EffectLook.Steam, p.X, p.Y, Sub, 1, 40, 0, Turns.Whole, 40, lift: 30, size: 3);
        }

        // Bolts hammer down round the sigils, faster as the landing nears.
        if (strikes && left > BossIntro.Land && beat % Math.Clamp((left - BossIntro.Land) / 12, 3, 12) == 0)
        {
            var (bx, by) = (p.CellX + (int)(beat * 37 % 25) - 12, p.CellY + (int)(beat * 23 % 13) - 6);
            _effects.Arc(EffectLook.Storm, bx, by - BoltDrop, bx, by, 0, 6);
        }

        if (left == BossIntro.Land && strikes)
        {
            _effects.Arc(EffectLook.Storm, p.CellX, p.CellY - BoltDrop, p.CellX, p.CellY, 0, 14);
            _effects.Burst(EffectLook.Storm, p.X, p.Y, Torso * Sub, 30, 24, BurstParts.Core | BurstParts.Ring | BurstParts.Flat, 50, 320);
            _effects.Spray(MoteKind.Spark, EffectLook.Storm, p.X, p.Y, Torso * Sub, 30, 260, 0, Turns.Whole, 20, lift: 140);
            _effects.Spray(MoteKind.Smoke, EffectLook.Dust, p.X, p.Y, Sub, 14, 100, 0, Turns.Whole, 40, lift: 30, size: 3);
        }

        // Sand drains in a spiral into the sigils, faster as the burst nears.
        if (unearths && left > BossIntro.Land && beat % Math.Clamp((left - BossIntro.Land) / 25, 1, 5) == 0)
        {
            var (x, y) = IntMath.Around(p.X, p.Y, (Torso + 12) * Sub, (int)(beat * 97 % Turns.Whole));
            _effects.Spray(MoteKind.Debris, EffectLook.Sand, x, y, Sub, 1, 60, IntMath.Angle(p.X - x, p.Y - y), Turns.Whole / 16, 30, lift: 10);
        }

        if (left == BossIntro.Land && unearths)
        {
            _effects.Burst(EffectLook.Sand, p.X, p.Y, Sub, 34, 22, BurstParts.Ring | BurstParts.Flat);
            _effects.Spray(MoteKind.Debris, EffectLook.Sand, p.X, p.Y, Sub * 2, 36, 240, 0, Turns.Whole, 34, lift: 170);
            _effects.Spray(MoteKind.Smoke, EffectLook.Sand, p.X, p.Y, Sub, 18, 110, 0, Turns.Whole, 40, lift: 30, size: 3);
            _effects.Burst(EffectLook.Gold, p.X, p.Y, Torso * Sub, 14, 18, BurstParts.Core | BurstParts.Ring, 30, 200);
        }
        else if (left == BossIntro.Land && gathers)
        {
            _effects.Burst(EffectLook.Crystal, p.X, p.Y, Torso * Sub, 24, 22, BurstParts.Core | BurstParts.Ring, 40, 220);
            _effects.Spray(MoteKind.Smoke, EffectLook.Steam, p.X, p.Y, Sub, 18, 110, 0, Turns.Whole, 40, lift: 30, size: 3);
            _effects.Spray(MoteKind.Glint, EffectLook.Crystal, p.X, p.Y, Torso * Sub, 24, 200, 0, Turns.Whole, 30, lift: 120, size: 2);
        }
        else if (left == BossIntro.Land)
        {
            _effects.Burst(EffectLook.Dust, p.X, p.Y, Sub, 30, 22, BurstParts.Ring | BurstParts.Flat);
            _effects.Spray(MoteKind.Smoke, EffectLook.Dust, p.X, p.Y, Sub, 18, 110, 0, Turns.Whole, 40, lift: 30, size: 3);
            _effects.Spray(MoteKind.Debris, EffectLook.Dust, p.X, p.Y, Sub * 2, 24, 220, 0, Turns.Whole, 30, lift: 140);
            if (sprouts)
            {
                _effects.Burst(EffectLook.Bile, p.X, p.Y, Torso * Sub, 16, 20, BurstParts.Core | BurstParts.Ring, 40, 200);
                _effects.Spray(MoteKind.Smoke, EffectLook.Bile, p.X, p.Y, Sub * 2, 20, 120, 0, Turns.Whole, 40, lift: 60, size: 3);
            }
            else if (emerges)
            {
                _effects.Burst(EffectLook.Fire, p.X, p.Y, Torso * Sub, 16, 20, BurstParts.Core | BurstParts.Ring, 40, 260);
                _effects.Spray(MoteKind.Flame, EffectLook.Fire, p.X, p.Y, Sub * 2, 20, 200, 0, Turns.Whole, 22, lift: 160);
            }
        }

        if (left == BossIntro.Roar)
        {
            var look = _blasts[id.Index];
            _effects.Burst(look, p.X, p.Y, Torso * Sub, 40, 26, BurstParts.Ring, 50, 180);
            _effects.Spray(MoteKind.Glint, look, p.X, p.Y, Torso * Sub * 2, 12, 120, 0, Turns.Whole, 30, lift: 90, size: 2);
        }
    }

    /// <summary>A beaded line from every Tethered enemy to the Boss of its Room it heals, the beads flowing toward the Boss.</summary>
    private void Tethers(Framebuffer target, Camera camera, World world, Motion motion, int blend, long tick)
    {
        _feeders.Clear();
        _fed.Clear();
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var kind = _kinds[enemies[i].Kind];
                if (!enemies[i].Active)
                {
                    continue;
                }

                var at = motion.At(chunk.Entities[i], positions[i], blend);
                if (kind.Tethered)
                {
                    _feeders.Add((enemies[i].Room, at, kind.Telegraph));
                }
                else if (kind.TetherHeal > 0)
                {
                    _fed.Add((enemies[i].Room, at));
                }
            }
        }

        foreach (var (room, from, color) in _feeders)
        {
            foreach (var (bossRoom, to) in _fed)
            {
                if (bossRoom != room)
                {
                    continue;
                }

                var (x0, y0, x1, y1) = (camera.ScreenX(from.CellX), camera.ScreenY(from.CellY) - Torso, camera.ScreenX(to.CellX), camera.ScreenY(to.CellY) - Torso);
                var length = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
                for (var d = (int)(tick % 6); d < length; d += 6)
                {
                    target.Blend(x0 + ((x1 - x0) * d / length), y0 + ((y1 - y0) * d / length), color, 150);
                }
            }
        }
    }

    /// <summary>Sparks marching along the ground from the Wizard at <paramref name="wizard"/> to the body at <paramref name="at"/> dragging it in.</summary>
    private static void Tether(Framebuffer target, Camera camera, Position at, Position wizard, Rgba32 color, long tick)
    {
        var (x0, y0) = (camera.ScreenX(wizard.CellX), camera.ScreenY(wizard.CellY) - 4);
        var (x1, y1) = (camera.ScreenX(at.CellX), camera.ScreenY(at.CellY) - 6);
        var length = Math.Max(1, Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)));
        for (var d = (int)(tick % 6); d < length; d += 6)
        {
            var (x, y) = (x0 + ((x1 - x0) * d / length), y0 + ((y1 - y0) * d / length));
            target.Blend(x, y, color, 220);
            target.Blend(x, y - 1, color, 110);
        }
    }

    /// <summary>A dotted line on the ground from <paramref name="at"/> along (dx, dy), <see cref="LineReach"/> Cells long, marching toward its end.</summary>
    private static void Line(Framebuffer target, Camera camera, Position at, int dx, int dy, Rgba32 color, int alpha)
    {
        var angle = IntMath.Angle(dx, dy);
        for (var r = 8; r < LineReach; r += 4)
        {
            var (x, y) = IntMath.Around(camera.ScreenX(at.CellX), camera.ScreenY(at.CellY), r, angle);
            target.Blend(x, y, color, Math.Min(255, alpha));
            target.Blend(x + 1, y, color, Math.Min(255, alpha) / 2);
        }
    }

    /// <summary>A few flames licking up a burning body standing at <paramref name="at"/>, flickering by the tick.</summary>
    private static void Burn(Framebuffer target, Camera camera, Position at, long tick, int seed)
    {
        var (x, y) = (camera.ScreenX(at.CellX), camera.ScreenY(at.CellY));
        for (var k = 0; k < 6; k++)
        {
            var rise = (int)((tick + (k * 5) + seed) % 10);
            var fx = x - 4 + (int)(((tick / 3) + (k * 7) + (seed * 13)) % 9);
            var color = Flames[Math.Min(Flames.Length - 1, rise / 2)];
            target.Blend(fx, y - 3 - rise, color, 230);
            target.Blend(fx, y - 2 - rise, color, 140);
        }
    }
}
