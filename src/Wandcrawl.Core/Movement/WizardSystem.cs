using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Movement;

/// <summary>
/// Moves the Wizard's body by the Tick Input's move intent, slowed by Footing and stopped by impassable
/// Cells. Its walk reaches full speed over a few ticks and stops over fewer, so it has weight but never
/// lags the stick. The dodge input starts a Blink along the move input (the Aim when standing): the
/// Wizard vanishes where it stands, then reappears a short way on, stopped by walls but carried over a chasm. Hasted, it walks
/// twice as fast; a Blink goes as far.
/// </summary>
public sealed class WizardSystem(Entity wizard, MaterialLayer layer) : ISystem
{
    /// <summary>Sub-Cells the Wizard walks per tick on open ground.</summary>
    public const int Speed = Position.SubCells * 3 / 4;

    /// <summary>Sub-Cells per tick the walk gains each tick toward the move intent: full speed from a stand in 3 ticks.</summary>
    public const int Acceleration = Speed / 3;

    /// <summary>Sub-Cells per tick the walk changes each tick once the move intent lets go or turns against it: a stop from full speed in 2 ticks, a turn back in 4.</summary>
    public const int Braking = Speed / 2;

    /// <summary>Ticks the Wizard is vanished in a Blink, from the tick of the press; it reappears on the next.</summary>
    public const int VanishTicks = 8;

    /// <summary>Ticks after the Wizard reappears before the next Blink may start.</summary>
    public const int BlinkRestTicks = 16;

    /// <summary>Cells a Blink carries the Wizard when no wall stops it.</summary>
    public const int BlinkCells = 32;

    /// <summary>Radius of the Wizard's body in Cells.</summary>
    public const int Radius = 3;

    /// <summary>Whether the Wizard walks hasted this tick. Set by the scene before each tick from state it hashes.</summary>
    public bool Hasted { get; set; }

    public void Update(Run run)
    {
        var world = run.World;
        var input = run.Input;
        ref var body = ref world.Get<Wizard>(wizard);
        ref var p = ref world.Get<Position>(wizard);
        if (body.Vanished)
        {
            if (--body.Blink == 0)
            {
                // The whole way is flown at once, so walls and shut Doors stop it as they stop a walk, but a chasm
                // is crossed; one it would end over stops it at the brink instead.
                var (dx, dy) = IntMath.Around(0, 0, BlinkCells * Position.SubCells, body.BlinkAngle);
                var over = Body.Walk(layer, p, dx, dy, Radius, flying: true);
                p = Body.Fits(layer, over, Radius) ? over : Body.Walk(layer, p, dx, dy, Radius);
                body.BlinkRest = BlinkRestTicks;
                if (dx != 0)
                {
                    body.FacingLeft = dx < 0;
                }
            }

            return;
        }

        if (body.BlinkRest > 0)
        {
            body.BlinkRest--;
        }

        if (input.Has(InputActions.Dodge) && body.BlinkRest == 0)
        {
            body.Blink = VanishTicks;
            body.BlinkAngle = input.MoveX != 0 || input.MoveY != 0 ? IntMath.Angle(input.MoveX, input.MoveY) : input.Aim;
            return;
        }

        var speed = Speed * FootingCatalog.At(layer, p.CellX, p.CellY).SpeedPercent / 100;
        speed *= Hasted ? 2 : 1;
        var (tx, ty) = Steering.Toward((long)input.MoveX * speed / TickInput.MoveMax, (long)input.MoveY * speed / TickInput.MoveMax, speed);
        var (vx, vy) = body.Velocity;
        var braking = ((long)tx * vx) + ((long)ty * vy) <= 0 && (vx != 0 || vy != 0);
        var (ax, ay) = Steering.Toward(tx - vx, ty - vy, braking ? Braking : Acceleration);
        var from = p;
        p = Body.Walk(layer, p, vx + ax, vy + ay, Radius);

        // What the walls let through is the velocity kept, so pressing into one builds nothing.
        body.Velocity = (p.X - from.X, p.Y - from.Y);
        if (input.MoveX != 0)
        {
            body.FacingLeft = input.MoveX < 0;
        }

        if (input.MoveX != 0 || input.MoveY != 0)
        {
            body.Heading = (input.MoveX, input.MoveY);
        }
    }
}
