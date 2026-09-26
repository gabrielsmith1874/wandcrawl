using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Materials;

/// <summary>
/// A Reaction rule: when a Cell of <paramref name="Active"/> touches a Cell of <paramref name="Other"/>,
/// with <paramref name="ChancePercent"/> per tick they become <paramref name="ActiveInto"/> and
/// <paramref name="OtherInto"/>. A product equal to its input leaves that Cell unchanged;
/// <see cref="MaterialId.None"/> clears the Cell back to its Ground.
/// </summary>
public sealed record ReactionRule(MaterialId Active, MaterialId Other, MaterialId ActiveInto, MaterialId OtherInto, int ChancePercent)
{
    /// <summary>Reacts only with <see cref="Other"/> lying over a different Ground, such as Ash left as Remains, never with a bare Cell of it such as burnt Ground.</summary>
    public bool OnlyOverGround { get; init; }
}

/// <summary>A Reaction that happened: the material pair and the world Cell of the <paramref name="Other"/> side.</summary>
public readonly record struct Reaction(MaterialId Active, MaterialId Other, int X, int Y) : IStateHashed
{
    public void AddTo(StateHasher hasher)
    {
        hasher.Add((int)Active);
        hasher.Add((int)Other);
        hasher.Add(X);
        hasher.Add(Y);
    }
}
