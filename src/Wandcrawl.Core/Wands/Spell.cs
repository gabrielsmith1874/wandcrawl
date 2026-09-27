using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Wands;

/// <summary>The three kinds of Spell the draw rule knows. An engine concept, so a closed enum (ADR 0008, ADR 0009).</summary>
public enum SpellKind : byte
{
    /// <summary>Added to its group; draws nothing.</summary>
    Projectile,

    /// <summary>Changes every Projectile of its group, then draws one more Spell into it.</summary>
    Modifier,

    /// <summary>Makes its <see cref="SpellDef.Draws"/> draws into its group.</summary>
    Multicast,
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
    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Damage);
        hasher.Add(Speed);
        hasher.Add(Lifetime);
        hasher.Add(Bounces);
        hasher.Add((int)Trail);
    }
}

/// <summary>
/// One Spell: its kind and the values it adds to a cast (Mana in whole Mana, Cast Delay and Recharge
/// Time in ticks, Spread in 1/<see cref="Raster.Turns.Whole"/> of a turn, each may be negative), what a
/// Projectile puts in the world, and what a Modifier does to the Projectiles of its group.
/// </summary>
public sealed record SpellDef(NamespacedId Id, SpellKind Kind) : IDefinition
{
    /// <summary>The name the interface shows, in the letters <see cref="Raster.TinyFont"/> draws.</summary>
    public string Name { get; init; } = "";

    public int Mana { get; init; }

    public int CastDelay { get; init; }

    public int RechargeTime { get; init; }

    public int Spread { get; init; }

    /// <summary>How many draws a Multicast makes.</summary>
    public int Draws { get; init; } = 1;

    /// <summary>What a Projectile launches.</summary>
    public ProjectileStats Projectile { get; init; }

    /// <summary>What a Modifier does to each Projectile of its group.</summary>
    public Func<ProjectileStats, ProjectileStats>? Modify { get; init; }

    /// <summary>Whether a Modifier is a Trigger: after its own draw it makes one more, into the Payload every Projectile of its group carries. Only a Modifier reads it.</summary>
    public bool Trigger { get; init; }

    /// <summary>The Sprite name its Projectile is drawn with, one per <see cref="Rendering.SpriteNames.ProjectileDirections"/>.</summary>
    public string Look { get; init; } = "";

    /// <summary>The Sprite name of its icon in the interface.</summary>
    public string Icon { get; init; } = "";

    /// <summary>The Sound Cue its Projectile raises where it bounces or meets something.</summary>
    public SoundCue Impact { get; init; } = SoundCue.Impact;

    /// <summary>How its Projectile glows, trails and hits: presentation only.</summary>
    public Rendering.SpellEffect Effect { get; init; } = Rendering.SpellEffect.Default;
}
