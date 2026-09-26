using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Movement;

/// <summary>Moves the Wizard's body by the Tick Input's move intent, slowed by Footing and stopped by impassable Cells.</summary>
public sealed class WizardSystem(Entity wizard, MaterialLayer layer) : ISystem
{
    /// <summary>Sub-Cells the Wizard walks per tick on open ground.</summary>
    public const int Speed = Position.SubCells * 3 / 4;

    /// <summary>Radius of the Wizard's body in Cells.</summary>
    public const int Radius = 3;

    public void Update(Run run)
    {
        var world = run.World;
        var input = run.Input;
        ref var body = ref world.Get<Wizard>(wizard);
        ref var p = ref world.Get<Position>(wizard);
        var speed = Speed * FootingCatalog.At(layer, p.CellX, p.CellY).SpeedPercent / 100;
        var (dx, dy) = Steering.Toward((long)input.MoveX * speed / TickInput.MoveMax, (long)input.MoveY * speed / TickInput.MoveMax, speed);
        p = Body.Walk(layer, p, dx, dy, Radius);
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
