using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Generation;

/// <summary>
/// Where one Structure stands: its center Cell, the half sides of its footprint, the Height its
/// Structure Script builds on and the seed that varies it. <see cref="Id"/> is unique per Structure
/// and stable for the seed.
/// </summary>
public readonly record struct StructureSite(int X, int Y, int HalfWidth, int HalfHeight, byte Height, ulong Seed, long Id) : IStateHashed
{
    public int Left => X - HalfWidth;

    public int Right => X + HalfWidth;

    public int Top => Y - HalfHeight;

    public int Bottom => Y + HalfHeight;

    public bool Contains(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;

    /// <summary>Whether the footprint overlaps the rectangle, all bounds inclusive.</summary>
    public bool Touches(int left, int top, int right, int bottom) => Left <= right && Right >= left && Top <= bottom && Bottom >= top;

    /// <summary>Cells from (x, y) to the footprint along the farther axis; 0 inside it.</summary>
    public int DistanceOutside(int x, int y) => Math.Max(0, Math.Max(Math.Max(Left - x, x - Right), Math.Max(Top - y, y - Bottom)));

    /// <summary>Cells from (x, y), inside the footprint, to its nearest edge; 0 on the edge.</summary>
    public int DepthInside(int x, int y) => Math.Min(Math.Min(x - Left, Right - x), Math.Min(y - Top, Bottom - y));

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(X);
        hasher.Add(Y);
        hasher.Add(Id);
    }
}
