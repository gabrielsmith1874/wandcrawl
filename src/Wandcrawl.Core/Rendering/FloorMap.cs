using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// A debug overview of a whole Floor, one pixel per Cell, as its source generates it: each Cell in its
/// Material's color, lighter the higher it stands and dark where it is rock; props as dots, Breakables
/// as faint ones; each Room
/// labeled with its index and kind, the start and the exit marked. For the tools, not the game.
/// </summary>
public static class FloorMap
{
    public static Framebuffer Draw(FloorPlan plan, IChunkSource source, IEnumerable<StructureScript> structures, Content content)
    {
        var area = plan.Area;
        var map = new Framebuffer(area.Width, area.Height);
        var cells = new Cell[ChunkCoord.CellCount];
        for (var cy = ChunkCoord.Of(0, area.Top).Y; cy <= ChunkCoord.Of(0, area.Bottom).Y; cy++)
        {
            for (var cx = ChunkCoord.Of(area.Left, 0).X; cx <= ChunkCoord.Of(area.Right, 0).X; cx++)
            {
                var coord = new ChunkCoord(cx, cy);
                source.Generate(plan.Seed, coord, cells);
                for (var i = 0; i < cells.Length; i++)
                {
                    var (x, y) = (coord.OriginX + (i & ChunkCoord.Mask) - area.Left, coord.OriginY + (i >> ChunkCoord.SizeShift) - area.Top);
                    if (map.Contains(x, y))
                    {
                        map[x, y] = ColorOf(cells[i]);
                    }
                }
            }
        }

        foreach (var prop in structures.SelectMany(s => s.Props))
        {
            map.FillRect(prop.X - area.Left - 2, prop.Y - area.Top - 2, 5, 5, prop.Kind == PropKind.Brazier ? UiDraw.Gold : UiDraw.Ink);
        }

        foreach (var (_, x, y) in structures.OfType<RoomScript>().SelectMany(r => r.Breakables))
        {
            map.FillRect(x - area.Left - 2, y - area.Top - 2, 5, 5, UiDraw.Faint);
        }

        foreach (var room in plan.Rooms)
        {
            var label = $"{room.Index} {content.RoomKinds[room.Kind].Id.Name.ToUpperInvariant()}{(room.Index == plan.Start ? " START" : "")}{(room.Index == plan.Exit ? " EXIT" : "")}";
            UiDraw.Text(map, label, room.Inside.Left - area.Left + 4, room.Inside.Top - area.Top + 4, UiDraw.Ink, 2);
        }

        return map;
    }

    private static Rgba32 ColorOf(Cell cell)
    {
        var shades = MaterialCatalog.Get(cell.Material).Shades;
        if (cell.Height >= FootingCatalog.HighGround)
        {
            return shades[0];
        }

        return shades[(shades.Count / 2) + ((cell.Height - FloorPlan.FloorHeight) / 12)];
    }
}
