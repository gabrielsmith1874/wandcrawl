using Arch.Core;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// Game feel over a play scene: the view leaning along the Aim while the Wizard casts, screen shake on
/// hits, kills and hurts and a kick at every cast, the Wizard's recoil and its held focus flaring,
/// Projectiles trailing light, sparks where they strike, the damage of each hit on an enemy rising
/// from it, the Reticle answering casts, the wait and hits, and the edge of the view reddening when the
/// Wizard is hurt. Presentation only: never hashed, never read by a system. The scene tells it what
/// each tick did and it steps with the ticks, so a headless render of a tick is exact.
/// </summary>
internal sealed class FeelView(WandView wand)
{
    /// <summary>How far the view leans along the Aim while the Wizard casts, in Cells.</summary>
    public const int LeanCells = 14;

    /// <summary>Ticks the Wizard's sprite recoils and its focus flares after a cast.</summary>
    public const int RecoilTicks = 3;

    /// <summary>Ticks a damage number shows.</summary>
    public const int NumberTicks = 40;

    // Trauma each blow adds to the shake, which squares it, so a single hit barely stirs the view and a kill or a hurt shakes it.
    private const float HitTrauma = 0.2f;
    private const float KillTrauma = 0.45f;
    private const float HurtTrauma = 0.7f;

    // The lean closes this share of its gap each tick; the kick at a cast, in 1/256 Cells, halves every tick.
    private const int LeanEase = 6;
    private const int Kick = 384;
    private const int MuzzleTicks = 5;
    private const int SparkTicks = 9;
    private const int MarkerTicks = 8;
    private const int KillMarkerTicks = 14;
    private const int HurtTicks = 16;
    private const int HurtEdge = 28;
    private const int MergeCells = 10;
    private const int DustTicks = 14;

    // Ticks each walk, idle and Dodge Roll frame of the Wizard shows, and the ticks it shows squashed as a roll lands.
    private const int WalkTicks = 7;
    private const int IdleTicks = 36;
    private const int RollFrameTicks = 3;
    private const int LandTicks = 4;

    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile, Position>();
    private static readonly Rgba32 WhiteHot = Rgba32.FromRgb(0xfff4f8);
    private static readonly Rgba32 Dust = Rgba32.FromRgb(0xb8a890);

    private readonly ScreenShake _shake = new();
    private readonly List<(Impact Impact, long Tick)> _sparks = [];
    // Each number rises from its first hit's tick and fades from its last.
    private readonly List<(int Damage, int X, int Y, long First, long Last)> _numbers = [];
    private readonly List<(int X, int Y, long Tick)> _dust = [];
    // The world's tick, which a held world stops, and every tick stepped, which the shake runs on so it never freezes.
    private long _tick;
    private long _time;
    private (int X, int Y) _lean;
    private (int X, int Y) _leanBefore;
    private (int X, int Y) _kick;
    private (int X, int Y) _kickBefore;
    private long _cast = long.MinValue / 2;
    private int _castAim;
    private Rgba32 _castGlow;
    private long _hit = long.MinValue / 2;
    private long _kill = long.MinValue / 2;
    private long _hurt = long.MinValue / 2;

    /// <summary>How much the view shakes now, 0 to 1.</summary>
    public float Trauma => _shake.Trauma;

    /// <summary>Steps with world tick <paramref name="tick"/>, which moved the world when <paramref name="advanced"/>; a held world holds the lean, the kick and what the hits left.</summary>
    public void Step(long tick, in TickInput input, bool advanced)
    {
        _tick = tick;
        _time++;
        _shake.Step();
        (_leanBefore, _kickBefore) = (_lean, _kick);
        if (!advanced)
        {
            return;
        }

        (int X, int Y) target = input.Has(InputActions.Cast) ? IntMath.Around(0, 0, LeanCells * Motion.Full, input.Aim) : (0, 0);
        _lean = (Ease(_lean.X, target.X), Ease(_lean.Y, target.Y));
        _kick = (_kick.X / 2, _kick.Y / 2);
        _sparks.RemoveAll(s => tick - s.Tick >= SparkTicks);
        _numbers.RemoveAll(n => tick - n.Last >= NumberTicks);
        _dust.RemoveAll(d => tick - d.Tick >= DustTicks);
    }

    /// <summary>
    /// Steps with world tick <paramref name="tick"/>, which moved the world: a Dodge Roll starting at
    /// <paramref name="at"/> puffs dust and raises its sound, a <paramref name="cast"/> kicks the view and
    /// flares the focus, and the Projectiles' <paramref name="impacts"/> spark and mark.
    /// </summary>
    public void Advance(long tick, in TickInput input, in Wizard body, Position at, CastResult? cast, IReadOnlyList<Impact> impacts, SoundCues cues)
    {
        Step(tick, input, true);
        if (body.Roll == WizardSystem.RollTicks - 1)
        {
            _dust.Add((at.CellX, at.CellY, _tick));
            cues.Raise(SoundCue.Roll);
        }

        if (cast is { Projectiles: [var first, ..] })
        {
            (_cast, _castAim, _castGlow) = (_tick, input.Aim, wand.Glow(first.Spell, first.Stats.Trail));
            _kick = IntMath.Around(0, 0, Kick, input.Aim + (Turns.Whole / 2));
        }

        Hit(impacts);
    }

    /// <summary>
    /// How the Wizard is drawn: its Sprite, as an index into <see cref="SpriteNames.WizardPoses"/>,
    /// whether it mirrors, and how high a Dodge Roll hops it, in Cells. It faces the Aim while it casts,
    /// the way it walks otherwise, and down in a <paramref name="still"/> world. A Dodge Roll turns it as
    /// a ball a quarter every few ticks while airborne, squashes it as it lands, then stands it facing
    /// the way it rolled as it slides to a stop.
    /// </summary>
    public static (int Sprite, bool Flip, int Lift) Pose(in TickInput input, in Wizard body, long ticks, bool still)
    {
        const int Frames = SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames;
        if (body.Rolling && !still)
        {
            // The ticks rolled, 1 on the tick the roll starts.
            var t = WizardSystem.RollTicks - body.Roll;
            if (t <= WizardSystem.AirborneTicks)
            {
                return ((3 * Frames) + ((t - 1) / RollFrameTicks % SpriteNames.WizardRollFrames), body.FacingLeft, t * (WizardSystem.AirborneTicks + 1 - t) / 8);
            }

            return t <= WizardSystem.AirborneTicks + LandTicks
                ? ((3 * Frames) + SpriteNames.WizardRollFrames, body.FacingLeft, 0)
                : (((int)WizardFacing.Side * Frames) + SpriteNames.WizardIdleFrames, body.FacingLeft, 0);
        }

        var walking = !still && (input.MoveX != 0 || input.MoveY != 0);
        var facing = !still && input.Has(InputActions.Cast) ? Facing(input.Aim)
            : !walking ? WizardFacing.Down
            : Math.Abs((int)input.MoveY) > Math.Abs((int)input.MoveX) ? (input.MoveY > 0 ? WizardFacing.Down : WizardFacing.Up)
            : WizardFacing.Side;
        var frame = walking
            ? SpriteNames.WizardIdleFrames + (int)(ticks / WalkTicks % SpriteNames.WizardWalkFrames)
            : (int)(ticks / IdleTicks % SpriteNames.WizardIdleFrames);
        return (((int)facing * Frames) + frame, facing == WizardFacing.Side && body.FacingLeft, 0);
    }

    /// <summary>What the Projectiles met on this tick: sparks everywhere, and on an enemy or a Training Dummy the Reticle's mark, a little shake and, on an enemy, its damage.</summary>
    private void Hit(IReadOnlyList<Impact> impacts)
    {
        foreach (var impact in impacts)
        {
            _sparks.Add((impact, _tick));
            if (impact.Kind is not (ImpactKind.Enemy or ImpactKind.Dummy))
            {
                continue;
            }

            _hit = _tick;
            _shake.Add(HitTrauma);
            if (impact.Kind == ImpactKind.Enemy && impact.Damage > 0)
            {
                Number(impact);
            }
        }
    }

    /// <summary>An enemy slain on this tick.</summary>
    public void Slain()
    {
        _kill = _tick;
        _shake.Add(KillTrauma);
    }

    /// <summary>The Wizard hurt on this tick.</summary>
    public void Hurt()
    {
        _hurt = _tick;
        _shake.Add(HurtTrauma);
    }

    /// <summary><paramref name="camera"/> leaned along the Aim, <paramref name="blend"/> of the way to the latest tick, in sub-Cells so it glides.</summary>
    public Camera Lean(Camera camera, int blend)
    {
        var x = ((long)camera.Left * Position.SubCells) + camera.SubX + Blend(_leanBefore.X, _lean.X, blend);
        var y = ((long)camera.Top * Position.SubCells) + camera.SubY + Blend(_leanBefore.Y, _lean.Y, blend);
        return new Camera((int)(x >> Position.SubCellShift), (int)(y >> Position.SubCellShift), (int)(x & (Position.SubCells - 1)), (int)(y & (Position.SubCells - 1)));
    }

    /// <summary><paramref name="camera"/> shaken and kicked by whole Cells at <paramref name="percent"/> of full shake.</summary>
    public Camera Shaken(Camera camera, int blend, int percent)
    {
        var (sx, sy) = _shake.Offset((_time * Motion.Full) + blend, percent);
        var share = Math.Clamp(percent, 0, 100);
        var kx = Blend(_kickBefore.X, _kick.X, blend) * share / 100 / Motion.Full;
        var ky = Blend(_kickBefore.Y, _kick.Y, blend) * share / 100 / Motion.Full;
        return camera with { Left = camera.Left + sx + kx, Top = camera.Top + sy + ky };
    }

    /// <summary>How far the Wizard's sprite is thrown back from the Aim just after a cast, in Cells.</summary>
    public (int X, int Y) Recoil() => _tick - _cast < RecoilTicks ? IntMath.Around(0, 0, 1, _castAim + (Turns.Whole / 2)) : (0, 0);

    /// <summary>Queues the flare of the held focus at world Cell (<paramref name="x"/>, <paramref name="y"/>), its ground point, just after a cast.</summary>
    public void Queue(LightList lights, int x, int y, bool flashes)
    {
        var age = _tick - _cast;
        if (flashes && age < MuzzleTicks)
        {
            lights.Add(x, y - Projectile.Height, 30, LightFlash.Color(age, MuzzleTicks, _castGlow), LightFlash.Strength(age, MuzzleTicks, 255));
        }
    }

    /// <summary>
    /// Draws over the lit world: each Projectile's trail, the star at the held focus (screen Cell
    /// <paramref name="focusX"/>, <paramref name="focusY"/>) just after a cast, the sparks of hits, the
    /// damage numbers and the reddened edge of a hurt.
    /// </summary>
    public void DrawOver(Framebuffer target, Camera camera, World world, Motion motion, int blend, int focusX, int focusY, bool flashes)
    {
        foreach (ref var chunk in world.Query(Flying))
        {
            var projectiles = chunk.GetSpan<Projectile>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var p = projectiles[i];
                var at = motion.At(chunk.Entities[i], positions[i], blend);
                Trail(target, camera.ScreenX(at.CellX), camera.ScreenY(at.CellY) - Projectile.Height, p, wand.Glow(p.Spell, p.Stats.Trail));
            }
        }

        var age = _tick - _cast;
        if (flashes && age < 2)
        {
            Star(target, focusX, focusY, _castAim, _castGlow, age == 0 ? 256 : 150);
        }

        foreach (var (x, y, at) in _dust)
        {
            var puff = (int)(_tick - at);
            for (var m = 0; m < 8; m++)
            {
                // Flattened to the ground: half as far up and down as across.
                var (px, py) = IntMath.Around(camera.ScreenX(x), camera.ScreenY(y), 2 + (puff * (3 + (m % 2)) / 4), (m * Turns.Whole / 8) + 256);
                target.Blend(px, camera.ScreenY(y) + ((py - camera.ScreenY(y)) / 2), Dust, 200 - (puff * 200 / DustTicks));
            }
        }

        foreach (var (impact, at) in _sparks)
        {
            Sparks(target, camera, impact, (int)(_tick - at));
        }

        foreach (var (damage, x, y, first, last) in _numbers)
        {
            var (risen, since) = ((int)(_tick - first), (int)(_tick - last));
            var rise = 16 + (Math.Min(risen, 20) / 2) + (since < 2 ? 2 : 0);
            var cover = since < NumberTicks - 10 ? 256 : (NumberTicks - since) * 256 / 10;
            WandView.DrawNumber(target, damage, camera.ScreenX(x), camera.ScreenY(y) - Projectile.Height - rise, cover);
        }

        if (flashes && _tick - _hurt < HurtTicks)
        {
            Reddened(target, (int)(HurtTicks - (_tick - _hurt)) * 150 / HurtTicks);
        }
    }

    /// <summary>
    /// Draws round the Reticle at (<paramref name="x"/>, <paramref name="y"/>): four ticks thrown out by
    /// each cast, gold while the Cast Delay holds and red while the Wand recharges, a ring filling as it
    /// recharges, and a cross when a hit lands, red on a kill.
    /// </summary>
    public void DrawReticle(Framebuffer target, int x, int y, Wand held)
    {
        var color = held.Wait == 0 ? UiDraw.Ink : held.Recharging ? UiDraw.Danger : UiDraw.Gold;
        var reach = 7 + (int)Math.Max(0, 3 - (_tick - _cast));
        for (var k = 0; k < 2; k++)
        {
            target.Blend(x - reach - k, y, color, 220);
            target.Blend(x + reach + k, y, color, 220);
            target.Blend(x, y - reach - k, color, 220);
            target.Blend(x, y + reach + k, color, 220);
        }

        if (held.Recharging && held.WaitLength > 0)
        {
            const int Dots = 20;
            var lit = Dots * (held.WaitLength - held.Wait) / held.WaitLength;
            for (var d = 0; d < Dots; d++)
            {
                var (px, py) = IntMath.Around(x, y, 11, d * Turns.Whole / Dots);
                target.Blend(px, py, d < lit ? UiDraw.Danger : UiDraw.Shadow, d < lit ? 230 : 120);
            }
        }

        var killed = _tick - _kill < KillMarkerTicks;
        var hit = _tick - _hit;
        if (killed || hit < MarkerTicks)
        {
            var mark = killed ? UiDraw.Danger : hit < 2 ? Rgba32.White : UiDraw.Ink;
            var far = killed ? 7 : 6;
            for (var r = 4; r <= far; r++)
            {
                target.Blend(x - r, y - r, mark, 240);
                target.Blend(x + r, y - r, mark, 240);
                target.Blend(x - r, y + r, mark, 240);
                target.Blend(x + r, y + r, mark, 240);
            }
        }
    }

    /// <summary>The Wizard's Sprite while it casts: up or down within an eighth of a turn of straight up or down, else to the side.</summary>
    private static WizardFacing Facing(int aim)
    {
        var a = ((aim % Turns.Whole) + Turns.Whole) % Turns.Whole;
        return a <= Turns.Whole / 8 || a >= Turns.Whole * 7 / 8 ? WizardFacing.Up
            : a >= Turns.Whole * 3 / 8 && a <= Turns.Whole * 5 / 8 ? WizardFacing.Down
            : WizardFacing.Side;
    }

    private static int Ease(int from, int to)
    {
        var step = (to - from) / LeanEase;
        return step == 0 ? to : from + step;
    }

    private static int Blend(int before, int now, int blend) => before + ((now - before) * blend / Motion.Full);

    /// <summary>A streak of light fading back from a Projectile at screen (x, y) along the way it came, about four ticks of its flight.</summary>
    private static void Trail(Framebuffer target, int x, int y, in Projectile p, Rgba32 glow)
    {
        var length = Math.Min(18, 4 * Math.Max(Math.Abs(p.Vx), Math.Abs(p.Vy)) / Position.SubCells);
        var back = IntMath.Angle(-p.Vx, -p.Vy);
        for (var r = 2; r <= length; r++)
        {
            // White hot by the Projectile, cooling to its glow, two Cells wide over its first half and fading only over its last third.
            var fade = Math.Min(256, 384 * (length + 1 - r) / length);
            var (tx, ty) = IntMath.Around(x, y, r, back);
            target.Add(tx, ty, Rgba32.Lerp(WhiteHot, glow, Math.Min(256, r * 512 / length)), fade);
            if (r <= length / 2)
            {
                var (sx, sy) = IntMath.Around(tx, ty, 1, back + (Turns.Whole / 4));
                target.Add(sx, sy, glow, fade / 2);
            }
        }
    }

    /// <summary>A four-pointed star at the held focus, long along the Aim.</summary>
    private static void Star(Framebuffer target, int x, int y, int aim, Rgba32 glow, int amount)
    {
        target.Add(x, y, WhiteHot, amount);
        for (var r = 1; r <= 5; r++)
        {
            var (ax, ay) = IntMath.Around(x, y, r, aim);
            target.Add(ax, ay, r < 3 ? WhiteHot : glow, amount * (6 - r) / 5);
        }

        for (var side = -1; side <= 1; side += 2)
        {
            for (var r = 1; r <= 2; r++)
            {
                var (sx, sy) = IntMath.Around(x, y, r, aim + (side * Turns.Whole / 4));
                target.Add(sx, sy, glow, amount * (3 - r) / 3);
            }

            var (bx, by) = IntMath.Around(x, y, 1, aim + (Turns.Whole / 2));
            target.Add(bx, by, glow, amount / 3);
        }
    }

    /// <summary>Sparks thrown out from a hit, more on a body than on a wall, white hot at first; none where water put a trail out.</summary>
    private void Sparks(Framebuffer target, Camera camera, Impact impact, int age)
    {
        var count = impact.Kind switch
        {
            ImpactKind.Enemy or ImpactKind.Dummy => 8,
            ImpactKind.Wall => 6,
            ImpactKind.Bounce => 3,
            _ => 0,
        };
        var (cx, cy) = (camera.ScreenX(impact.X), camera.ScreenY(impact.Y) - Projectile.Height);
        var color = age < 2 ? WhiteHot : wand.Glow(impact.Spell, Materials.MaterialId.None);
        var seed = (impact.X * 131) + (impact.Y * 71);
        for (var m = 0; m < count; m++)
        {
            var (px, py) = IntMath.Around(cx, cy, 1 + (age * (2 + (m % 3)) / 2), (m * Turns.Whole / count) + seed);
            target.Add(px, py + (age * age / 12), color, 256 - (age * 256 / SparkTicks));
        }
    }

    /// <summary>Adds a hit's damage to a number still showing near it, which follows the hits, or starts one.</summary>
    private void Number(Impact impact)
    {
        for (var i = _numbers.Count - 1; i >= 0; i--)
        {
            var (damage, x, y, first, _) = _numbers[i];
            if (Math.Abs(x - impact.X) <= MergeCells && Math.Abs(y - impact.Y) <= MergeCells)
            {
                _numbers[i] = (damage + impact.Damage, impact.X, impact.Y, first, _tick);
                return;
            }
        }

        _numbers.Add((impact.Damage, impact.X, impact.Y, _tick, _tick));
    }

    /// <summary>Reddens the edge of the view, <paramref name="strength"/> out of 256 at the very edge, fading inward.</summary>
    private static void Reddened(Framebuffer target, int strength)
    {
        for (var y = 0; y < target.Height; y++)
        {
            var edgeY = Math.Min(y, target.Height - 1 - y);
            for (var x = 0; x < target.Width; x++)
            {
                var edge = Math.Min(edgeY, Math.Min(x, target.Width - 1 - x));
                if (edge >= HurtEdge)
                {
                    if (edgeY >= HurtEdge)
                    {
                        x = target.Width - 1 - HurtEdge;
                    }

                    continue;
                }

                target.Blend(x, y, UiDraw.Health, strength * (HurtEdge - edge) / HurtEdge);
            }
        }
    }
}
