using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Movement;

/// <summary>Marks the Wizard: which way it faces, the way it last moved, how fast it walks now and its Dodge Roll.</summary>
public record struct Wizard(bool FacingLeft) : IStateHashed
{
    /// <summary>The Wizard's width as drawn, in Cells. Doors and passages are sized from it.</summary>
    public const int Width = 16;

    /// <summary>The last nonzero move intent; (0, 0) before the Wizard first moves.</summary>
    public (sbyte X, sbyte Y) Heading { get; set; }

    /// <summary>How far the Wizard moved on the last tick, in sub-Cells: its walk speeds up and slows down from it.</summary>
    public (int X, int Y) Velocity { get; set; }

    /// <summary>Ticks left of the Dodge Roll; 0 when not rolling.</summary>
    public int Roll { get; set; }

    /// <summary>The way the Wizard rolls, in 1/<see cref="Raster.Turns.Whole"/> of a turn.</summary>
    public int RollAngle { get; set; }

    /// <summary>Ticks after a Dodge Roll before the next may start.</summary>
    public int RollRest { get; set; }

    public readonly bool Rolling => Roll > 0;

    /// <summary>Whether the Wizard is in the air, the first <see cref="WizardSystem.AirborneTicks"/> ticks of a Dodge Roll, where no touch or Shot hurts it.</summary>
    /// <remarks>The tick a roll starts already counts it down once, so its first tick leaves <see cref="Roll"/> one short of <see cref="WizardSystem.RollTicks"/>.</remarks>
    public readonly bool Airborne => Roll >= WizardSystem.RollTicks - WizardSystem.AirborneTicks;

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(FacingLeft ? 1 : 0);
        hasher.Add(Heading.X);
        hasher.Add(Heading.Y);
        hasher.Add(Velocity.X);
        hasher.Add(Velocity.Y);
        hasher.Add(Roll);
        hasher.Add(RollAngle);
        hasher.Add(RollRest);
    }
}
