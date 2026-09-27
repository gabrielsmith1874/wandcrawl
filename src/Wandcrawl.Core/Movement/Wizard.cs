using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Movement;

/// <summary>Marks the Wizard: which way it faces, the way it last moved, how fast it walks now and its Blink.</summary>
public record struct Wizard(bool FacingLeft) : IStateHashed
{
    /// <summary>The Wizard's width as drawn, in Cells. Doors and passages are sized from it.</summary>
    public const int Width = 16;

    /// <summary>The last nonzero move intent; (0, 0) before the Wizard first moves.</summary>
    public (sbyte X, sbyte Y) Heading { get; set; }

    /// <summary>How far the Wizard moved on the last tick, in sub-Cells: its walk speeds up and slows down from it.</summary>
    public (int X, int Y) Velocity { get; set; }

    /// <summary>Ticks left before the Wizard reappears from a Blink; 0 when it is not vanished.</summary>
    public int Blink { get; set; }

    /// <summary>The way the Wizard blinks, in 1/<see cref="Raster.Turns.Whole"/> of a turn.</summary>
    public int BlinkAngle { get; set; }

    /// <summary>Ticks after a Blink before the next may start.</summary>
    public int BlinkRest { get; set; }

    /// <summary>Whether the Wizard has vanished in a Blink: not drawn, holding its Wand, and no touch, Shot or Lob hurts it.</summary>
    public readonly bool Vanished => Blink > 0;

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(FacingLeft ? 1 : 0);
        hasher.Add(Heading.X);
        hasher.Add(Heading.Y);
        hasher.Add(Velocity.X);
        hasher.Add(Velocity.Y);
        hasher.Add(Blink);
        hasher.Add(BlinkAngle);
        hasher.Add(BlinkRest);
    }
}
