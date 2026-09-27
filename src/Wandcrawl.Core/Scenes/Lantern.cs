using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Wizard's lantern, cast from its feet so what stands round it throws shadows: its light hangs
/// on a spring, back when the Wizard sets off and ahead when it stops, still while it walks on
/// steadily, and wavers faintly as a flame does. Presentation only: it steps with the ticks that move
/// the world, so a headless render of a tick is exact.
/// </summary>
internal sealed class Lantern
{
    /// <summary>Farthest the light swings from the Wizard's feet, in sub-cells each way.</summary>
    public const int MostSwing = 2 * Position.SubCells;

    // The spring's pull back to the feet and its damping, out of 256 a tick: a swing of about 16 ticks, settling in a few.
    private const int Pull = 40;
    private const int Damp = 48;

    // Too little for the pull to move, in sub-cells: the swing is at rest.
    private const int Rest = 8;

    // A step longer than this is a Blink or a new Floor, not a walk: the lantern appears hanging still.
    private const int Jump = 2 * Position.SubCells;

    private const int Seed = 0x1a47;

    private static readonly Rgba32 Light = LightColors.Dimmed(LightColors.Lantern, 150);

    private (int X, int Y) _at;
    private (int X, int Y) _step;
    private (int X, int Y) _speed;
    private (int X, int Y) _swingBefore;
    private bool _placed;

    /// <summary>How far the light hangs from the Wizard's feet at the latest tick, in sub-cells.</summary>
    public (int X, int Y) Swing { get; private set; }

    /// <summary>Steps with a tick that held the world: the light hangs where it was.</summary>
    public void Hold() => _swingBefore = Swing;

    /// <summary>Steps with a tick that moved the world, the Wizard's feet now at <paramref name="at"/>: the light swings against the change in its step.</summary>
    public void Follow(Position at)
    {
        _swingBefore = Swing;
        var step = (X: at.X - _at.X, Y: at.Y - _at.Y);
        _at = (at.X, at.Y);
        if (!_placed || Math.Max(Math.Abs(step.X), Math.Abs(step.Y)) > Jump)
        {
            (_placed, _step, _speed, Swing, _swingBefore) = (true, (0, 0), (0, 0), (0, 0), (0, 0));
            return;
        }

        var (x, vx) = Spring(Swing.X, _speed.X, step.X - _step.X);
        var (y, vy) = Spring(Swing.Y, _speed.Y, step.Y - _step.Y);
        (Swing, _speed, _step) = ((x, y), (vx, vy), step);
    }

    /// <summary>
    /// Queues the lantern's light by the Wizard's feet drawn at <paramref name="drawn"/>, <paramref name="blend"/> of the
    /// way to the latest tick, seen from where the latest tick, at <paramref name="now"/>, hung it.
    /// </summary>
    public void Queue(LightList lights, Position drawn, Position now, int blend, long tick)
    {
        var sx = _swingBefore.X + ((Swing.X - _swingBefore.X) * blend / Motion.Full);
        var sy = _swingBefore.Y + ((Swing.Y - _swingBefore.Y) * blend / Motion.Full);
        var (x, y) = ((drawn.X + sx) >> Position.SubCellShift, ((drawn.Y + sy) >> Position.SubCellShift) - 1);
        var from = ((now.X + Swing.X) >> Position.SubCellShift, ((now.Y + Swing.Y) >> Position.SubCellShift) - 1);
        var waver = 232 + (FlameLight.Strength(Seed, tick) / 10);
        lights.AddShadowed(x, y, 30, Light, waver, from);
        lights.AddShadowed(x, y, 60, Light, 150 * waver / 256, from);
    }

    private static (int Swing, int Speed) Spring(int swing, int speed, int jolt)
    {
        speed += -jolt - (swing * Pull / 256) - (speed * Damp / 256);
        var next = swing + speed;
        return Math.Abs(next) > MostSwing ? (Math.Sign(next) * MostSwing, 0)
            : Math.Abs(next) < Rest && Math.Abs(speed) < Rest ? (0, 0)
            : (next, speed);
    }
}
