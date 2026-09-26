using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// The Wizard's Wand, stepped every tick by the held cast input. While the cast input is held the
/// Wizard faces the way it aims; each cast launches its main group from the Wizard's held focus
/// along the Aim, each Projectile turned by its Spread.
/// </summary>
public sealed class WandSystem(Entity wizard, Wand wand) : ISystem
{
    /// <summary>The held focus lies this many Cells to the side the Wizard faces, <see cref="Projectile.Height"/> above its feet.</summary>
    public const int FocusSide = 5;

    public Wand Wand { get; } = wand;

    /// <summary>The cast of the last tick, or null.</summary>
    public CastResult? LastCast { get; private set; }

    /// <summary>The ground point under the held focus of a Wizard standing at <paramref name="feet"/>.</summary>
    public static Position Focus(Position feet, bool facingLeft) =>
        feet with { X = feet.X + ((facingLeft ? -FocusSide : FocusSide) * Position.SubCells) };

    public void Update(Run run)
    {
        var input = run.Input;
        ref var body = ref run.World.Get<Wizard>(wizard);

        // A Dodge Roll holds the Wand, which still charges.
        var held = input.Has(InputActions.Cast) && !body.Rolling;
        var aim = ((input.Aim % Turns.Whole) + Turns.Whole) % Turns.Whole;
        if (held && aim % (Turns.Whole / 2) != 0)
        {
            body.FacingLeft = aim > Turns.Whole / 2;
        }

        LastCast = Wand.Step(held);
        if (LastCast is null)
        {
            return;
        }

        var from = Focus(run.World.Get<Position>(wizard), body.FacingLeft);
        foreach (var projectile in LastCast.Projectiles)
        {
            ProjectileSystem.Launch(run.World, from, aim + projectile.Offset, projectile);
        }
    }
}
