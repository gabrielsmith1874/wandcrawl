using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Wands;

/// <summary>The two kinds of Spell the draw rule knows. An engine concept, so a closed enum (ADR 0008, ADR 0013).</summary>
public enum SpellKind : byte
{
    /// <summary>Sits in a place of the Wand, is drawn and fires.</summary>
    Projectile,

    /// <summary>Sits in a Socket and changes only the Projectile of its place and that Projectile's Payloads.</summary>
    Modifier,
}

/// <summary>A Spell in <see cref="Content.Spells"/>.</summary>
public readonly record struct SpellId(int Index) : IHandle<SpellId>
{
    public static SpellId At(int index) => new(index);
}

/// <summary>
/// What a Projectile carries into the world. <see cref="Speed"/> is sub-Cells per tick, <see cref="Lifetime"/>
/// ticks, <see cref="Bounces"/> how many walls it bounces off before a wall stops it, and <see cref="Trail"/>
/// the Material it sets in the Cells it passes (<see cref="MaterialId.None"/> for none).
/// </summary>
public readonly record struct ProjectileStats(int Damage, int Speed, int Lifetime, int Bounces = 0, MaterialId Trail = MaterialId.None) : IStateHashed
{
    /// <summary>How many more bodies its first hit arcs on to, each the nearest one not yet struck in sight of the last.</summary>
    public int Chains { get; init; }

    /// <summary>How many bodies it passes through, hurting each, before one stops it.</summary>
    public int Pierces { get; init; }

    /// <summary>How many Projectiles it splits into where a body stops it, 0 for none. They split no more.</summary>
    public int Forks { get; init; }

    /// <summary>How far it turns toward the nearest body each tick, in 1/<see cref="Raster.Turns.Whole"/> of a turn.</summary>
    public int Homing { get; init; }

    /// <summary>The radius of its Blast where it hits, in Cells; 0 for none.</summary>
    public int Blast { get; init; }

    /// <summary>Whether it sets what it hits Burning and its Blast sets the Cells it reaches alight.</summary>
    public bool Ignites { get; init; }

    /// <summary>The percent added to how near it must pass a body to hit it and to the radius of its Blast.</summary>
    public int Area { get; init; }

    /// <summary><paramref name="cells"/> grown by <see cref="Area"/>.</summary>
    public int Grown(int cells) => cells * (100 + Area) / 100;

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Damage);
        hasher.Add(Speed);
        hasher.Add(Lifetime);
        hasher.Add(Bounces);
        hasher.Add((int)Trail);
        hasher.Add(Chains);
        hasher.Add(Pierces);
        hasher.Add(Forks);
        hasher.Add(Homing);
        hasher.Add(Blast);
        hasher.Add(Ignites ? 1 : 0);
        hasher.Add(Area);
    }
}

/// <summary>
/// One Spell: its kind and the values it adds to a cast (Cast Delay and Recharge Time in ticks, Spread
/// in 1/<see cref="Raster.Turns.Whole"/> of a turn, each may be negative), what a Projectile costs and
/// puts in the world, and what a Modifier does to the Projectile it supports (ADR 0013).
/// </summary>
public sealed record SpellDef(NamespacedId Id, SpellKind Kind) : IDefinition
{
    /// <summary>The name the interface shows, in the letters <see cref="Raster.TinyFont"/> draws.</summary>
    public string Name { get; init; } = "";

    /// <summary>What it does, in a sentence the interface shows, in the letters <see cref="Raster.TinyFont"/> draws.</summary>
    public string Description { get; init; } = "";

    /// <summary>A Projectile's cost in whole Mana. Only a Projectile reads it.</summary>
    public int Mana { get; init; }

    /// <summary>The percent a Modifier multiplies its Projectile's cost by. Only a Modifier reads it.</summary>
    public int ManaMultiplier { get; init; } = 100;

    public int CastDelay { get; init; }

    public int RechargeTime { get; init; }

    public int Spread { get; init; }

    /// <summary>How many more copies of its Projectile a Modifier fires, each rolling its own Spread.</summary>
    public int ExtraProjectiles { get; init; }

    /// <summary>What a Projectile launches.</summary>
    public ProjectileStats Projectile { get; init; }

    /// <summary>What a Modifier does to its Projectile.</summary>
    public Func<ProjectileStats, ProjectileStats>? Modify { get; init; }

    /// <summary>Whether a Modifier is a Trigger: its Payload Socket holds a Projectile that its Projectile releases where it hits, with every Modifier of its place. Only a Modifier reads it.</summary>
    public bool Trigger { get; init; }

    /// <summary>The Family of a Modifier that is the stronger form of another; null for its own. A Projectile holds one Modifier of each Family.</summary>
    public NamespacedId? Family { get; init; }

    /// <summary>The Modifier two of this one combine into, or null when it does not combine.</summary>
    public NamespacedId? CombinesInto { get; init; }

    /// <summary>The Family it belongs to: <see cref="Family"/>, or its own id.</summary>
    public NamespacedId FamilyId => Family ?? Id;

    /// <summary>The Sprite name its Projectile is drawn with, one per <see cref="Rendering.SpriteNames.ProjectileDirections"/>.</summary>
    public string Look { get; init; } = "";

    /// <summary>The Sprite name of its icon in the interface.</summary>
    public string Icon { get; init; } = "";

    /// <summary>The Sound Cue its Projectile raises where it bounces or meets something.</summary>
    public SoundCue Impact { get; init; } = SoundCue.Impact;

    /// <summary>How its Projectile glows, trails and hits: presentation only.</summary>
    public Rendering.SpellEffect Effect { get; init; } = Rendering.SpellEffect.Default;
}
