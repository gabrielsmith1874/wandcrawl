using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// How a fight looks: each enemy facing the Wizard, walking, flashing as it is hit, squashing and
/// glowing through its attack's Telegraph with the line it will strike along, stretched as it rushes,
/// and alight while it burns; the ring of sigils where one is about to spawn, rising from it; the Shots
/// with their glow; and a slain enemy's flash and burst. Presentation only.
/// </summary>
internal sealed class EnemyView
{
    private const int DeathTicks = 16;
    private const int SplashTicks = 8;
    private const int RiseTicks = 15;
    private const int LineReach = 64;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();
    private static readonly QueryDescription Shots = new QueryDescription().WithAll<Shot, Position>();
    private static readonly Rgba32 SigilLight = new(170, 120, 255);
    private static readonly Rgba32 BileLight = new(160, 210, 80);
    private static readonly Rgba32 WhiteHot = Rgba32.FromRgb(0xfff4f8);
    private static readonly Rgba32[] Flames = [Rgba32.FromRgb(0xfff6c8), Rgba32.FromRgb(0xffe07a), Rgba32.FromRgb(0xffb24a), Rgba32.FromRgb(0xf07a34), Rgba32.FromRgb(0xc8442a)];

    private readonly Registry<EnemyKindId, EnemyKind> _kinds;
    private readonly int[][] _looks;
    private readonly int _spit;
    private readonly int _sigil;
    private readonly List<(int X, int Y, EnemyKindId Kind, long Tick)> _slain = [];
    private readonly List<(int X, int Y, long Tick)> _splashes = [];

    public EnemyView(SpriteAtlas atlas, Registry<EnemyKindId, EnemyKind> kinds)
    {
        _kinds = kinds;
        _looks = [.. kinds.All.Select(k => (int[])[atlas.IndexOf(SpriteNames.Enemy(k.Sprite, 0)), atlas.IndexOf(SpriteNames.Enemy(k.Sprite, 1)), atlas.IndexOf(SpriteNames.EnemyHit(k.Sprite))])];
        _spit = atlas.IndexOf(SpriteNames.Spit);
        _sigil = atlas.IndexOf(SpriteNames.SpawnSigil);
    }

    /// <summary>Keeps the enemies slain and the Shots ended on tick <paramref name="tick"/>, for their flashes.</summary>
    public void Record(IReadOnlyList<(BodyEvent What, int X, int Y, EnemyKindId? Kind)> events, IReadOnlyList<(ShotEnd End, int X, int Y)> ends, long tick)
    {
        _slain.RemoveAll(s => tick - s.Tick >= DeathTicks);
        _splashes.RemoveAll(s => tick - s.Tick >= SplashTicks);
        foreach (var (what, x, y, kind) in events)
        {
            if (what == BodyEvent.Slain && kind is { } k)
            {
                _slain.Add((x, y, k, tick));
            }
        }

        foreach (var (_, x, y) in ends)
        {
            _splashes.Add((x, y, tick));
        }
    }

    /// <summary>
    /// Queues the enemies, the Shots and their light for a frame <paramref name="blend"/> of the way to tick
    /// <paramref name="tick"/>, the Wizard at <paramref name="wizard"/>. A hit enemy squashes, and with
    /// <paramref name="flashes"/> it flashes white and a slain one flares.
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
                    var grown = (EncounterSystem.SpawnTicks - enemy.Timer) * SpriteBatch.FullScale / EncounterSystem.SpawnTicks;
                    sprites.Add(_sigil, x, y, SpriteLayer.Ground, scaleX: 128 + (grown / 2), scaleY: 128 + (grown / 2));
                    lights.Add(x, y - 2, 10 + (grown / 16), SigilLight, 90 + (grown / 2));
                    if (enemy.Timer < RiseTicks)
                    {
                        sprites.Add(look[2], x, y, flip, scaleY: (RiseTicks - enemy.Timer) * SpriteBatch.FullScale / RiseTicks);
                    }

                    continue;
                }

                var frame = look[health.Flash > 0 && flashes ? 2 : (int)(((tick / 10) + entity.Id) % 2)];
                var windup = kind.Brain.Telegraph(enemy);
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
                sprites.Add(_spit, at.CellX, at.CellY, SpriteLayer.Standing, lift: Shot.Height);
                lights.Add(at.CellX, at.CellY - Shot.Height, 14, BileLight, 170);
            }
        }

        foreach (var (x, y, kind, at) in _slain)
        {
            var age = tick - at;
            if (age < RiseTicks)
            {
                var scale = (int)((RiseTicks - age) * SpriteBatch.FullScale / RiseTicks);
                sprites.Add(_looks[kind.Index][flashes ? 2 : 0], x, y, false, SpriteBatch.FullScale + ((SpriteBatch.FullScale - scale) / 2), scale);
            }

            if (flashes)
            {
                lights.Add(x, y - 6, 30, LightFlash.Color(age, DeathTicks, _kinds[kind].Telegraph), LightFlash.Strength(age, DeathTicks, 240));
            }
        }

        foreach (var (x, y, at) in _splashes)
        {
            lights.Add(x, y - Shot.Height, 16, LightFlash.Color(tick - at, SplashTicks, BileLight), LightFlash.Strength(tick - at, SplashTicks, 180));
        }
    }

    /// <summary>
    /// Draws over the lit world: the line each enemy winding up will strike along, flames licking up
    /// every burning body (the Wizard's included) and the burst of each slain enemy.
    /// </summary>
    public void DrawOver(Framebuffer target, Camera camera, World world, Motion motion, int blend, long tick, Entity wizard)
    {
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
                if (windup >= 0 && (enemy.AimX != 0 || enemy.AimY != 0))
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

        foreach (var (x, y, kind, at) in _slain)
        {
            var age = (int)(tick - at);
            var color = _kinds[kind].Telegraph;
            for (var m = 0; m < 10; m++)
            {
                var (px, py) = IntMath.Around(camera.ScreenX(x), camera.ScreenY(y) - 6, 3 + (age * (3 + (m % 3)) / 2), (m * 410) + (kind.Index * 97));
                target.Blend(px, py, age < 4 ? WhiteHot : color, 255 - (age * 255 / DeathTicks));
            }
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
