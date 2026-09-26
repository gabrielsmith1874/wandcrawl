using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Generation;

/// <summary>
/// The hand-built test Room, the same at every seed: flagstone under masonry walls, the north wall
/// thick enough to show its face, with a doorway in its middle between two statues; a brazier in
/// each corner; a sunken pool of water, a slick of oil (<see cref="Flame"/> marks where it is lit), a patch of sand,
/// a strip of ice, moss creeping over the floor and two low heaps of rubble.
/// </summary>
public sealed class TestRoomScript() : StructureScript(Footprint)
{
    /// <summary>Height of the ground inside the walls.</summary>
    public const byte GroundHeight = 64;

    public const int NorthWall = 28;
    public const int Wall = 10;

    /// <summary>Half the width of the doorway through the north wall.</summary>
    public const int DoorHalf = 18;

    private static readonly StructureSite Footprint = new(0, 0, 232, 142, GroundHeight, 0x7e57, 1);

    private static readonly (int X, int Y, int HalfWidth, int HalfHeight) Pool = (-120, 40, 46, 26);
    private static readonly (int X, int Y, int HalfWidth, int HalfHeight) Slick = (120, 50, 40, 22);
    private static readonly (int X, int Y, int HalfWidth, int HalfHeight) Sand = (0, 95, 36, 14);
    private static readonly (int X, int Y, int HalfWidth, int HalfHeight) Frost = (-60, 102, 22, 7);
    private static readonly (int X, int Y, int HalfWidth, int HalfHeight)[] Heaps = [(-60, -40, 9, 5), (70, -30, 10, 6)];

    /// <summary>The west end of the oil slick, where a scene sets it alight.</summary>
    public static CellBox Flame { get; } = new(80, 44, 92, 56);

    /// <summary>Where the Wizard starts.</summary>
    public static (int X, int Y) Start { get; } = (0, 10);

    /// <summary>The floor inside the walls, all bounds inclusive.</summary>
    public static CellBox Inside { get; } = new(Footprint.Left + Wall, Footprint.Top + NorthWall, Footprint.Right - Wall, Footprint.Bottom - Wall);

    /// <summary>The Room's footprint, walls included.</summary>
    public static CellBox Bounds { get; } = new(Footprint.Left, Footprint.Top, Footprint.Right, Footprint.Bottom);

    /// <summary>The props: a brazier in each corner and a statue either side of the doorway.</summary>
    public static IReadOnlyList<Prop> Fixtures { get; } =
    [
        new(PropKind.Brazier, Inside.Left + 30, Inside.Top + 22),
        new(PropKind.Brazier, Inside.Right - 30, Inside.Top + 22),
        new(PropKind.Brazier, Inside.Left + 30, Inside.Bottom - 16),
        new(PropKind.Brazier, Inside.Right - 30, Inside.Bottom - 16),
        new(PropKind.Statue, -DoorHalf - 22, Inside.Top + 8),
        new(PropKind.Statue, DoorHalf + 22, Inside.Top + 8),
    ];

    public override Cell CellAt(int x, int y, Cell land)
    {
        var doorway = Math.Abs(x) < DoorHalf && y < Inside.Top;
        if (!Inside.Contains(x, y) && !doorway)
        {
            return Cell.Bare(MaterialId.Masonry, WallTop);
        }

        if (In(Pool, x, y))
        {
            return Sunk(MaterialId.Water, MaterialId.Sand, 8);
        }

        if (In(Slick, x, y))
        {
            return Sunk(MaterialId.Oil, MaterialId.Flagstone, 2);
        }

        if (In(Sand, x, y))
        {
            return Cell.Bare(MaterialId.Sand, GroundHeight);
        }

        if (In(Frost, x, y))
        {
            return Sunk(MaterialId.Ice, MaterialId.Flagstone, 1);
        }

        foreach (var heap in Heaps)
        {
            if (In(heap, x, y))
            {
                return Cell.Bare(MaterialId.Rubble, Raise(4));
            }
        }

        return Field(1, x, y, 4) > 200 ? Cell.Bare(MaterialId.Moss, GroundHeight) : Cell.Bare(MaterialId.Flagstone, GroundHeight);
    }

    private static bool In((int X, int Y, int HalfWidth, int HalfHeight) e, int x, int y)
    {
        long dx = x - e.X, dy = y - e.Y, w = e.HalfWidth, h = e.HalfHeight;
        return (dx * dx * h * h) + (dy * dy * w * w) <= w * w * h * h;
    }
}

/// <summary>Solid rock at cliff height, what lies around the Rooms.</summary>
public sealed class RockChunks : IChunkSource
{
    public const byte Height = 150;

    public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells) => cells.Fill(Cell.Bare(MaterialId.Stone, Height));
}
