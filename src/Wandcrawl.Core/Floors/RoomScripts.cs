using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>A plain hall: flagstone and moss, low heaps of rubble, a brazier in each corner and statues by the north wall.</summary>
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
    }

    protected override Cell Interior(int x, int y) =>
        !IsClear(x, y) && Field(2, x, y, 3) > 228 ? Cell.Bare(MaterialId.Rubble, Raise(4)) : Paving(x, y);
}

/// <summary>A flooded room: a deep pool fills most of it, crossed by flagstone causeways along the lanes, moss grows round the rim and puddles lie by the walls.</summary>
public sealed class FloodedRoomScript : RoomScript
{
    public const int PoolDepth = 8;

    private const int PoolInset = 22;

    public FloodedRoomScript(RoomShape shape)
        : base(shape) => AddCornerBraziers(14);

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

/// <summary>An oil storeroom: slicks of spilt oil over the flagstone, heaps of broken crates and sand thrown down, braziers along the walls.</summary>
public sealed class OilStoreScript : RoomScript
{
    public OilStoreScript(RoomShape shape)
        : base(shape)
    {
        AddCornerBraziers(12);
        foreach (var y in (int[])[Inside.Top + 12, Inside.Bottom - 12])
        {
            if (!IsClear(Inside.Center.X, y))
            {
                Props.Add(new Prop(PropKind.Brazier, Inside.Center.X, y));
            }
        }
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

/// <summary>A pillared crypt: rows of masonry pillars hold up the roof, statues stand among them and water pools in the cracks.</summary>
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

                if (Roll(8, x, y) < 20)
                {
                    Props.Add(new Prop(PropKind.Statue, x, y + PillarHalf));
                }
                else
                {
                    _pillars.Add(Box.Around(x, y, x, y, PillarHalf));
                }
            }
        }

        AddCornerBraziers(16);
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

/// <summary>A cave: rough rock walls bulge in round a sandy floor, rock spurs stand up through it and puddles lie in its hollows.</summary>
public sealed class CaveScript : RoomScript
{
    private const int Bulge = 28;

    public CaveScript(RoomShape shape)
        : base(shape) => AddCornerBraziers(30);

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
