namespace Wandcrawl.Core.Materials;

/// <summary>A rectangle of world Cells, all bounds inclusive.</summary>
public readonly record struct CellBox(int Left, int Top, int Right, int Bottom)
{
    public int CenterX => (Left + Right) / 2;

    public int CenterY => (Top + Bottom) / 2;

    public bool Contains(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}
