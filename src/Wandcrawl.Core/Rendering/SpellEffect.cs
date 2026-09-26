namespace Wandcrawl.Core.Rendering;

/// <summary>
/// How a Spell's Projectile looks in the world beyond its Sprite: the colors of its glow, cast flash,
/// trail and hits, the kind of mote it trails every <see cref="TrailEvery"/> ticks, the sparks a hit
/// throws and how far its flash reaches, and the radius of the blast where it hits instead (0 for none), for a Spell that explodes. Presentation data on the Spell's definition.
/// </summary>
public sealed record SpellEffect(EffectLook Look)
{
    /// <summary>The look of a Spell that names none.</summary>
    public static SpellEffect Default { get; } = new(EffectLook.Arcane);

    public MoteKind Trail { get; init; } = MoteKind.Glint;

    public int TrailEvery { get; init; } = 2;

    public int Sparks { get; init; } = 6;

    public int HitRadius { get; init; } = 5;

    public int Blast { get; init; }
}
