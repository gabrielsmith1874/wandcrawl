using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Entities;

/// <summary>Movement per tick, in sub-cells (see <see cref="Position.SubCells"/>).</summary>
public record struct Velocity(int X, int Y) : IStateHashed
{
    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Y);
    }
}
