using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;

namespace Wandcrawl.Core.Generation;

/// <summary>A Structure prop, drawn as a Sprite.</summary>
public enum PropKind : byte
{
    Brazier,
    Statue,

    /// <summary>Hangs on a north wall, above the Cell it stands on.</summary>
    Banner,

    /// <summary>Burns in its bracket on a north wall, above the Cell it stands on.</summary>
    Torch,
    Candles,
    Urn,
    Coffin,
    Barrel,
    Crates,
    Stalagmite,
    Mushrooms,
    Reeds,

    /// <summary>A clutch of the Brood Mother's eggs on a pad of silk.</summary>
    EggSac,

    /// <summary>A horned throne of black stone.</summary>
    Throne,

    /// <summary>A square pillar standing over its block of masonry, from the Cell under its south face.</summary>
    Pillar,

    /// <summary>A hooded, horned guardian statue on its plinth.</summary>
    HornedStatue,

    /// <summary>A bowl of fire on a stone pedestal, burning while lit.</summary>
    FireBowl,

    /// <summary>A candelabra of three candles, burning while lit.</summary>
    Candelabra,

    /// <summary>Hangs high on a north wall, above the Cell it stands on: stained glass, letting in cold light.</summary>
    HallWindow,

    /// <summary>The Shop's Stall, a long counter the Wares lie on.</summary>
    Stall,

    /// <summary>The Shopkeeper, cowering behind the Stall.</summary>
    Shopkeeper,

    /// <summary>Lies flat on the ground, as do the kinds after it.</summary>
    Bones,
    Crack,
    Rug,
    Pebbles,

    /// <summary>A sheet of spider silk spun over the floor.</summary>
    Web,

    /// <summary>A ritual seal set in the floor, centered on the Cell it stands on.</summary>
    Seal,

    /// <summary>A length of carpet runner, its lower edge on the Cell it stands on.</summary>
    Runner,

    /// <summary>A splash of dried blood.</summary>
    Blood,

    /// <summary>Spun across the top-left corner of a Room, from the Cell it stands on.</summary>
    CobwebLeft,

    /// <summary>Spun across the top-right corner of a Room, from the Cell it stands on.</summary>
    CobwebRight,
}

/// <summary>A prop standing on world Cell (<paramref name="X"/>, <paramref name="Y"/>).</summary>
public readonly record struct Prop(PropKind Kind, int X, int Y);

/// <summary>
/// The Structure Script of one site: code that lays the Structure out from the site seed once, then
/// answers Cell by Cell as a pure function of that layout and the land generated there. So a
/// Structure spanning many chunks comes out the same whichever chunk is generated first.
/// </summary>
public abstract class StructureScript(StructureSite site)
{
    /// <summary>Rise of a wall above the floor: one cliff step, so walls show a face.</summary>
    public const int WallRise = 18;

    public StructureSite Site { get; } = site;

    /// <summary>The props, in a fixed order.</summary>
    public List<Prop> Props { get; } = [];

    /// <summary>Open Cells in the middle of each way in, at the edge of what it builds, in a fixed order.</summary>
    public List<(int X, int Y)> Entrances { get; } = [];

    /// <summary>The Height the Structure is built at, where its floors lie.</summary>
    protected byte Base => Site.Height;

    // Noise fields of the edge band, clear of those the scripts use.
    private const int BlendSalt = 90;

    protected byte WallTop => Raise(WallRise);

    /// <summary>The Cell at world (x, y), inside the footprint, given the <paramref name="land"/> generated there.</summary>
    public abstract Cell CellAt(int x, int y, Cell land);

    protected static Rng RngFor(in StructureSite site, string name)
    {
        var hasher = new StateHasher();
        hasher.Add(site.Seed);
        hasher.Add(name);
        return new Rng(hasher.Value);
    }

    protected byte Raise(int by) => (byte)Math.Clamp(Site.Height + by, 0, 255);

    /// <summary>Smooth noise in [0, 255] from its own field <paramref name="salt"/> of the site seed.</summary>
    protected int Field(int salt, int x, int y, int shift) => Noise.Value(Site.Seed + ((ulong)salt * 0x9E3779B97F4A7C15), x, y, shift);

    /// <summary>A roll in [0, 100) per Cell from its own field <paramref name="salt"/>.</summary>
    protected int Roll(int salt, int x, int y) => (int)(Noise.Hash(Site.Seed ^ ((ulong)salt * 0xC2B2AE3D27D4EB4F), x, y) % 100);

    /// <summary>
    /// The land within <paramref name="margin"/> Cells of the footprint's edge, sloping from its own
    /// Height, from a ragged line near the edge, to the floor at the margin, so walkers can reach the Structure. Its ground
    /// gives way to the Structure's <paramref name="floor"/> in clumps that grow denser inward, so
    /// neither edge of the band runs straight. Liquid gives way to the floor too, so it cannot run in,
    /// except before the slope starts, where a lake keeps its shore; so do rock and cliffs, so
    /// every way in stays open.
    /// </summary>
    protected Cell Blend(int x, int y, int depth, int margin, Cell land, MaterialId floor)
    {
        // The slope starts along a ragged line up to a third of the way in; a lake before it keeps its shore.
        var start = Field(BlendSalt, x, y, 4) * margin / (3 * 255);
        var liquid = MaterialCatalog.Get(land.Material).Phase == MaterialPhase.Liquid;
        if (liquid && depth < start)
        {
            return land;
        }

        var slope = Math.Clamp(depth - start, 0, margin - start);
        var height = Math.Min(land.Height + ((Base - land.Height) * slope / (margin - start)), FootingCatalog.HighGround - 1);

        // Clumps plus grain, so neither edge of the band runs straight.
        var pick = (Field(BlendSalt + 1, x, y, 3) * 3 / 4) + (Roll(BlendSalt + 2, x, y) * 64 / 100);
        var inner = pick < depth * 256 / margin;
        var ground = inner || liquid || FootingCatalog.Of(land.Ground).Impassable ? floor : land.Ground;
        return Cell.Bare(ground, (byte)height);
    }

    /// <summary>A Material lying in a hollow <paramref name="depth"/> below the floor, over <paramref name="bed"/>.</summary>
    protected Cell Sunk(MaterialId material, MaterialId bed, int depth) => new(material, bed, Raise(-depth), 0);
}
