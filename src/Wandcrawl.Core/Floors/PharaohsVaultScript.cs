using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Hollow Pharaoh's vault, the arena of Floor 4's Boss Room: a floor of sand it swims through, four
/// masonry obelisks round the middle to shelter behind from its Walls, a ring of glass inlaid round the
/// middle, which it cannot swim through, two spark coils on the ring that glaze more of the sand round them
/// as the fight goes on, a shallow pool of oil toward each corner for the Wizard's fire, sarcophagi and urns
/// by the walls, braziers in the corners and torches on the north wall. Nothing in it glows pink, so its
/// Shots stand out.
/// </summary>
public sealed class PharaohsVaultScript : RoomScript
{
    private const int ObeliskHalf = 8;

    // How far the obelisks stand from the middle, across and down.
    private const int ObelisksAcross = 120;
    private const int ObelisksDown = 70;

    // The radius of the ring of glass round the middle, and its width.
    private const int Ring = 72;
    private const int RingWidth = 6;

    // How far the pools of oil lie from the middle, across and down, and their radius.
    private const int PoolsAcross = 186;
    private const int PoolsDown = 96;
    private const int PoolRadius = 14;

    // The spark coils on the ring: how often they fire, and how far their sparks reach.
    private const int CoilPeriod = 600;
    private const int CoilReach = 10;

    private readonly List<Box> _obelisks = [];

    public PharaohsVaultScript(RoomShape shape)
        : base(shape)
    {
        var (cx, cy) = shape.Center;
        foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(-ObelisksAcross, -ObelisksDown), (ObelisksAcross, -ObelisksDown), (-ObelisksAcross, ObelisksDown), (ObelisksAcross, ObelisksDown)])
        {
            if (Fits(cx + dx, cy + dy, ObeliskHalf + 2))
            {
                _obelisks.Add(Box.Around(cx + dx, cy + dy, cx + dx, cy + dy, ObeliskHalf));
            }
        }

        // On two of the ring's diagonals clear of every lane, firing half a period apart.
        var diagonal = (Ring + (RingWidth / 2)) * 7 / 10;
        foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(-diagonal, -diagonal), (diagonal, diagonal), (diagonal, -diagonal), (-diagonal, diagonal)])
        {
            if (Vents.Count < 2 && Fits(cx + dx, cy + dy, CoilReach))
            {
                Vents.Add(new Vent(cx + dx, cy + dy, MaterialId.Spark, CoilPeriod, Vents.Count * CoilPeriod / 2, 3, CoilReach));
            }
        }

        AddCornerBraziers(24);
        AlongNorthWall(PropKind.Torch, 4, 0);
        Scatter(PropKind.Coffin, 121, 90, 60, 8, (x, y) => NearWall(x, y, 24));
        Scatter(PropKind.Urn, 124, 50, 30, 4, (x, y) => NearWall(x, y, 30));
        Scatter(PropKind.Bones, 127, 56, 20, 3);
        Scatter(PropKind.Crack, 130, 44, 25, 4);
    }

    protected override Cell Interior(int x, int y)
    {
        foreach (var obelisk in _obelisks)
        {
            // Square, its capstone higher than its base, so the edge reads from above.
            if (obelisk.Contains(x, y))
            {
                return Cell.Bare(MaterialId.Masonry, obelisk.Inset(3).Contains(x, y) ? WallTop : Raise(StructureScript.WallRise - 4));
            }
        }

        if (!IsClear(x, y))
        {
            var (cx, cy) = Shape.Center;
            foreach (var (px, py) in (ReadOnlySpan<(int, int)>)[(cx - PoolsAcross, cy - PoolsDown), (cx + PoolsAcross, cy - PoolsDown), (cx - PoolsAcross, cy + PoolsDown), (cx + PoolsAcross, cy + PoolsDown)])
            {
                if (((x - px) * (x - px)) + ((y - py) * (y - py)) <= PoolRadius * PoolRadius)
                {
                    return Sunk(MaterialId.Oil, MaterialId.Rubble, 3);
                }
            }

            var round = ((x - cx) * (x - cx)) + ((y - cy) * (y - cy));
            if (round >= Ring * Ring && round < (Ring + RingWidth) * (Ring + RingWidth))
            {
                return Cell.Bare(MaterialId.Glass, Base);
            }

            if (NearWall(x, y, 12) && Field(21, x, y, 3) > 190)
            {
                return Cell.Bare(MaterialId.Flagstone, Base);
            }
        }

        return Cell.Bare(MaterialId.Sand, Base);
    }
}
