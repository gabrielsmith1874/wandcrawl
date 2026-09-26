namespace Wandcrawl.Core.Materials;

/// <summary>The position of a chunk in chunks. Ordered row by row, which fixes every iteration over chunks.</summary>
public readonly record struct ChunkCoord(int X, int Y) : IComparable<ChunkCoord>
{
    public const int SizeShift = 6;

    /// <summary>Cells along one side of a chunk.</summary>
    public const int Size = 1 << SizeShift;

    public const int Mask = Size - 1;

    public const int CellCount = Size * Size;

    public int OriginX => X << SizeShift;

    public int OriginY => Y << SizeShift;

    /// <summary>The chunk holding world Cell (<paramref name="x"/>, <paramref name="y"/>), including negative coordinates.</summary>
    public static ChunkCoord Of(int x, int y) => new(x >> SizeShift, y >> SizeShift);

    /// <summary>Index of world Cell (<paramref name="x"/>, <paramref name="y"/>) inside its chunk, row-major.</summary>
    public static int IndexOf(int x, int y) => ((y & Mask) << SizeShift) | (x & Mask);

    public static bool operator <(ChunkCoord left, ChunkCoord right) => left.CompareTo(right) < 0;

    public static bool operator >(ChunkCoord left, ChunkCoord right) => left.CompareTo(right) > 0;

    public static bool operator <=(ChunkCoord left, ChunkCoord right) => left.CompareTo(right) <= 0;

    public static bool operator >=(ChunkCoord left, ChunkCoord right) => left.CompareTo(right) >= 0;

    public int CompareTo(ChunkCoord other) => Y != other.Y ? Y.CompareTo(other.Y) : X.CompareTo(other.X);
}
