using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// How a Room kind dresses its Room with props: scattered over dry open floor clear of the lanes and
/// the middle, hung along the north wall where no Door opens, and spun into the top corners. Placed by
/// noise fields of the site seed, never an Rng, and only as props, so the Cells and the State Hash
/// never change for them.
/// </summary>
public abstract partial class RoomScript
{
    /// <summary>
    /// Scatters props of <paramref name="kind"/>: one spot in <paramref name="chance"/> of 100 on a grid
    /// <paramref name="spacing"/> Cells apart, nudged by noise field <paramref name="salt"/>, where a box
    /// <paramref name="half"/> Cells round it lies on dry open floor clear of the lanes and the middle,
    /// and no other prop stands within half the spacing; only where <paramref name="where"/> holds, when given.
    /// </summary>
    protected void Scatter(PropKind kind, int salt, int spacing, int chance, int half, Func<int, int, bool>? where = null)
    {
        for (var gy = Inside.Top + (spacing / 2); gy < Inside.Bottom; gy += spacing)
        {
            for (var gx = Inside.Left + (spacing / 2); gx < Inside.Right; gx += spacing)
            {
                if (Roll(salt, gx, gy) >= chance)
                {
                    continue;
                }

                var x = gx + (Roll(salt + 1, gx, gy) * spacing / 200) - (spacing / 4);
                var y = gy + (Roll(salt + 2, gx, gy) * spacing / 200) - (spacing / 4);
                if (Fits(x, y, half) && Dry(x, y, half) && Apart(x, y, spacing / 2) && (where?.Invoke(x, y) ?? true))
                {
                    Props.Add(new Prop(kind, x, y));
                }
            }
        }
    }

    /// <summary>Hangs <paramref name="count"/> props of <paramref name="kind"/> evenly along the north wall, <paramref name="offset"/> Cells to the right, wherever the wall above is whole.</summary>
    protected void AlongNorthWall(PropKind kind, int count, int offset)
    {
        var y = Inside.Top + 1;
        for (var i = 0; i < count; i++)
        {
            var x = Inside.Left + (((2 * i) + 1) * Inside.Width / (2 * count)) + offset;
            if (Fits(x, y, 0) && !InDoorway(x, Inside.Top - 1) && !InDoorway(x - 6, Inside.Top - 1) && !InDoorway(x + 6, Inside.Top - 1) && Apart(x, y, 10))
            {
                Props.Add(new Prop(kind, x, y));
            }
        }
    }

    /// <summary>Whether (x, y) lies within <paramref name="reach"/> Cells of the Inside's edge.</summary>
    protected bool NearWall(int x, int y, int reach) => Math.Min(Math.Min(x - Inside.Left, Inside.Right - x), Math.Min(y - Inside.Top, Inside.Bottom - y)) < reach;

    /// <summary>Cobwebs in the Room's two top corners.</summary>
    protected void CobwebCorners()
    {
        if (Fits(Inside.Left + 3, Inside.Top + 3, 2))
        {
            Props.Add(new Prop(PropKind.CobwebLeft, Inside.Left, Inside.Top));
        }

        if (Fits(Inside.Right - 3, Inside.Top + 3, 2))
        {
            Props.Add(new Prop(PropKind.CobwebRight, Inside.Right, Inside.Top));
        }
    }

    /// <summary>Whether the Cells <paramref name="half"/> round (x, y) are open ground, dry and not flowing: no wall, pool or slick.</summary>
    protected bool Dry(int x, int y, int half)
    {
        for (var dy = -half; dy <= half; dy += Math.Max(1, half))
        {
            for (var dx = -half; dx <= half; dx += Math.Max(1, half))
            {
                var cell = Interior(x + dx, y + dy);
                if (!cell.IsBare || FootingCatalog.Of(cell).Impassable || MaterialCatalog.Get(cell.Material).Phase != MaterialPhase.Solid)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool Apart(int x, int y, int reach)
    {
        foreach (var prop in Props)
        {
            if (Math.Abs(prop.X - x) < reach && Math.Abs(prop.Y - y) < reach)
            {
                return false;
            }
        }

        return true;
    }
}
