using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Cinder Colossus's crucible, the arena of Floor 2's Boss Room: square pillars standing out over
/// the floor, to bait its charges into, a tall quenching trough of water either side of the middle
/// between them, to put out the fire of its burning oil, slag heaped by the walls, cracked flagstones and
/// scattered bones, braziers in the corners and torches on the north wall. Nothing in it glows pink,
/// so its Shots stand out.
/// </summary>
public sealed class CrucibleScript : RoomScript
{
    private const int PillarHalf = 10;

    // How far the troughs lie from the middle, across, and their half sides: tall, so a lane to a Door leaves water either side.
    private const int TroughAcross = 150;
    private const int TroughWide = 14;
    private const int TroughHigh = 38;

    private readonly List<Box> _pillars = [];

    public CrucibleScript(RoomShape shape)
        : base(shape)
    {
        var (cx, cy) = shape.Center;

        // Two pillars flank each trough; two more stand either side of the middle, north and south.
        foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(-TroughAcross, -62), (TroughAcross, -62), (-TroughAcross, 62), (TroughAcross, 62), (-64, -90), (64, -90), (-64, 90), (64, 90)])
        {
            if (Fits(cx + dx, cy + dy, PillarHalf + 2))
            {
                _pillars.Add(Box.Around(cx + dx, cy + dy, cx + dx, cy + dy, PillarHalf));
            }
        }

        AddCornerBraziers(24);
        AlongNorthWall(PropKind.Torch, 4, 0);
        Scatter(PropKind.Crack, 91, 44, 35, 4);
        Scatter(PropKind.Bones, 94, 56, 20, 3);
        Scatter(PropKind.Pebbles, 97, 30, 30, 2);
    }

    protected override Cell Interior(int x, int y)
    {
        foreach (var pillar in _pillars)
        {
            // Square, its crown a little higher than its plinth, so the edge reads from above.
            if (pillar.Contains(x, y))
            {
                return Cell.Bare(MaterialId.Masonry, pillar.Inset(2).Contains(x, y) ? WallTop : Raise(StructureScript.WallRise - 4));
            }
        }

        if (!IsClear(x, y))
        {
            var (cx, cy) = Shape.Center;
            foreach (var tx in (ReadOnlySpan<int>)[cx - TroughAcross, cx + TroughAcross])
            {
                if (Math.Abs(x - tx) <= TroughWide && Math.Abs(y - cy) <= TroughHigh)
                {
                    return Sunk(MaterialId.Water, MaterialId.Flagstone, 3);
                }
            }

            if (NearWall(x, y, 16) && Field(18, x, y, 3) > 190)
            {
                return Cell.Bare(MaterialId.Rubble, Raise(4));
            }
        }

        return Cell.Bare(MaterialId.Flagstone, Base);
    }
}
