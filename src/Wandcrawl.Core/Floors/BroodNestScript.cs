using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Brood Mother's nest, the arena of Floor 1's Boss Room: broken pillars round the middle to hide
/// from her rings of Shots behind, shallow pools of oil in the corners for the Wizard's fire to light
/// under her, clutches of her eggs by the walls, silk spun over the floor, bones everywhere, braziers in
/// the corners and torches on the north wall. Nothing in it glows green, so her Shots stand out.
/// </summary>
public sealed class BroodNestScript : RoomScript
{
    private const int PillarHalf = 9;

    // How far the pillars stand from the middle, across and down, and how far the pools lie in from the corners, and their half sides.
    private const int PillarsAcross = 112;
    private const int PillarsDown = 54;
    private const int PoolIn = 60;
    private const int PoolWide = 26;
    private const int PoolHigh = 14;

    private readonly List<Box> _pillars = [];

    public BroodNestScript(RoomShape shape)
        : base(shape)
    {
        var (cx, cy) = shape.Center;
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(cx - PillarsAcross, cy - PillarsDown), (cx + PillarsAcross, cy - PillarsDown), (cx - PillarsAcross, cy + PillarsDown), (cx + PillarsAcross, cy + PillarsDown)])
        {
            if (Fits(x, y, PillarHalf + 2))
            {
                _pillars.Add(Box.Around(x, y, x, y, PillarHalf));
            }
        }

        // The braziers stand by the pools, so the oil shines and the pillars catch their light.
        AddCornerBraziers(PoolIn - PoolWide - 4);
        AlongNorthWall(PropKind.Torch, 3, 0);
        CobwebCorners();
        Scatter(PropKind.EggSac, 70, 30, 40, 7, (x, y) => NearWall(x, y, 30));
        Scatter(PropKind.Web, 73, 64, 30, 12);
        Scatter(PropKind.Bones, 76, 40, 30, 3);
        Scatter(PropKind.Crack, 79, 50, 25, 4);
        Scatter(PropKind.Pebbles, 82, 34, 25, 2);
    }

    /// <summary>The middles of the pools of oil, one in from each corner.</summary>
    private IEnumerable<(int X, int Y)> Pools =>
    [
        (Inside.Left + PoolIn, Inside.Top + PoolIn - 10), (Inside.Right - PoolIn, Inside.Top + PoolIn - 10),
        (Inside.Left + PoolIn, Inside.Bottom - PoolIn + 10), (Inside.Right - PoolIn, Inside.Bottom - PoolIn + 10),
    ];

    protected override Cell Interior(int x, int y)
    {
        foreach (var pillar in _pillars)
        {
            // Broken: a ragged crown, its south-east quarter snapped off low, fallen chunks heaped to the south and east.
            var (dx, dy) = (x - pillar.Center.X, y - pillar.Center.Y);
            var round = Math.Abs(dx) + Math.Abs(dy);
            if (pillar.Contains(x, y) && round <= (2 * PillarHalf) - 2 - (Field(17, x, y, 1) % 5))
            {
                return Cell.Bare(MaterialId.Masonry, dx > 0 && dy > 0 ? Raise(8) : WallTop);
            }

            if (round <= (2 * PillarHalf) + 4 + (dx > 0 || dy > 0 ? 4 : 0) && Field(14, x, y, 1) > 110)
            {
                return Cell.Bare(MaterialId.Rubble, Raise(3));
            }
        }

        if (!IsClear(x, y))
        {
            foreach (var (px, py) in Pools)
            {
                long ex = x - px, ey = y - py;
                var wobble = Field(15, x, y, 2) / 16;
                if ((ex * ex * PoolHigh * PoolHigh) + (ey * ey * PoolWide * PoolWide) <= (long)(PoolWide * PoolHigh) * (PoolWide * PoolHigh) * (100 + wobble) / 100)
                {
                    return Sunk(MaterialId.Oil, MaterialId.Flagstone, 2);
                }
            }

            if (NearWall(x, y, 18) && Field(16, x, y, 3) > 200)
            {
                return Cell.Bare(MaterialId.Rubble, Raise(4));
            }
        }

        return Paving(x, y);
    }
}
