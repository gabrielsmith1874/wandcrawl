using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Movement;

/// <summary>Marks the Wizard: which way it faces, the way it last moved and how fast it walks now.</summary>
public record struct Wizard(bool FacingLeft) : IStateHashed
{
    /// <summary>The Wizard's width as drawn, in Cells. Doors and passages are sized from it.</summary>
    public const int Width = 16;

    /// <summary>The last nonzero move intent; (0, 0) before the Wizard first moves.</summary>
    public (sbyte X, sbyte Y) Heading { get; set; }

    /// <summary>How far the Wizard moved on the last tick, in sub-Cells: its walk speeds up and slows down from it.</summary>
    public (int X, int Y) Velocity { get; set; }

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(FacingLeft ? 1 : 0);
        hasher.Add(Heading.X);
        hasher.Add(Heading.Y);
        hasher.Add(Velocity.X);
        hasher.Add(Velocity.Y);
    }
}
