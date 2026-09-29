using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Room Script of a <see cref="RoomMap"/>, its map laid over the Inside from the top-left corner.
/// Walls stand exactly where the map puts them; every other edge between glyphs is roughened by noise,
/// so pools, moss and sand do not run in straight lines. The lanes to the Doors and the middle are laid
/// with the map's Ground whatever the map puts there, and no prop or Vent that would reach them is kept.
/// Breakables are scattered by the walls once the marks are placed.
/// </summary>
public sealed class MappedRoomScript : RoomScript
{
    private const int Jitter = 4;
    private const int ChasmDepth = 64;

    // A statue's reach round the Cell it stands on, as it is drawn.
    private const int StatueReach = 3;

    // How far a prop keeps from a doorway.
    private const int DoorwayGap = 4;

    // The map's rows with each mark replaced by the glyph it stands on, and where the marks are.
    private readonly string[] _rows;
    private readonly bool[][] _marked;

    public MappedRoomScript(RoomShape shape, RoomMap map)
        : base(shape)
    {
        Map = map;
        var rows = map.Rows();
        _marked = [.. rows.Select(r => r.Select(RoomMap.IsMark).ToArray())];
        _rows = [.. rows.Select((r, row) => new string([.. r.Select((g, col) => RoomMap.IsMark(g) ? GroundUnder(rows, row, col, g) : g)]))];
        foreach (var glyph in _rows.SelectMany(r => r).Distinct().Where(g => g != '#'))
        {
            _ = CellOf(glyph, 0, 0); // Throws on a glyph the legend lacks.
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var col = 0; col < rows[row].Length; col++)
            {
                if (_marked[row][col])
                {
                    Mark(rows[row][col], Inside.Left + (col * RoomMap.Glyph) + (RoomMap.Glyph / 2), Inside.Top + (row * RoomMap.Glyph) + (RoomMap.Glyph / 2));
                }
            }
        }

        ScatterBreakables();
    }

    public RoomMap Map { get; }

    protected override Cell Wall(int x, int y) => Cell.Bare(Map.Wall, WallTop);

    protected override Cell Interior(int x, int y)
    {
        if (IsClear(x, y))
        {
            return CellOf('.', x, y);
        }

        var (row, col) = GlyphOf(x, y);
        var here = _rows[row][col];
        if (here == '#')
        {
            return Wall(x, y);
        }

        // What stands on a mark keeps its ground whole.
        if (_marked[row][col])
        {
            return CellOf(here, x, y);
        }

        var jx = (Field(11, x, y, 3) - 128) * Jitter / 128;
        var jy = (Field(12, x, y, 3) - 128) * Jitter / 128;
        var (nearRow, nearCol) = GlyphOf(x + jx, y + jy);
        var near = _rows[nearRow][nearCol];
        return CellOf(near == '#' ? here : near, x, y);
    }

    /// <summary>
    /// The glyph most of a mark's neighbors show, walls and marks aside, the first seen on a tie; the
    /// Ground when none shows one, or when a prop's would not be dry floor.
    /// </summary>
    private static char GroundUnder(string[] rows, int row, int col, char mark)
    {
        var around = new[] { (row, col - 1), (row, col + 1), (row - 1, col), (row + 1, col) }
            .Where(n => n.Item1 >= 0 && n.Item1 < rows.Length && n.Item2 >= 0 && n.Item2 < rows[0].Length)
            .Select(n => rows[n.Item1][n.Item2])
            .Where(g => g != '#' && !RoomMap.IsMark(g))
            .ToList();
        var ground = around.Count == 0 ? '.' : around.GroupBy(g => g).OrderByDescending(g => g.Count()).First().Key;
        return char.IsAsciiDigit(mark) || RoomMap.DryGlyphs.Contains(ground) ? ground : '.';
    }

    /// <summary>
    /// Places what mark <paramref name="mark"/> stands for at world Cell (x, y): a prop where it keeps off
    /// the lanes, the middle and the doorways; a Vent unless its Cell lies on them, or its fire or sparks
    /// would reach them. A Vent of liquid is kept wherever it lies, since it only refills what the map laid.
    /// </summary>
    private void Mark(char mark, int x, int y)
    {
        if (mark is 'B' or 'S')
        {
            var reach = mark == 'S' ? StatueReach : 0;
            var box = Box.Around(x, y, x, y, reach + DoorwayGap);
            if (Fits(x, y, reach) && !Shape.Doors.Any(d => Overlap(box, d.Opening)))
            {
                Props.Add(new Prop(mark == 'S' ? PropKind.Statue : PropKind.Brazier, x, y));
            }

            return;
        }

        foreach (var plan in Map.Vents.Where(v => v.Mark == mark))
        {
            var phase = MaterialCatalog.Get(plan.Material).Phase;
            if (phase == MaterialPhase.Liquid || (!IsClear(x, y) && (phase != MaterialPhase.Energy || Fits(x, y, plan.Radius))))
            {
                Vents.Add(new Vent(x, y, plan.Material, plan.Period, plan.Phase, plan.Burst, plan.Radius));
            }
        }
    }

    /// <summary>The row and column of the glyph over world Cell (x, y), the nearest edge glyph beyond the map.</summary>
    private (int Row, int Col) GlyphOf(int x, int y) =>
        (Math.Clamp(IntMath.FloorDiv(y - Inside.Top, RoomMap.Glyph), 0, _rows.Length - 1), Math.Clamp(IntMath.FloorDiv(x - Inside.Left, RoomMap.Glyph), 0, _rows[0].Length - 1));

    private Cell CellOf(char glyph, int x, int y) => glyph switch
    {
        '.' => Field(1, x, y, 4) > Map.Moss ? Cell.Bare(MaterialId.Moss, Base) : Cell.Bare(Map.Ground, Base),
        '+' => Cell.Bare(MaterialId.Flagstone, Base),
        ',' => Cell.Bare(MaterialId.Moss, Base),
        '\'' => Cell.Bare(MaterialId.Grass, Base),
        ':' => Cell.Bare(MaterialId.Sand, Base),
        ';' => Cell.Bare(MaterialId.Ash, Base),
        '=' => Cell.Bare(MaterialId.Glass, Base),
        '%' => Cell.Bare(MaterialId.Rubble, Raise(4)),
        '~' => Sunk(MaterialId.Water, MaterialId.Sand, 8),
        '-' => Sunk(MaterialId.Water, Map.Ground, 2),
        'o' => Sunk(MaterialId.Oil, MaterialId.Rubble, 3),
        'O' => Sunk(MaterialId.Oil, MaterialId.Rubble, 8),
        '*' => Sunk(MaterialId.Ice, MaterialId.Flagstone, 1),
        '_' => Cell.Bare(MaterialId.Stone, Raise(-ChasmDepth)),
        '&' => Sunk(MaterialId.ManaPool, Map.Ground, 2),
        _ => throw new ArgumentException($"Room Map '{Map.Name}' uses a glyph '{glyph}' with no Cell."),
    };
}
