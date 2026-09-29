using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// The Wizard's Wand, stepped every tick by the held cast input. While the cast input is held the
/// Wizard faces the way it aims; each cast launches its main group from the orb of the Wand, which
/// floats <see cref="Reach"/> Cells from the Wizard along the Aim, each Projectile turned by its Spread. While the
/// Wizard stands in a Mana Pool of <paramref name="layer"/> the Wand charges <see cref="PoolCharge"/> percent as fast.
/// </summary>
public sealed class WandSystem(Entity wizard, Wand wand, ProjectileSystem projectiles, MaterialLayer? layer = null) : ISystem
{
    /// <summary>How far the Wand's orb floats from the Wizard along the Aim, in Cells, <see cref="Projectile.Height"/> above the ground.</summary>
    public const int Reach = 15;

    /// <summary>How fast the Wand charges while the Wizard stands in a Mana Pool, in percent of its Mana Charge Speed.</summary>
    public const int PoolCharge = 400;

    public Wand Wand { get; } = wand;

    /// <summary>The cast of the last tick, or null.</summary>
    public CastResult? LastCast { get; private set; }

    /// <summary>The ground point under the Wand's orb of a Wizard standing at <paramref name="feet"/> and aiming at <paramref name="aim"/>.</summary>
    public static Position Orb(Position feet, int aim)
    {
        var (x, y) = IntMath.Around(0, 0, Reach * Position.SubCells, aim);
        return new Position(feet.X + x, feet.Y + y);
    }

    public void Update(Run run)
    {
        var input = run.Input;
        ref var body = ref run.World.Get<Wizard>(wizard);

        // A Blink holds the Wand, which still charges.
        var held = input.Has(InputActions.Cast) && !body.Vanished;
        var aim = ((input.Aim % Turns.Whole) + Turns.Whole) % Turns.Whole;
        if (held && aim % (Turns.Whole / 2) != 0)
        {
            body.FacingLeft = aim > Turns.Whole / 2;
        }

        var feet = run.World.Get<Position>(wizard);
        var pooled = layer is not null && layer.TryGetCell(feet.CellX, feet.CellY, out var cell) && cell.Material == MaterialId.ManaPool;
        LastCast = Wand.Step(held, pooled ? PoolCharge : 100);
        if (LastCast is null)
        {
            return;
        }

        var orb = Orb(feet, aim);
        foreach (var projectile in LastCast.Projectiles)
        {
            projectiles.Cast(run.World, feet, orb, aim + projectile.Offset, projectile);
        }
    }
}
