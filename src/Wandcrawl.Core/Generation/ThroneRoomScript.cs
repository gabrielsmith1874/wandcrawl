using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Generation;

/// <summary>
/// The Hub, the same at every seed: the Wizard's throne hall, where the Hero beat it. Dark flagstone under masonry
/// walls; stained-glass windows, banners and torches along the north wall; the horned throne on a stepped dais between
/// two hooded, horned guardians, fire in bronze bowls at the dais's corners; a ritual seal in the floor before it; a
/// crimson runner from the dais down the aisle to the Trapdoor, the way down, which the Hero left by; square pillars,
/// one broken to rubble; candles and candelabras burning everywhere; blood where the fight was, cracks, moss and the
/// bones of heroes who came before. The hoards either side of the dais are drawn by the scene, since the Hero loots them.
/// </summary>
public sealed class ThroneRoomScript() : StructureScript(Footprint)
{
    /// <summary>Height of the ground inside the walls, and how much higher the dais and its step stand.</summary>
    public const byte GroundHeight = 64;

    public const int DaisRise = 48;
    public const int StepRise = 24;

    public const int NorthWall = 58;
    public const int Wall = 10;

    private const int PillarHalf = 8;

    private static readonly StructureSite Footprint = new(0, -16, 240, 168, GroundHeight, 0x7407, 1);

    private static readonly CellBox Dais = new(-66, -126, 66, -70);
    private static readonly CellBox Step = new(-66, -76, 66, -70);

    private static readonly (int X, int Y)[] Pillars = [(-124, -34), (124, -34), (-124, 60), (124, 60)];

    // The pillar the fight broke: fallen stone where it stood.
    private static readonly (int X, int Y, int HalfWidth, int HalfHeight) Broken = (124, 60, 20, 10);

    /// <summary>The floor inside the walls, all bounds inclusive.</summary>
    public static CellBox Inside { get; } = new(Footprint.Left + Wall, Footprint.Top + NorthWall, Footprint.Right - Wall, Footprint.Bottom - Wall);

    /// <summary>The footprint, walls included.</summary>
    public static CellBox Bounds { get; } = new(Footprint.Left, Footprint.Top, Footprint.Right, Footprint.Bottom);

    /// <summary>Where the Wizard stood to meet the Hero, and where it starts: on the dais before its throne, facing south.</summary>
    public static (int X, int Y) Start { get; } = (0, -74);

    /// <summary>The middle of the Trapdoor, at the foot of the runner.</summary>
    public static (int X, int Y) Trapdoor { get; } = (0, 92);

    /// <summary>Where the Wizard's two hoards lay, either side of the dais.</summary>
    public static (int X, int Y) HoardWest { get; } = (-152, -94);

    public static (int X, int Y) HoardEast { get; } = (152, -94);

    /// <summary>
    /// The props, in drawing order for those lying flat (the seal under the runner): the throne and its guardians, fire
    /// and candlelight, the north wall's windows, banners and torches, and the wreck of the fight.
    /// </summary>
    public static IReadOnlyList<Prop> Fixtures { get; } =
    [
        new(PropKind.Seal, 0, -18),
        new(PropKind.Runner, 0, -47),
        new(PropKind.Runner, 0, -23),
        new(PropKind.Runner, 0, 1),
        new(PropKind.Runner, 0, 25),
        new(PropKind.Runner, 0, 49),
        new(PropKind.Runner, 0, 73),
        new(PropKind.Throne, 0, -98),
        new(PropKind.Pillar, -124, -34 + PillarHalf),
        new(PropKind.Pillar, 124, -34 + PillarHalf),
        new(PropKind.Pillar, -124, 60 + PillarHalf),
        new(PropKind.HornedStatue, -46, -94),
        new(PropKind.HornedStatue, 46, -94),
        new(PropKind.FireBowl, -82, -72),
        new(PropKind.FireBowl, 82, -72),
        new(PropKind.FireBowl, -66, 26),
        new(PropKind.FireBowl, 66, 26),
        new(PropKind.FireBowl, -206, 122),
        new(PropKind.FireBowl, 206, 122),
        new(PropKind.HallWindow, 0, Inside.Top),
        new(PropKind.HallWindow, -120, Inside.Top),
        new(PropKind.HallWindow, 120, Inside.Top),
        new(PropKind.HallWindow, -206, Inside.Top),
        new(PropKind.HallWindow, 206, Inside.Top),
        new(PropKind.Banner, -64, Inside.Top),
        new(PropKind.Banner, 64, Inside.Top),
        new(PropKind.Banner, -164, Inside.Top),
        new(PropKind.Banner, 164, Inside.Top),
        new(PropKind.Torch, -90, Inside.Top),
        new(PropKind.Torch, 90, Inside.Top),
        new(PropKind.Torch, -186, Inside.Top),
        new(PropKind.Torch, 186, Inside.Top),
        new(PropKind.Candelabra, -30, 58),
        new(PropKind.Candelabra, 30, 58),
        new(PropKind.Candelabra, -100, -58),
        new(PropKind.Candelabra, 100, -58),
        new(PropKind.Candelabra, -206, 12),
        new(PropKind.Candelabra, 206, 12),
        new(PropKind.Candles, -128, -104),
        new(PropKind.Candles, 128, -104),
        new(PropKind.Candles, -176, -84),
        new(PropKind.Candles, 176, -84),
        new(PropKind.Candles, -24, -104),
        new(PropKind.Candles, 24, -104),
        new(PropKind.Candles, -86, 40),
        new(PropKind.Candles, 86, 40),
        new(PropKind.Candles, -200, -40),
        new(PropKind.Candles, 200, -40),
        new(PropKind.Candles, -150, 104),
        new(PropKind.Candles, 150, 104),
        new(PropKind.Candles, -22, 110),
        new(PropKind.Candles, 22, 110),
        new(PropKind.Blood, -30, -34),
        new(PropKind.Blood, 32, -12),
        new(PropKind.Blood, -10, -62),
        new(PropKind.Blood, 74, -40),
        new(PropKind.Blood, -92, 38),
        new(PropKind.Blood, 104, 92),
        new(PropKind.Crack, -18, -40),
        new(PropKind.Crack, 44, 4),
        new(PropKind.Crack, -60, 90),
        new(PropKind.Pebbles, 110, 74),
        new(PropKind.Pebbles, 140, 48),
        new(PropKind.Bones, -196, 96),
        new(PropKind.Bones, 190, 132),
        new(PropKind.Bones, -86, 130),
        new(PropKind.Urn, -216, -104),
        new(PropKind.Urn, 216, -104),
        new(PropKind.Crates, -214, 74),
        new(PropKind.CobwebLeft, Inside.Left, Inside.Top),
        new(PropKind.CobwebRight, Inside.Right, Inside.Top),
    ];

    public override Cell CellAt(int x, int y, Cell land)
    {
        if (!Inside.Contains(x, y))
        {
            return Cell.Bare(MaterialId.Masonry, WallTop);
        }

        foreach (var (px, py) in Pillars)
        {
            if ((px, py) != (Broken.X, Broken.Y) && Math.Abs(x - px) <= PillarHalf && Math.Abs(y - py) <= PillarHalf)
            {
                return Cell.Bare(MaterialId.Masonry, WallTop);
            }
        }

        if (In(Broken, x, y))
        {
            return Cell.Bare(MaterialId.Rubble, Raise(4));
        }

        if (Step.Contains(x, y))
        {
            return Cell.Bare(MaterialId.Flagstone, Raise(StepRise));
        }

        if (Dais.Contains(x, y))
        {
            return Cell.Bare(MaterialId.Flagstone, Raise(DaisRise));
        }

        return Field(1, x, y, 4) > 222 ? Cell.Bare(MaterialId.Moss, GroundHeight) : Cell.Bare(MaterialId.Flagstone, GroundHeight);
    }

    private static bool In((int X, int Y, int HalfWidth, int HalfHeight) e, int x, int y)
    {
        long dx = x - e.X, dy = y - e.Y, w = e.HalfWidth, h = e.HalfHeight;
        return (dx * dx * h * h) + (dy * dy * w * w) <= w * w * h * h;
    }
}
