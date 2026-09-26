using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Movement;

/// <summary>
/// Moves the Wizard's body by the Tick Input's move intent, slowed by Footing and stopped by impassable
/// Cells. Its walk reaches full speed over a few ticks and stops over fewer, so it has weight but never
/// lags the stick. The dodge input starts a Dodge Roll along the move input (the Aim when standing):
/// fast, slowing as it lands, in the air for its first part. Hasted, it walks twice as fast; a roll
/// stays as it is.
/// </summary>
public sealed class WizardSystem(Entity wizard, MaterialLayer layer) : ISystem
{
    /// <summary>Sub-Cells the Wizard walks per tick on open ground.</summary>
    public const int Speed = Position.SubCells * 3 / 4;

    /// <summary>Sub-Cells per tick the walk gains each tick toward the move intent: full speed from a stand in 3 ticks.</summary>
    public const int Acceleration = Speed / 3;

    /// <summary>Sub-Cells per tick the walk changes each tick once the move intent lets go or turns against it: a stop from full speed in 2 ticks, a turn back in 4.</summary>
    public const int Braking = Speed / 2;

    /// <summary>Ticks a Dodge Roll lasts, the first <see cref="AirborneTicks"/> of them in the air, and ticks after it before the next.</summary>
    public const int RollTicks = 22;

    public const int AirborneTicks = 13;

    public const int RollRestTicks = 8;

    /// <summary>Sub-Cells per tick a Dodge Roll starts at, slowing to half by its end: about 38 Cells in all.</summary>
    public const int RollSpeed = Position.SubCells * 9 / 4;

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
        var percent = FootingCatalog.At(layer, p.CellX, p.CellY).SpeedPercent;
        var speed = Speed * percent / 100;
        if (!body.Rolling)
        {
            body.RollRest = Math.Max(0, body.RollRest - 1);
            if (input.Has(InputActions.Dodge) && body.RollRest == 0)
            {
                body.Roll = RollTicks;
                body.RollAngle = input.MoveX != 0 || input.MoveY != 0 ? IntMath.Angle(input.MoveX, input.MoveY) : input.Aim;
            }
        }

        if (body.Rolling)
        {
            Roll(ref body, ref p, percent, speed);
            return;
        }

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

    /// <summary>One tick of a Dodge Roll, leaving the Wizard with no more than its walk's speed when it lands.</summary>
    private void Roll(ref Wizard body, ref Position p, int percent, int speed)
    {
        var step = (long)RollSpeed * (RollTicks + body.Roll) / (2 * RollTicks) * percent / 100;
        var (dx, dy) = IntMath.Around(0, 0, (int)step, body.RollAngle);
        var from = p;
        p = Body.Walk(layer, p, dx, dy, Radius);
        body.Velocity = Steering.Toward(p.X - from.X, p.Y - from.Y, speed);
        if (dx != 0)
        {
            body.FacingLeft = dx < 0;
        }

        if (--body.Roll == 0)
        {
            body.RollRest = RollRestTicks;
        }
    }
}
