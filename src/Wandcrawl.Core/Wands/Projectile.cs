using Arch.Core;
using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// A Projectile in the world: the Spell that launched it, its stats (Bounces counting down, a Trail
/// that fire lights and water puts out), its velocity in sub-Cells per tick, its age in ticks, the
/// Payload a Trigger gave it to release on a hit, and, for a Payload released on a body, that body, which it
/// passes through until it is clear of it. Its <see cref="Entities.Position"/> is the point on the ground under it.
/// </summary>
public record struct Projectile(SpellId Spell, ProjectileStats Stats, int Vx, int Vy, int Age, IReadOnlyList<CastProjectile>? Payload, Entity? Passing = null) : IStateHashed
{
    /// <summary>How high above its ground point a Projectile flies and is drawn: the height the Wand floats at by the Wizard's chest, in Cells.</summary>
    public const int Height = 10;

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Spell.Index);
        Stats.AddTo(hasher);
        hasher.Add(Vx);
        hasher.Add(Vy);
        hasher.Add(Age);
        CastProjectile.AddAll(hasher, Payload);
        hasher.Add(Passing?.Id ?? -1);
        hasher.Add(Passing?.Version ?? -1);
    }
}

/// <summary>
/// A Training Dummy: the damage it has taken in all, and the damage shown over it, counting the hits
/// that land while it still shows, for <see cref="ShownTicks"/> more ticks.
/// </summary>
public record struct Dummy(int Taken, int Shown, int ShownTicks) : IStateHashed
{
    /// <summary>Ticks a hit's damage stays shown, and the dummy flashes for the first few.</summary>
    public const int ShowTicks = 45;

    public const int FlashTicks = ShowTicks - 5;

    /// <summary>How near its foot a Projectile's ground point must pass to hit it, in Cells.</summary>
    public const int Radius = 5;

    public void Hit(int damage)
    {
        Taken += damage;
        Shown = ShownTicks > 0 ? Shown + damage : damage;
        ShownTicks = ShowTicks;
    }

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Taken);
        hasher.Add(Shown);
        hasher.Add(ShownTicks);
    }
}
