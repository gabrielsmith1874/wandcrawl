using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// A plain hall: flagstone and moss, low heaps of rubble, a brazier in each corner, statues by the north
/// wall flanked by torches, crimson banners along it, a rug in the middle, cracks, bones and cobwebs.
/// </summary>
public sealed class HallScript : RoomScript
{
    public HallScript(RoomShape shape)
        : base(shape)
    {
        AddCornerBraziers(22);
        for (var x = Inside.Left + (Inside.Width / 4); x < Inside.Right; x += Inside.Width / 2)
        {
            if (Fits(x, Inside.Top + 12, 6))
            {
                Props.Add(new Prop(PropKind.Statue, x, Inside.Top + 12));
            }
        }

        if (!shape.Exit)
        {
            Props.Add(new Prop(PropKind.Rug, shape.Center.X, shape.Center.Y));
        }

        AlongNorthWall(PropKind.Torch, 2, -14);
        AlongNorthWall(PropKind.Torch, 2, 14);
        AlongNorthWall(PropKind.Banner, 4, 0);
        CobwebCorners();
        Scatter(PropKind.Crack, 20, 44, 30, 4);
        Scatter(PropKind.Bones, 23, 60, 18, 3);
        Scatter(PropKind.Pebbles, 26, 36, 25, 2);
    }

    protected override Cell Interior(int x, int y) =>
        !IsClear(x, y) && Field(2, x, y, 3) > 228 ? Cell.Bare(MaterialId.Rubble, Raise(4)) : Paving(x, y);
}

/// <summary>A flooded room: a deep pool fills most of it, crossed by flagstone causeways along the lanes, moss and reeds grow round the rim, puddles lie by the walls and torches burn on the north wall.</summary>
public sealed class FloodedRoomScript : RoomScript
{
    public const int PoolDepth = 8;

    private const int PoolInset = 22;

    public FloodedRoomScript(RoomShape shape)
        : base(shape)
    {
        AddCornerBraziers(14);
        var pool = Inside.Inset(PoolInset);
        Scatter(PropKind.Reeds, 30, 14, 55, 1, (x, y) => InEllipse(pool, x, y, 9) && !InEllipse(pool, x, y, 2));
        AlongNorthWall(PropKind.Torch, 3, 0);
        Scatter(PropKind.Crack, 33, 48, 25, 4);
        Scatter(PropKind.Pebbles, 36, 34, 30, 2);
    }

    protected override Cell Interior(int x, int y)
    {
        if (IsClear(x, y))
        {
            return Paving(x, y);
        }

        var pool = Inside.Inset(PoolInset);
        if (InEllipse(pool, x, y, 0))
        {
            return Sunk(MaterialId.Water, MaterialId.Flagstone, PoolDepth);
        }

        if (InEllipse(pool, x, y, 8))
        {
            return Cell.Bare(MaterialId.Moss, Base);
        }

        return Field(3, x, y, 3) > 222 ? Sunk(MaterialId.Water, MaterialId.Flagstone, 2) : Paving(x, y);
    }

    /// <summary>Whether (x, y) lies within the ellipse filling <paramref name="box"/>, grown by <paramref name="grow"/> Cells.</summary>
    private static bool InEllipse(Box box, int x, int y, int grow)
    {
        long w = (box.Width / 2) + grow, h = (box.Height / 2) + grow;
        long dx = x - box.Center.X, dy = y - box.Center.Y;
        return w > 0 && h > 0 && (dx * dx * h * h) + (dy * dy * w * w) <= w * w * h * h;
    }
}

/// <summary>An oil storeroom: slicks of spilt oil over the flagstone, heaps of broken crates and sand thrown down, barrels and crates stacked by the walls, braziers along them.</summary>
public sealed class OilStoreScript : RoomScript
{
    public OilStoreScript(RoomShape shape)
        : base(shape)
    {
        AddCornerBraziers(12);
        foreach (var y in (int[])[Inside.Top + 12, Inside.Bottom - 12])
        {
            if (!IsClear(Inside.Center.X, y) && Dry(Inside.Center.X, y, 3))
            {
                Props.Add(new Prop(PropKind.Brazier, Inside.Center.X, y));
            }
        }

        Scatter(PropKind.Crates, 43, 30, 45, 7, (x, y) => NearWall(x, y, 16));
        Scatter(PropKind.Barrel, 40, 14, 50, 4, (x, y) => NearWall(x, y, 14) && Field(41, x, y, 5) > 150);
        Scatter(PropKind.Crack, 46, 46, 25, 4);
        Scatter(PropKind.Pebbles, 49, 34, 25, 2);
    }

    protected override Cell Interior(int x, int y)
    {
        if (!IsClear(x, y))
        {
            if (Field(4, x, y, 4) > 196 && Field(5, x, y, 2) > 60)
            {
                return Sunk(MaterialId.Oil, MaterialId.Flagstone, 2);
            }

            if (CrateAt(x, y))
            {
                return Cell.Bare(MaterialId.Rubble, Raise(5));
            }
        }

        return Field(6, x, y, 3) > 214 ? Cell.Bare(MaterialId.Sand, Base) : Paving(x, y);
    }

    /// <summary>Crates stacked in a row a little way in from each wall.</summary>
    private bool CrateAt(int x, int y)
    {
        var row = y - Inside.Top is >= 20 and < 30 || Inside.Bottom - y is >= 20 and < 30;
        var column = x - Inside.Left is >= 20 and < 30 || Inside.Right - x is >= 20 and < 30;
        return (row || column) && Field(7, x, y, 3) > 110;
    }
}

/// <summary>A pillared crypt: rows of masonry pillars hold up the roof, statues stand among them, stone coffins lie between, candles burn among urns and bones, cobwebs hang in the corners and water pools in the cracks.</summary>
public sealed class PillaredCryptScript : RoomScript
{
    private const int Spacing = 44;
    private const int PillarHalf = 5;

    private readonly List<Box> _pillars = [];

    public PillaredCryptScript(RoomShape shape)
        : base(shape)
    {
        for (var y = Inside.Top + Spacing - 8; y < Inside.Bottom - 16; y += Spacing)
        {
            for (var x = Inside.Left + (Spacing / 2) + ((Inside.Width % Spacing) / 2); x < Inside.Right - 16; x += Spacing)
            {
                if (!Fits(x, y, PillarHalf + 2))
                {
                    continue;
                }

                // A statue stands in for a pillar now and then, where the floor under it is dry.
                if (Roll(8, x, y) < 20)
                {
                    if (Dry(x, y + PillarHalf, 3))
                    {
                        Props.Add(new Prop(PropKind.Statue, x, y + PillarHalf));
                    }
                }
                else
                {
                    _pillars.Add(Box.Around(x, y, x, y, PillarHalf));
                }
            }
        }

        AddCornerBraziers(16);
        Scatter(PropKind.Coffin, 50, 46, 45, 7, (x, y) => NearWall(x, y, 22));
        Scatter(PropKind.Candles, 53, 40, 35, 2);
        Scatter(PropKind.Urn, 56, 34, 25, 3);
        Scatter(PropKind.Bones, 59, 40, 25, 3);
        CobwebCorners();
    }

    protected override Cell Interior(int x, int y)
    {
        foreach (var pillar in _pillars)
        {
            if (pillar.Contains(x, y))
            {
                return Cell.Bare(MaterialId.Masonry, WallTop);
            }
        }

        return !IsClear(x, y) && Field(9, x, y, 3) > 226 ? Sunk(MaterialId.Water, MaterialId.Flagstone, 2) : Paving(x, y);
    }
}

/// <summary>A cave: rough rock walls bulge in round a sandy floor, rock spurs and stalagmites stand up through it, glowing mushrooms grow in its dark and puddles lie in its hollows.</summary>
public sealed class CaveScript : RoomScript
{
    private const int Bulge = 28;

    public CaveScript(RoomShape shape)
        : base(shape)
    {
        AddCornerBraziers(30);
        Scatter(PropKind.Stalagmite, 60, 30, 40, 3, (x, y) => NearWall(x, y, 40));
        Scatter(PropKind.Mushrooms, 63, 36, 30, 2);
        Scatter(PropKind.Pebbles, 66, 24, 40, 2);
        Scatter(PropKind.Bones, 69, 60, 20, 3);
    }

    protected override Cell Interior(int x, int y)
    {
        if (!IsClear(x, y))
        {
            var depth = Math.Min(Math.Min(x - Inside.Left, Inside.Right - x), Math.Min(y - Inside.Top, Inside.Bottom - y));
            if (depth < Field(10, x, y, 4) * Bulge / 255 || Field(11, x, y, 2) > 244)
            {
                return Rock();
            }

            if (Field(12, x, y, 3) > 220)
            {
                return Sunk(MaterialId.Water, MaterialId.Sand, 2);
            }
        }

        return Field(13, x, y, 3) > 200 ? Cell.Bare(MaterialId.Rubble, Raise(2)) : Cell.Bare(MaterialId.Sand, Base);
    }

    protected override Cell Wall(int x, int y) => Rock();

    private Cell Rock() => Cell.Bare(MaterialId.Stone, WallTop);
}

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
