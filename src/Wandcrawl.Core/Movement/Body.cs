using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Movement;

/// <summary>
/// A walker's body against the Material Layer: a circle of a radius in Cells, tested at its center
/// and at points around its rim at most about two Cells apart. Moves go in steps of at most one Cell
/// per axis, so no wall two Cells thick or more is ever crossed. A blocked step slides along the wall
/// it met, round boulders, corners and rough edges alike, and failing that moves one axis at a time.
/// A body already overlapping impassable Cells may make any move that overlaps no more, and one
/// whose center is walled in may move freely, so it is never trapped and never pushed deeper.
/// </summary>
public static class Body
{
    /// <summary>Largest radius with its own rim; larger bodies use this one.</summary>
    public const int MaxRadius = 32;

    private const int Sub = Position.SubCells;

    // Walls one blocked step may slide along: a floor and a knob on it, or the two sides of a corner.
    private const int Slides = 3;

    // The wall's normal is read on a ring this many Cells outside the body, so notches and knobs narrower than it read as flat wall.
    private const int NormalReach = 2;

    // A center in a wall outweighs any number of rim points.
    private const int CenterWeight = 1 << 16;

    private static readonly (int X, int Y)[][] Rims = [.. Enumerable.Range(0, MaxRadius + 1).Select(RimOf)];

    /// <summary>Whether a body of <paramref name="radius"/> at <paramref name="p"/> overlaps no impassable Cell.</summary>
    public static bool Fits(MaterialLayer layer, Position p, int radius) => Overlap(layer, p, radius, flying: false) == 0;

    /// <summary>Whether a body of <paramref name="radius"/> standing on world Cell (x, y) overlaps no impassable Cell.</summary>
    public static bool Fits(MaterialLayer layer, int x, int y, int radius) => Fits(layer, Position.FromCells(x, y), radius);

    /// <summary>Whether the center of a body at <paramref name="p"/> lies in an impassable Cell.</summary>
    public static bool Walled(MaterialLayer layer, Position p) => FootingCatalog.At(layer, p.CellX, p.CellY).Impassable;

    /// <summary>
    /// The Cell nearest (x, y) where a body of <paramref name="radius"/> fits, by rings of growing
    /// Chebyshev distance scanned row by row; (x, y) itself if none is within <paramref name="reach"/>.
    /// </summary>
    public static (int X, int Y) NearestFit(MaterialLayer layer, int x, int y, int radius, int reach = 64)
    {
        for (var r = 0; r <= reach; r++)
        {
            for (var dy = -r; dy <= r; dy++)
            {
                for (var dx = -r; dx <= r; dx++)
                {
                    if ((Math.Abs(dx) == r || Math.Abs(dy) == r) && Fits(layer, x + dx, y + dy, radius))
                    {
                        return (x + dx, y + dy);
                    }
                }
            }
        }

        return (x, y);
    }

    /// <summary>
    /// Moves a body of <paramref name="radius"/> by (dx, dy) sub-cells as far as the walls allow, sliding along them;
    /// when <paramref name="flying"/>, chasms are no walls, so it may end over one.
    /// </summary>
    public static Position Walk(MaterialLayer layer, Position p, int dx, int dy, int radius, bool flying = false)
    {
        if (dx == 0 && dy == 0)
        {
            return p;
        }

        var steps = Math.Max(1, (Math.Max(Math.Abs(dx), Math.Abs(dy)) + Sub - 1) / Sub);
        var overlap = Overlap(layer, p, radius, flying);
        for (var s = 0; s < steps; s++)
        {
            var sx = (int)(((long)dx * (s + 1) / steps) - ((long)dx * s / steps));
            var sy = (int)(((long)dy * (s + 1) / steps) - ((long)dy * s / steps));
            if (!TryMove(layer, ref p, ref overlap, sx, sy, radius, flying) && !Slide(layer, ref p, ref overlap, sx, sy, radius, flying))
            {
                // One axis at a time; a slip stands in for the whole step, so the other axis cannot take it back.
                if (sx != 0 && TryMove(layer, ref p, ref overlap, sx, 0, radius, flying))
                {
                    TryMove(layer, ref p, ref overlap, 0, sy, radius, flying);
                }
                else if (!Slip(layer, ref p, ref overlap, sx, 0, radius, Math.Sign(sy), flying) && !TryMove(layer, ref p, ref overlap, 0, sy, radius, flying))
                {
                    Slip(layer, ref p, ref overlap, 0, sy, radius, Math.Sign(sx), flying);
                }
            }
        }

        return p;
    }

    /// <summary>
    /// Moves along the walls a blocked step met: the step less its part along the normal of the rim
    /// points it would put in a wall, again from each wall the slide meets, up to <see cref="Slides"/>
    /// times. A step nearly head on into a wall stays blocked.
    /// </summary>
    private static bool Slide(MaterialLayer layer, ref Position p, ref int overlap, int sx, int sy, int radius, bool flying)
    {
        var rim = Rims[Math.Clamp(radius + NormalReach, 0, MaxRadius)];
        var length = ((long)sx * sx) + ((long)sy * sy);
        for (var i = 0; i < Slides; i++)
        {
            long nx = 0, ny = 0;
            foreach (var (ox, oy) in rim)
            {
                if (Blocks(layer, (p.X + sx + ox) >> Position.SubCellShift, (p.Y + sy + oy) >> Position.SubCellShift, flying))
                {
                    (nx, ny) = (nx - ox, ny - oy);
                }
            }

            var into = (sx * nx) + (sy * ny);
            var normal = (nx * nx) + (ny * ny);
            if (into >= 0 || normal == 0)
            {
                return false;
            }

            (sx, sy) = ((int)(sx - (nx * into / normal)), (int)(sy - (ny * into / normal)));

            // A slide under a quarter of the step is rounding on a wall met head on.
            if (16 * (((long)sx * sx) + ((long)sy * sy)) < length)
            {
                return false;
            }

            if (TryMove(layer, ref p, ref overlap, sx, sy, radius, flying))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// For a step along one axis blocked by a corner catching only the body's edge: slips sideways
    /// toward the nearer side where the step is free, the <paramref name="prefer"/> side first at equal
    /// distance. Returns whether it slipped.
    /// </summary>
    private static bool Slip(MaterialLayer layer, ref Position p, ref int overlap, int ax, int ay, int radius, int prefer, bool flying)
    {
        if (ax == 0 && ay == 0)
        {
            return false;
        }

        var (sx, sy) = (ay != 0 ? 1 : 0, ax != 0 ? 1 : 0);
        var step = Math.Abs(ax + ay);
        var first = prefer == 0 ? 1 : prefer;
        for (var k = 1; k <= Math.Max(1, (radius + 1) / 2); k++)
        {
            foreach (var sign in (ReadOnlySpan<int>)[first, -first])
            {
                var (ox, oy) = (sign * sx * k * Sub, sign * sy * k * Sub);
                if (Allowed(Overlap(layer, new Position(p.X + ox, p.Y + oy), radius, flying), overlap) && Allowed(Overlap(layer, new Position(p.X + ox + ax, p.Y + oy + ay), radius, flying), overlap))
                {
                    return TryMove(layer, ref p, ref overlap, sign * sx * Math.Min(step, k * Sub), sign * sy * Math.Min(step, k * Sub), radius, flying);
                }
            }
        }

        return false;
    }

    private static bool TryMove(MaterialLayer layer, ref Position p, ref int overlap, int ax, int ay, int radius, bool flying)
    {
        var next = new Position(p.X + ax, p.Y + ay);
        var o = Overlap(layer, next, radius, flying);
        if (!Allowed(o, overlap))
        {
            return false;
        }

        (p, overlap) = (next, o);
        return true;
    }

    private static bool Allowed(int after, int before) => after == 0 || before >= CenterWeight || after <= before;

    /// <summary>Center and rim points of a body at <paramref name="p"/> in a Cell that blocks it.</summary>
    private static int Overlap(MaterialLayer layer, Position p, int radius, bool flying)
    {
        var count = Blocks(layer, p.CellX, p.CellY, flying) ? CenterWeight : 0;
        foreach (var (ox, oy) in Rims[Math.Clamp(radius, 0, MaxRadius)])
        {
            if (Blocks(layer, (p.X + ox) >> Position.SubCellShift, (p.Y + oy) >> Position.SubCellShift, flying))
            {
                count++;
            }
        }

        return count;
    }

    private static bool Blocks(MaterialLayer layer, int x, int y, bool flying)
    {
        var footing = FootingCatalog.At(layer, x, y);
        return flying ? footing.StopsFlight : footing.Impassable;
    }

    /// <summary>Rim points of a body of <paramref name="radius"/> Cells, in sub-cells, at most about two Cells apart.</summary>
    private static (int X, int Y)[] RimOf(int radius)
    {
        if (radius == 0)
        {
            return [];
        }

        var count = 4 * Math.Max(2, ((radius * 355 / 113) + 3) / 4);
        return [.. Enumerable.Range(0, count).Select(i =>
        {
            var (sin, cos) = IntMath.SinCos(i * Turns.Whole / count);
            return ((int)IntMath.Scale(radius * Sub, sin), (int)IntMath.Scale(radius * Sub, -cos));
        })];
    }
}
