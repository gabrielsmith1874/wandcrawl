using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Entities;

/// <summary>An Entity's place on the Material Layer, in fixed-point sub-cells (<see cref="SubCells"/> per Cell).</summary>
public record struct Position(int X, int Y) : IStateHashed
{
    public const int SubCellShift = 8;
    public const int SubCells = 1 << SubCellShift;

    public readonly int CellX => X >> SubCellShift;

    public readonly int CellY => Y >> SubCellShift;

    public static Position FromCells(int x, int y) => new(x << SubCellShift, y << SubCellShift);

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Y);
    }
}
