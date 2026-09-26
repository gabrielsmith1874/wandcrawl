using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Movement;

/// <summary>
/// Moves the Wizard's body by the Tick Input's move intent, slowed by Footing and stopped by impassable
/// Cells. Its walk reaches full speed over a few ticks and stops over fewer, so it has weight but never
/// lags the stick.
/// </summary>
public sealed class WizardSystem(Entity wizard, MaterialLayer layer) : ISystem
{
    /// <summary>Sub-Cells the Wizard walks per tick on open ground.</summary>
    public const int Speed = Position.SubCells * 3 / 4;

    /// <summary>Sub-Cells per tick the walk gains each tick toward the move intent: full speed from a stand in 3 ticks.</summary>
    public const int Acceleration = Speed / 3;

    /// <summary>Sub-Cells per tick the walk changes each tick once the move intent lets go or turns against it: a stop from full speed in 2 ticks, a turn back in 4.</summary>
    public const int Braking = Speed / 2;

    /// <summary>Radius of the Wizard's body in Cells.</summary>
    public const int Radius = 3;

    public void Update(Run run)
    {
        var world = run.World;
        var input = run.Input;
        ref var body = ref world.Get<Wizard>(wizard);
        ref var p = ref world.Get<Position>(wizard);
        var speed = Speed * FootingCatalog.At(layer, p.CellX, p.CellY).SpeedPercent / 100;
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
