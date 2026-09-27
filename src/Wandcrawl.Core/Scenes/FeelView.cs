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
/// Game feel over a play scene: the view leaning toward the pointer, screen shake on
/// hits, kills and hurts, the Wizard's recoil, the Wand floating beside it and the Light
/// Flash of its orb, Projectiles trailing light, the damage an enemy takes, from a hit or Burning, rising from it, the Reticle answering casts, the wait and hits, and the edge of the view reddening when the
/// Wizard is hurt. Presentation only: never hashed, never read by a system. The scene tells it what
/// each tick did and it steps with the ticks, so a headless render of a tick is exact.
/// </summary>
internal sealed class FeelView(WandView wand)
{
    /// <summary>Ticks the Wizard's sprite and its Wand recoil and the Wand's orb flares after a cast.</summary>
    public const int RecoilTicks = 3;

    /// <summary>Ticks a damage number shows.</summary>
    public const int NumberTicks = 40;

    // Trauma each blow adds to the shake, which squares it, so a single hit barely stirs the view and a kill or a hurt shakes it.
    private const float HitTrauma = 0.2f;
    private const float KillTrauma = 0.45f;
    private const float HurtTrauma = 0.7f;
    private const float LandTrauma = 0.35f;

    // The view leans 1/LeanShare of the way from its center to the pointer, closing 1/LeanEase of the gap each tick.
    private const int LeanShare = 8;
    private const int LeanEase = 6;
    private const int MuzzleTicks = 5;
    private const int MarkerTicks = 8;
    private const int KillMarkerTicks = 14;
    private const int HurtTicks = 16;
    private const int HurtEdge = 28;
    private const int MergeCells = 10;
    private const int SparkTicks = 16;
    private const int Sparks = 12;

    // Ticks each walk and idle frame of the Wizard shows.
    private const int WalkTicks = 7;
    private const int IdleTicks = 36;

    // The Wizard's poses per facing: its idle then walk frames.
    private const int Frames = SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames;

    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile, Position>();
    private static readonly Rgba32 WhiteHot = Rgba32.FromRgb(0xfff4f8);
    private static readonly Rgba32 Arcane = Rgba32.FromRgb(0x9a7cff);

    private readonly ScreenShake _shake = new();
    private readonly Lantern _lantern = new();
    // Each number rises from its first hit's tick and fades from its last.
    private readonly List<(int Damage, int X, int Y, long First, long Last)> _numbers = [];
    // Where a Blink left or brought back the Wizard, and when.
    private readonly List<(int X, int Y, long Tick)> _sparks = [];
    // The world's tick, which a held world stops, and every tick stepped, which the shake runs on so it never freezes.
    private long _tick;
    private long _time;
    private (int X, int Y) _lean;
    private (int X, int Y) _leanBefore;
    private long _cast = long.MinValue / 2;
    private int _castAim;
    private Rgba32 _castGlow;
    private long _hit = long.MinValue / 2;
    private long _kill = long.MinValue / 2;
    private long _hurt = long.MinValue / 2;

    /// <summary>How much the view shakes now, 0 to 1.</summary>
    public float Trauma => _shake.Trauma;

    /// <summary>Steps with world tick <paramref name="tick"/>, which moved the world when <paramref name="advanced"/>; a held world holds the lean and what the hits left.</summary>
    public void Step(long tick, in TickInput input, bool advanced)
    {
        _tick = tick;
        _time++;
        _shake.Step();
        _leanBefore = _lean;
        _lantern.Hold();
        if (!advanced)
        {
            return;
        }

        _lean = (Ease(_lean.X, Toward(input.PointerX, Framebuffer.WorldWidth)), Ease(_lean.Y, Toward(input.PointerY, Framebuffer.WorldHeight)));
        _numbers.RemoveAll(n => tick - n.Last >= NumberTicks);
        _sparks.RemoveAll(d => tick - d.Tick >= SparkTicks);
    }

    /// <summary>
    /// Steps with world tick <paramref name="tick"/>, which moved the world: the Wizard at <paramref name="at"/>
    /// vanishing in a Blink, with its sound, or reappearing throws out sparks, a <paramref name="cast"/> throws the Wizard back and
    /// flares the Wand's orb, and the Projectiles' <paramref name="impacts"/> mark and shake.
    /// </summary>
    public void Advance(long tick, in TickInput input, in Wizard body, Position at, CastResult? cast, IReadOnlyList<Impact> impacts, SoundCues cues)
    {
        Step(tick, input, true);
        _lantern.Follow(at);
        if (body.Blink == WizardSystem.VanishTicks)
        {
            _sparks.Add((at.CellX, at.CellY, _tick));
            cues.Raise(SoundCue.Blink);
        }
        else if (!body.Vanished && body.BlinkRest == WizardSystem.BlinkRestTicks)
        {
            _sparks.Add((at.CellX, at.CellY, _tick));
        }

        if (cast is { Projectiles: [var first, ..] })
        {
            (_cast, _castAim, _castGlow) = (_tick, input.Aim, wand.Glow(first.Spell, first.Stats.Trail));
        }

        Hit(impacts);
    }

    /// <summary>
    /// How the Wizard is drawn: its Sprite, as an index into <see cref="SpriteNames.WizardPoses"/>, and
    /// whether it mirrors. It faces the Aim while it casts, the way it walks otherwise, and down in a
    /// <paramref name="still"/> world. A vanished Wizard is not drawn at all.
    /// </summary>
    public static (int Sprite, bool Flip) Pose(in TickInput input, in Wizard body, long ticks, bool still)
    {
        var walking = !still && (input.MoveX != 0 || input.MoveY != 0);
        var facing = !still && input.Has(InputActions.Cast) ? Facing(input.Aim)
            : !walking ? WizardFacing.Down
            : Math.Abs((int)input.MoveY) > Math.Abs((int)input.MoveX) ? (input.MoveY > 0 ? WizardFacing.Down : WizardFacing.Up)
            : WizardFacing.Side;
        var frame = walking
            ? SpriteNames.WizardIdleFrames + (int)(ticks / WalkTicks % SpriteNames.WizardWalkFrames)
            : (int)(ticks / IdleTicks % SpriteNames.WizardIdleFrames);
        return (((int)facing * Frames) + frame, facing == WizardFacing.Side && body.FacingLeft);
    }

    /// <summary>What the Projectiles met on this tick: on an enemy or a Training Dummy the Reticle's mark, a little shake and, on an enemy, its damage.</summary>
    private void Hit(IReadOnlyList<Impact> impacts)
    {
        foreach (var impact in impacts)
        {
            if (impact.Kind is not (ImpactKind.Enemy or ImpactKind.Dummy))
            {
                continue;
            }

            _hit = _tick;
            _shake.Add(HitTrauma);
            if (impact.Kind == ImpactKind.Enemy)
            {
                Wounded(impact.X, impact.Y, impact.Damage);
            }
        }
    }

    /// <summary>An enemy slain on this tick.</summary>
    public void Slain()
    {
        _kill = _tick;
        _shake.Add(KillTrauma);
    }

    /// <summary>Shakes the view by <paramref name="percent"/> of the most trauma, as a Boss lands or roars.</summary>
    public void Shake(int percent) => _shake.Add(percent / 100f);

    /// <summary>
    /// The Wizard landing from a fall at <paramref name="at"/>: the view shakes, and dust and chips skid away to either side
    /// along the ground from its feet, clear of the body.
    /// </summary>
    public void Land(Effects effects, Position at)
    {
        _shake.Add(LandTrauma);
        foreach (var side in (int[])[Turns.Whole / 4, 3 * Turns.Whole / 4])
        {
            var foot = at.X + ((side < Turns.Whole / 2 ? 5 : -5) * Position.SubCells);
            effects.Spray(MoteKind.Smoke, EffectLook.Dust, foot, at.Y, 0, 5, 220, side, 300, 22, lift: 2, size: 2);
            effects.Spray(MoteKind.Debris, EffectLook.Dust, at.X, at.Y, 0, 3, 180, side, 500, 26, lift: 40);
        }
    }

    /// <summary>The Wizard hurt on this tick.</summary>
    public void Hurt()
    {
        _hurt = _tick;
        _shake.Add(HurtTrauma);
    }

    /// <summary>
    /// <paramref name="camera"/> leaned toward the pointer, <paramref name="blend"/> of the way to the latest tick, in whole
    /// Cells: a sub-Cell part would shift the floor under the Wizard, whom the shell draws unshifted, so it would jitter.
    /// </summary>
    public Camera Lean(Camera camera, int blend)
    {
        var x = (Blend(_leanBefore.X, _lean.X, blend) + (Position.SubCells / 2)) >> Position.SubCellShift;
        var y = (Blend(_leanBefore.Y, _lean.Y, blend) + (Position.SubCells / 2)) >> Position.SubCellShift;
        return camera with { Left = camera.Left + x, Top = camera.Top + y };
    }

    /// <summary><paramref name="camera"/> shaken by whole Cells at <paramref name="percent"/> of full shake.</summary>
    public Camera Shaken(Camera camera, int blend, int percent)
    {
        var (sx, sy) = _shake.Offset((_time * Motion.Full) + blend, percent);
        return camera with { Left = camera.Left + sx, Top = camera.Top + sy };
    }

    /// <summary>How far the Wizard's sprite is thrown back from the Aim just after a cast, in Cells.</summary>
    public (int X, int Y) Recoil() => _tick - _cast < RecoilTicks ? IntMath.Around(0, 0, 1, _castAim + (Turns.Whole / 2)) : (0, 0);

    /// <summary>
    /// Queues the Wand floating by a Wizard standing at <paramref name="feet"/>, its orb over <see cref="WandSystem.Orb"/>
    /// along <paramref name="aim"/>, thrown back with the Wizard just after a cast, and the flare of the cast there.
    /// </summary>
    public void QueueWand(WorldRenderer renderer, Position feet, int aim, bool flashes)
    {
        var orb = WandSystem.Orb(feet, aim);
        var (rx, ry) = Recoil();
        var (x, y) = (orb.CellX + rx, orb.CellY + ry);
        wand.QueueWand(renderer, x, y, aim);
        Queue(renderer.Lights, x, y, flashes);
    }

    /// <summary>Queues the Wizard's lantern by its feet drawn at <paramref name="drawn"/>, <paramref name="blend"/> of the way to the latest tick, where they stand at <paramref name="now"/>.</summary>
    public void QueueLantern(LightList lights, Position drawn, Position now, int blend) => _lantern.Queue(lights, drawn, now, blend, _tick);

    /// <summary>Queues the violet flash where a Blink took the Wizard away or brought it back.</summary>
    public void QueueSparks(LightList lights, bool flashes)
    {
        foreach (var (x, y, at) in _sparks)
        {
            var age = _tick - at;
            if (flashes && age < SparkTicks)
            {
                lights.Add(x, y - Projectile.Height, 40, LightFlash.Color(age, SparkTicks, Arcane), LightFlash.Strength(age, SparkTicks, 255));
            }
        }
    }

    /// <summary>Queues the flare of the Wand's orb over world Cell (<paramref name="x"/>, <paramref name="y"/>), its ground point, just after a cast.</summary>
    private void Queue(LightList lights, int x, int y, bool flashes)
    {
        var age = _tick - _cast;
        if (flashes && age < MuzzleTicks)
        {
            lights.Add(x, y - Projectile.Height, 30, LightFlash.Color(age, MuzzleTicks, _castGlow), LightFlash.Strength(age, MuzzleTicks, 255));
        }
    }

    /// <summary>
    /// Draws over the lit world: each Projectile's trail, the sparks of a Blink, the damage numbers
    /// and the reddened edge of a hurt.
    /// </summary>
    public void DrawOver(Framebuffer target, Camera camera, World world, Motion motion, int blend, bool flashes)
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

        foreach (var (x, y, at) in _sparks)
        {
            var age = (int)(_tick - at);
            var (cx, cy) = (camera.ScreenX(x), camera.ScreenY(y) - Projectile.Height);
            for (var m = 0; m < Sparks; m++)
            {
                // Thrown out round the Wizard's middle, turning as they go, drifting up and cooling from white to violet; crosses while fresh.
                var (px, py) = IntMath.Around(cx, cy, 5 + (age * (3 + (m % 3)) / 2), (m * Turns.Whole / Sparks) + (age * 24));
                py -= age / 2;
                var (color, cover) = (Rgba32.Lerp(WhiteHot, Arcane, age * 256 / SparkTicks), 256 - (age * 256 / SparkTicks));
                target.Add(px, py, color, cover);
                if (age < SparkTicks / 2)
                {
                    target.Add(px - 1, py, color, cover / 2);
                    target.Add(px + 1, py, color, cover / 2);
                    target.Add(px, py - 1, color, cover / 2);
                    target.Add(px, py + 1, color, cover / 2);
                }
            }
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

    /// <summary>The lean on one axis, in 1/256 Cells, that <paramref name="pointer"/> in a view <paramref name="view"/> wide asks for; measured from the view's center, not the Wizard, so leaning never moves its own target.</summary>
    private static int Toward(int pointer, int view) => (Math.Clamp(pointer, 0, view - 1) - (view / 2)) * Motion.Full / LeanShare;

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

    /// <summary>
    /// An enemy standing at world Cell (<paramref name="x"/>, <paramref name="y"/>) lost <paramref name="damage"/> on this tick,
    /// to a hit or to Burning: added to a number still showing near it, which follows the enemy, or a new one.
    /// </summary>
    public void Wounded(int x, int y, int damage)
    {
        if (damage <= 0)
        {
            return;
        }

        for (var i = _numbers.Count - 1; i >= 0; i--)
        {
            var (shown, nx, ny, first, _) = _numbers[i];
            if (Math.Abs(nx - x) <= MergeCells && Math.Abs(ny - y) <= MergeCells)
            {
                _numbers[i] = (shown + damage, x, y, first, _tick);
                return;
            }
        }

        _numbers.Add((damage, x, y, _tick, _tick));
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
