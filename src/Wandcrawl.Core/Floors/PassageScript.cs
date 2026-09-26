using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>The Structure Script of a Passage: a flagstone corridor through the rock, walled in masonry along both sides.</summary>
public sealed class PassageScript(PassagePlan passage, ulong seed)
    : StructureScript(RoomScript.SiteOver(Walled(passage), FloorPlan.FloorHeight, seed, -1 - passage.FromDoor))
{
    public PassagePlan Passage { get; } = passage;

    public override Cell CellAt(int x, int y, Cell land)
    {
        if (Passage.Floor.Contains(x, y))
        {
            return Field(1, x, y, 4) > 210 ? Cell.Bare(MaterialId.Moss, Base) : Cell.Bare(MaterialId.Flagstone, Base);
        }

        return Walled(Passage).Contains(x, y) ? Cell.Bare(MaterialId.Masonry, WallTop) : land;
    }

    /// <summary>The floor of <paramref name="passage"/> with its walls either side.</summary>
    private static Box Walled(PassagePlan passage) => passage.Across
        ? passage.Floor with { Top = passage.Floor.Top - FloorPlan.Wall, Bottom = passage.Floor.Bottom + FloorPlan.Wall }
        : passage.Floor with { Left = passage.Floor.Left - FloorPlan.Wall, Right = passage.Floor.Right + FloorPlan.Wall };
}
