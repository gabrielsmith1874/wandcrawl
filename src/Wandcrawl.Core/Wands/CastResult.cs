using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// A Projectile a cast launches: its Spell, its stats once every Modifier of its group applied, its
/// angle off the aim (Spread, in 1/<see cref="Raster.Turns.Whole"/> of a turn) and the Payload a Trigger
/// in its group gave it to release on a hit (empty when the draws found nothing; null with no Trigger).
/// </summary>
public sealed record CastProjectile(SpellId Spell, ProjectileStats Stats, int Offset, IReadOnlyList<CastProjectile>? Payload) : IStateHashed
{
    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Spell.Index);
        Stats.AddTo(hasher);
        hasher.Add(Offset);
        AddAll(hasher, Payload);
    }

    /// <summary>Adds <paramref name="projectiles"/> to the hash, a null list apart from an empty one.</summary>
    public static void AddAll(StateHasher hasher, IReadOnlyList<CastProjectile>? projectiles)
    {
        hasher.Add(projectiles?.Count ?? -1);
        foreach (var p in projectiles ?? [])
        {
            p.AddTo(hasher);
        }
    }
}

/// <summary>
/// One cast: the main group's Projectiles, which leave the Wand together; this cast's Cast Delay;
/// whether the Wand recharges after it; and the wait before it can cast again, the longer of the two.
/// </summary>
public sealed record CastResult(IReadOnlyList<CastProjectile> Projectiles, int CastDelay, bool Recharged, int Wait);

/// <summary>
/// What a place fires, its Modifiers applied: the Projectile's stats, how many copies leave, the Cast Delay and
/// Recharge Time it adds to the cast, and its Spread with the Wand's (below zero means none).
/// </summary>
public readonly record struct SupportedProjectile(ProjectileStats Stats, int Copies, int CastDelay, int RechargeTime, int Spread);
