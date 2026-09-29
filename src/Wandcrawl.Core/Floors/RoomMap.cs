using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Vents on every glyph of a <see cref="RoomMap"/> marked <paramref name="Mark"/>, a digit, each as
/// <see cref="Vent"/> says.
/// </summary>
public readonly record struct VentPlan(char Mark, MaterialId Material, int Period, int Phase = 0, int Burst = 1, int Radius = 0);

/// <summary>
/// A Room Map: a Room kind drawn by hand as rows of glyphs of equal length, each a square of
/// <see cref="Glyph"/> Cells, the whole map the Room's Inside; the Room's walls, Doors and exit stairs
/// are laid round it as for any Room, of its <see cref="Wall"/>. The glyphs: <c>#</c> a wall of its <see cref="Wall"/>, <c>.</c> the map's
/// <see cref="Ground"/>, <c>+</c> flagstone, <c>,</c> moss, <c>'</c> grass, <c>:</c> sand, <c>;</c> ash,
/// <c>=</c> glass, <c>%</c> a low heap of rubble, <c>~</c> deep water over sand, <c>-</c> a shallow puddle,
/// <c>o</c> a shallow slick of oil, <c>O</c> a deep pit of oil, <c>*</c> ice, <c>_</c> a chasm, <c>&amp;</c> a Mana Pool; and marks,
/// standing on the glyph most of their neighbors show: <c>B</c> a brazier, <c>S</c> a statue and a digit
/// for the Vents of that mark.
/// </summary>
public sealed record RoomMap(string Name, string Map, MaterialId Ground)
{
    /// <summary>Cells along each side of one glyph.</summary>
    public const int Glyph = 8;

    /// <summary>Every glyph but a Vent's digit, each once.</summary>
    public const string Glyphs = "#.+,':;=%~-oO*_&BS";

    /// <summary>The glyphs of open, dry, solid floor, where a prop may stand.</summary>
    public const string DryGlyphs = ".+,':;=";

    public IReadOnlyList<VentPlan> Vents { get; init; } = [];

    /// <summary>The Floor a Room of it is rolled on.</summary>
    public int Floor { get; init; } = 1;

    /// <summary>What its walls, and the Room's round it, are built of.</summary>
    public MaterialId Wall { get; init; } = MaterialId.Masonry;

    /// <summary>Moss grows over the Ground where a noise field passes this, out of 255; above it, none does.</summary>
    public int Moss { get; init; } = 256;

    /// <summary>The ambient light inside a Room of it.</summary>
    public AmbientLight Mood { get; init; } = RoomKind.Dungeon;

    /// <summary>How loud water drips in a Room of it, 0 to 100.</summary>
    public int Drips { get; init; }

    /// <summary>Whether a Room of it holds no hazard: no Vent of fire, sparks or gas, and no deep pit of oil.</summary>
    public bool Quiet => !Map.Contains('O') && Vents.All(v => v.Material is not (MaterialId.Fire or MaterialId.Spark or MaterialId.Gas));

    /// <summary>The size of the Inside of a Room of it, in Cells.</summary>
    public (int Width, int Height) Size
    {
        get
        {
            var rows = Rows();
            return (rows[0].Length * Glyph, rows.Length * Glyph);
        }
    }

    public static bool IsMark(char glyph) => glyph is 'B' or 'S' || char.IsAsciiDigit(glyph);

    /// <summary>Its rows, checked: of equal length, every glyph known, and every Vent both marked and planned to run.</summary>
    public string[] Rows()
    {
        var rows = Map.ReplaceLineEndings("\n").Trim('\n').Split('\n');
        if (rows.Any(r => r.Length == 0 || r.Length != rows[0].Length))
        {
            throw new ArgumentException($"Room Map '{Name}' has rows of different lengths.");
        }

        var glyphs = rows.SelectMany(r => r).ToList();
        if (glyphs.Find(g => !Glyphs.Contains(g) && !char.IsAsciiDigit(g)) is var odd and not '\0')
        {
            throw new ArgumentException($"Room Map '{Name}' uses an unknown glyph '{odd}'.");
        }

        if (Vents.Any(v => !char.IsAsciiDigit(v.Mark) || v.Period <= 0 || v.Burst < 1 || v.Burst > v.Period || v.Phase < 0 || v.Radius < 0))
        {
            throw new ArgumentException($"Room Map '{Name}' plans a Vent that never runs, runs past its period or has no digit.");
        }

        if (glyphs.Find(g => char.IsAsciiDigit(g) && Vents.All(v => v.Mark != g)) is var unplanned and not '\0')
        {
            throw new ArgumentException($"Room Map '{Name}' marks a Vent '{unplanned}' it never plans.");
        }

        if (Vents.Any(v => !glyphs.Contains(v.Mark)))
        {
            throw new ArgumentException($"Room Map '{Name}' plans a Vent it never marks.");
        }

        return rows;
    }
}
