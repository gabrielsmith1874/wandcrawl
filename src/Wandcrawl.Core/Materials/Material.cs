using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Materials;

/// <summary>How a Material moves on its own.</summary>
public enum MaterialPhase : byte
{
    /// <summary>Stays put.</summary>
    Solid,

    /// <summary>Flows to a lower neighboring Cell.</summary>
    Liquid,

    /// <summary>Drifts to any free neighboring Cell.</summary>
    Gas,

    /// <summary>Stays put and only lasts its lifetime, like fire or a spark.</summary>
    Energy,
}

/// <summary>How a laid Material's blocks are set, with dark seams between them.</summary>
public enum Courses : byte
{
    /// <summary>Not laid.</summary>
    None,

    /// <summary>Bricks four Cells tall and six wide, each course offset by half a brick, like masonry.</summary>
    Bricks,

    /// <summary>Slabs in rows eight Cells tall, eight or sixteen wide, each row shifted, like a flagstone floor.</summary>
    Slabs,
}

/// <summary>Typed data for one Material. Behavior comes from these fields and the Reaction rules in <see cref="MaterialCatalog"/>.</summary>
/// <param name="Shades">The Material's palette, darkest first. The renderer picks and dithers between these by Height, depth or heat.</param>
public sealed record Material(MaterialId Id, MaterialPhase Phase, Ramp Shades)
{
    /// <summary>Color of the light its Cells cast; transparent for none.</summary>
    public Rgba32 Light { get; init; }

    /// <summary>The Material its cliff faces show, like earth under grass; <see cref="MaterialId.None"/> for itself.</summary>
    public MaterialId Face { get; init; }

    /// <summary>Stands a little proud of the ground around it: a lit rim, cracks, a dark foot and a shadow below.</summary>
    public bool Raised { get; init; }

    /// <summary>Raised but low, like a coffin or a nest: light passes over it after a short shadow instead of stopping at it.</summary>
    public bool Low { get; init; }

    /// <summary>A laid floor smooth enough to catch the light in faint glints, like worn flagstones.</summary>
    public bool Polished { get; init; }

    /// <summary>Grows in tufts of blades.</summary>
    public bool Tufted { get; init; }

    /// <summary>Smoulders in sparse specks that flicker like fire.</summary>
    public bool Embers { get; init; }

    /// <summary>How it is laid in blocks, each a little lighter or darker than the next; a laid wall's face shows its courses.</summary>
    public Courses Laid { get; init; }

    /// <summary>Catches the light in sparse glints, like ice and glass.</summary>
    public bool Glossy { get; init; }

    /// <summary>A liquid whose deep surface shows a drifting film of sheen lines, like oil.</summary>
    public bool Sheen { get; init; }

    /// <summary>Ticks the Material lasts before its Cell clears back to Ground, or turns to <see cref="DecaysTo"/>; 0 lasts forever. At most 255.</summary>
    public int Lifetime { get; init; }

    /// <summary>What its Cell becomes when its <see cref="Lifetime"/> runs out; <see cref="MaterialId.None"/> clears it to Ground.</summary>
    public MaterialId DecaysTo { get; init; }

    /// <summary>Carries lightning, as water, ice and glass do.</summary>
    public bool Conducts { get; init; }

    /// <summary>Percent chance per tick that a liquid flows or a gas drifts.</summary>
    public int MovePercent { get; init; }

    /// <summary>Whether the Material can become a Cell's Ground when it replaces a bare Cell.</summary>
    public bool CanBeGround { get; init; }

    /// <summary>Takes its lifetime from the <see cref="BurnTicks"/> of the Material it replaced, like fire from its fuel.</summary>
    public bool FedByFuel { get; init; }

    /// <summary>When it runs out, the Ground below turns into the Ground's <see cref="BurnsTo"/>.</summary>
    public bool BurnsGround { get; init; }

    /// <summary>As fuel: how many ticks a Material <see cref="FedByFuel"/> lasts on it; 0 means that Material's own lifetime. At most 255.</summary>
    public int BurnTicks { get; init; }

    /// <summary>As Ground: what it turns into once Material above it that <see cref="BurnsGround"/> runs out; <see cref="MaterialId.None"/> keeps it.</summary>
    public MaterialId BurnsTo { get; init; }

    public override string ToString() => Id.ToString().ToLowerInvariant();
}
