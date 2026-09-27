using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// What a Room Script builds a Room from: its index on the Floor, its bounds (walls included), the
/// open floor inside them, its Doors, its seed, and whether the Floor's exit stairs go down in it.
/// </summary>
public sealed record RoomShape(int Index, Box Bounds, Box Inside, IReadOnlyList<DoorPlan> Doors, ulong Seed, bool Exit)
{
    /// <summary>Half the width of the clear lane from the middle of a Room to each of its Doors.</summary>
    public const int LaneHalf = FloorPlan.DoorHalf;

    /// <summary>Half the side of the clear square in the middle of a Room, where the Wizard starts or the exit stairs go down.</summary>
    public const int MiddleHalf = 40;

    /// <summary>Rows of each step of the exit stairs, and how far each goes down.</summary>
    public const int StepRows = 8;

    public const int StepDrop = 16;

    public const int Steps = 4;

    /// <summary>Cells across the exit stairs.</summary>
    public const int StairsWidth = 40;

    public (int X, int Y) Center => Inside.Center;

    /// <summary>The exit stairs: <see cref="Steps"/> steps going down southward, so their risers face the view, in the middle of the Room.</summary>
    public Box Stairs => new(Center.X - (StairsWidth / 2), Center.Y - (Steps * StepRows / 2), Center.X + (StairsWidth / 2) - 1, Center.Y + (Steps * StepRows / 2) - 1);

    /// <summary>The foot of the exit stairs, where the Wizard leaves the Floor.</summary>
    public Box Landing => Stairs with { Top = Stairs.Bottom - StepRows + 1 };

    /// <summary>
    /// The way from the middle of the Room to the inner edge of <paramref name="door"/>, in straight
    /// runs: the middle, the turn, then the Cell of the Inside at the Door's middle.
    /// </summary>
    public ((int X, int Y) Middle, (int X, int Y) Turn, (int X, int Y) Mouth) Way(DoorPlan door)
    {
        var (dx, dy) = door.Center;
        return door.Side switch
        {
            Side.North => (Center, (dx, Center.Y), (dx, Inside.Top)),
            Side.South => (Center, (dx, Center.Y), (dx, Inside.Bottom)),
            Side.East => (Center, (Center.X, dy), (Inside.Right, dy)),
            _ => (Center, (Center.X, dy), (Inside.Left, dy)),
        };
    }
}

/// <summary>
/// The Structure Script of one Room kind. It builds the walls round the Inside, leaves each Door's gap
/// open and cuts the exit stairs in the exit Room; a kind fills the Inside, keeping the lanes from the
/// middle to every Door and the middle itself clear: dry, and free of anything a walker cannot cross.
/// </summary>
public abstract partial class RoomScript : StructureScript
{
    private readonly Box[] _lanes;

    protected RoomScript(RoomShape shape)
        : base(SiteOver(shape.Bounds, FloorPlan.FloorHeight, shape.Seed, shape.Index + 1))
    {
        Shape = shape;
        _lanes = [.. shape.Doors.SelectMany(d =>
        {
            var (middle, turn, mouth) = shape.Way(d);
            return (Box[])[Box.Around(middle.X, middle.Y, turn.X, turn.Y, RoomShape.LaneHalf), Box.Around(turn.X, turn.Y, mouth.X, mouth.Y, RoomShape.LaneHalf)];
        })];
    }

    public RoomShape Shape { get; }

    protected Box Inside => Shape.Inside;

    private Box Middle => Box.Around(Shape.Center.X, Shape.Center.Y, Shape.Center.X, Shape.Center.Y, RoomShape.MiddleHalf);

    public sealed override Cell CellAt(int x, int y, Cell land)
    {
        if (!Shape.Bounds.Contains(x, y))
        {
            return land;
        }

        if (!Inside.Contains(x, y))
        {
            return InDoorway(x, y) ? Cell.Bare(MaterialId.Flagstone, Base) : Wall(x, y);
        }

        if (Shape.Exit && Shape.Stairs.Contains(x, y))
        {
            var step = Math.Min(RoomShape.Steps, ((y - Shape.Stairs.Top) / RoomShape.StepRows) + 1);
            return Cell.Bare(MaterialId.Flagstone, Raise(-step * RoomShape.StepDrop));
        }

        return Interior(x, y);
    }

    /// <summary>The smallest footprint centered on a Cell that covers <paramref name="box"/>.</summary>
    internal static StructureSite SiteOver(Box box, byte height, ulong seed, long id)
    {
        var (x, y) = box.Center;
        return new StructureSite(x, y, Math.Max(x - box.Left, box.Right - x), Math.Max(y - box.Top, box.Bottom - y), height, seed, id);
    }

    /// <summary>What fills world Cell (x, y) of the Inside, outside the exit stairs.</summary>
    protected abstract Cell Interior(int x, int y);

    /// <summary>A Cell of the walls round the Inside.</summary>
    protected virtual Cell Wall(int x, int y) => Cell.Bare(MaterialId.Masonry, WallTop);

    /// <summary>Whether (x, y) must stay clear: in a lane to a Door or in the middle of the Room.</summary>
    protected bool IsClear(int x, int y)
    {
        if (Middle.Contains(x, y))
        {
            return true;
        }

        foreach (var lane in _lanes)
        {
            if (lane.Contains(x, y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a box round (x, y), <paramref name="half"/> Cells to each side, lies in the Inside clear of every lane and the middle.</summary>
    protected bool Fits(int x, int y, int half)
    {
        var box = new Box(x - half, y - half, x + half, y + half);
        var inner = Inside.Inset(1);
        if (!inner.Contains(box.Left, box.Top) || !inner.Contains(box.Right, box.Bottom) || Overlap(box, Middle))
        {
            return false;
        }

        foreach (var lane in _lanes)
        {
            if (Overlap(box, lane))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Flagstone with moss creeping over it.</summary>
    protected Cell Paving(int x, int y) => Field(1, x, y, 4) > 200 ? Cell.Bare(MaterialId.Moss, Base) : Cell.Bare(MaterialId.Flagstone, Base);

    /// <summary>A brazier near each corner of the Inside, <paramref name="inset"/> Cells in, where it stands on dry open floor clear of the lanes.</summary>
    protected void AddCornerBraziers(int inset)
    {
        foreach (var (x, y) in (ReadOnlySpan<(int, int)>)[(Inside.Left + inset, Inside.Top + inset), (Inside.Right - inset, Inside.Top + inset), (Inside.Left + inset, Inside.Bottom - inset), (Inside.Right - inset, Inside.Bottom - inset)])
        {
            var cell = Interior(x, y);
            if (!IsClear(x, y) && cell.IsBare && !FootingCatalog.Of(cell).Impassable)
            {
                Props.Add(new Prop(PropKind.Brazier, x, y));
            }
        }
    }

    protected static bool Overlap(Box a, Box b) => a.Left <= b.Right && a.Right >= b.Left && a.Top <= b.Bottom && a.Bottom >= b.Top;

    private bool InDoorway(int x, int y)
    {
        foreach (var door in Shape.Doors)
        {
            if (door.Opening.Contains(x, y))
            {
                return true;
            }
        }

        return false;
    }
}
