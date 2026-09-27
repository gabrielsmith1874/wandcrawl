using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Rime Lich's sanctum, the arena of Floor 3's Boss Room: four stone pillars round the middle to shelter
/// behind from its spirals, a round pool of deep water rimmed in ice toward each corner, for the Wizard's
/// fire to boil into steam that its Shots cannot cross, a ring of glass inlaid in the flagstones round the
/// middle, frost gathered by the walls, braziers in the corners and candles along the north wall. Nothing
/// in it glows pink, so its Shots stand out.
/// </summary>
public sealed class RimeSanctumScript : RoomScript
{
    private const int PillarHalf = 9;

    // How far the pillars stand from the middle, across and down.
    private const int PillarsAcross = 96;
    private const int PillarsDown = 64;

    // How far the pools lie from the middle, across and down, their radius and the width of their rim of ice.
    private const int PoolsAcross = 176;
    private const int PoolsDown = 84;
    private const int PoolRadius = 20;
    private const int Rim = 5;

    // The radius of the ring of glass round the middle, and its width.
    private const int Ring = 112;
    private const int RingWidth = 3;

    private readonly List<Box> _pillars = [];

    public RimeSanctumScript(RoomShape shape)
        : base(shape)
    {
        var (cx, cy) = shape.Center;
        foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)[(-PillarsAcross, -PillarsDown), (PillarsAcross, -PillarsDown), (-PillarsAcross, PillarsDown), (PillarsAcross, PillarsDown)])
        {
            if (Fits(cx + dx, cy + dy, PillarHalf + 2))
            {
                _pillars.Add(Box.Around(cx + dx, cy + dy, cx + dx, cy + dy, PillarHalf));
            }
        }

        AddCornerBraziers(24);
        AlongNorthWall(PropKind.Candles, 4, 0);
        Scatter(PropKind.Stalagmite, 101, 60, 35, 5, (x, y) => NearWall(x, y, 28));
        Scatter(PropKind.Crack, 104, 44, 30, 4);
        Scatter(PropKind.Bones, 107, 56, 20, 3);
        Scatter(PropKind.Pebbles, 110, 30, 25, 2);
    }

    protected override Cell Wall(int x, int y) => Cell.Bare(MaterialId.Stone, WallTop);

    protected override Cell Interior(int x, int y)
    {
        foreach (var pillar in _pillars)
        {
            // Square, its crown a little higher than its plinth, so the edge reads from above.
            if (pillar.Contains(x, y))
            {
                return Cell.Bare(MaterialId.Stone, pillar.Inset(2).Contains(x, y) ? WallTop : Raise(StructureScript.WallRise - 4));
            }
        }

        if (!IsClear(x, y))
        {
            var (cx, cy) = Shape.Center;
            foreach (var (px, py) in (ReadOnlySpan<(int, int)>)[(cx - PoolsAcross, cy - PoolsDown), (cx + PoolsAcross, cy - PoolsDown), (cx - PoolsAcross, cy + PoolsDown), (cx + PoolsAcross, cy + PoolsDown)])
            {
                var near = ((x - px) * (x - px)) + ((y - py) * (y - py));
                if (near <= PoolRadius * PoolRadius)
                {
                    return Sunk(MaterialId.Water, MaterialId.Flagstone, 3);
                }

                if (near <= (PoolRadius + Rim) * (PoolRadius + Rim))
                {
                    return Cell.Bare(MaterialId.Ice, Base);
                }
            }

            var round = ((x - cx) * (x - cx)) + ((y - cy) * (y - cy));
            if (round >= Ring * Ring && round < (Ring + RingWidth) * (Ring + RingWidth))
            {
                return Cell.Bare(MaterialId.Glass, Base);
            }

            if (NearWall(x, y, 14) && Field(19, x, y, 3) > 180)
            {
                return Cell.Bare(MaterialId.Ice, Base);
            }
        }

        return Cell.Bare(MaterialId.Flagstone, Base);
    }
}
