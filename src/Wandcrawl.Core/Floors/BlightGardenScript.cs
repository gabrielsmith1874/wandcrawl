using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Carrion Bloom's garden, the arena of Floor 6's Boss Room: moss and grass over the flagstones, so every
/// thornvine it plants roots where it heals, until fire burns the garden away; four stone pillars round the
/// middle to shelter behind from its petals and its lash; a shallow pool toward each corner, reeds at its edge,
/// to put the Wizard out; mushrooms, bones and pebbles, braziers in the corners to burst its puffballs on, and
/// torches along the north wall. Nothing in it glows pink, so its Shots stand out.
/// </summary>
public sealed class BlightGardenScript : RoomScript
{
    private const int PillarHalf = 9;

    // How far the pillars stand from the middle, across and down.
    private const int PillarsAcross = 112;
    private const int PillarsDown = 60;

    // How far the pools lie from the middle, across and down, and their radius.
    private const int PoolsAcross = 176;
    private const int PoolsDown = 84;
    private const int PoolRadius = 18;

    private readonly List<Box> _pillars = [];

    public BlightGardenScript(RoomShape shape)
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
        AlongNorthWall(PropKind.Torch, 4, 0);
        Scatter(PropKind.Reeds, 113, 24, 60, 4, (x, y) => NearPool(x, y, PoolRadius + 10));
        Scatter(PropKind.Mushrooms, 101, 72, 25, 4);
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

        if (IsClear(x, y))
        {
            return Paving(x, y);
        }

        if (NearPool(x, y, PoolRadius))
        {
            return Sunk(MaterialId.Water, MaterialId.Flagstone, 2);
        }

        // Grass in patches over a carpet of moss, a little flagstone showing through.
        var growth = Field(23, x, y, 4);
        return growth > 150 ? Cell.Bare(MaterialId.Grass, Base) : growth > 50 ? Cell.Bare(MaterialId.Moss, Base) : Cell.Bare(MaterialId.Flagstone, Base);
    }

    private bool NearPool(int x, int y, int reach)
    {
        var (cx, cy) = Shape.Center;
        foreach (var (px, py) in (ReadOnlySpan<(int, int)>)[(cx - PoolsAcross, cy - PoolsDown), (cx + PoolsAcross, cy - PoolsDown), (cx - PoolsAcross, cy + PoolsDown), (cx + PoolsAcross, cy + PoolsDown)])
        {
            if (((x - px) * (x - px)) + ((y - py) * (y - py)) <= reach * reach)
            {
                return true;
            }
        }

        return false;
    }
}
