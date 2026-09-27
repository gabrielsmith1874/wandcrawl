using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Wands;

/// <summary>What a Projectile met on a tick: a wall, a bounce, a Training Dummy, water putting its trail out, an enemy, or fire lighting it.</summary>
public enum ImpactKind : byte
{
    Wall,
    Bounce,
    Dummy,
    Quench,
    Enemy,
    Kindle,
}

/// <summary>
/// Where a Projectile of <paramref name="Spell"/> met something on the last tick, on the ground, in Cells, the damage it
/// dealt there and whether it released a Payload. Output for sound and sight, never read back.
/// </summary>
public readonly record struct Impact(ImpactKind Kind, SpellId Spell, int X, int Y, int Damage = 0, bool Released = false);

/// <summary>
/// Moves every Projectile in Entity order, a Cell at a time so none passes through a wall: it bounces
/// off walls while it has Bounces left, else a wall stops it; it hits the first Training Dummy it comes
/// within <see cref="Dummy.Radius"/> of, or the first enemy past its spawn Telegraph it comes within
/// <see cref="EnemyReach"/> Cells of its body, which it hurts and knocks along its way (a burning trail
/// sets it Burning); one carrying a Payload releases it where it hits, around the way it
/// was flying, and a Payload released on a body passes through that body until it is clear of it; a trail sets the Cells it passes to its Material (passing over ice), until water puts it out; fire it
/// flies through, or the flame of a lit brazier within <see cref="FlameReach"/> Cells across and down alike, gives it a fire trail; and a
/// Projectile past its lifetime is gone without a hit. A Projectile cast from the Wand first crosses from the
/// Wizard to the Wand's orb, meeting walls and bodies but leaving no trail and catching no fire, so it never skips what stands between.
/// </summary>
/// <param name="braziers">The foot of every lit brazier, which the scene may refill between Floors.</param>
public sealed class ProjectileSystem(MaterialLayer layer, IReadOnlyList<(int X, int Y)>? braziers = null) : ISystem
{
    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile, Position>();
    private static readonly QueryDescription Dummies = new QueryDescription().WithAll<Dummy, Position>();
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    /// <summary>How far past an enemy's body a Projectile's ground point may pass and still hit it, in Cells.</summary>
    public const int EnemyReach = 2;

    /// <summary>How near a lit brazier's foot a Projectile's ground point passes through its flame, in Cells across and down alike.</summary>
    public const int FlameReach = 3;

    /// <summary>How hard a Projectile knocks an enemy, in sub-Cells per tick at first.</summary>
    public const int EnemyKnock = Position.SubCells * 2;

    private readonly List<Entity> _gone = [];
    private readonly List<(Position At, int Angle, CastProjectile Projectile, Entity? Body)> _released = [];
    // Projectiles cast since the last tick and the orb each leaves from; empty between ticks.
    private readonly List<(Entity Entity, Position Orb)> _leaving = [];
    private readonly List<(Entity Entity, Position At)> _dummies = [];
    private readonly List<(Entity Entity, Position At, int Reach, int Knock)> _enemies = [];
    private readonly List<Impact> _impacts = [];
    private readonly IReadOnlyList<(int X, int Y)> _braziers = braziers ?? [];

    // How a leg of flight ended: still flying, turned off a wall, or gone.
    private enum Flight
    {
        On,
        Bounced,
        Gone,
    }

    /// <summary>What the Projectiles met on the last tick, in the order they met it.</summary>
    public IReadOnlyList<Impact> Impacts => _impacts;

    /// <summary>
    /// Puts <paramref name="projectile"/> into the world at ground point <paramref name="at"/>, flying at <paramref name="angle"/>,
    /// passing through <paramref name="passing"/> until it is clear of it.
    /// </summary>
    public static Entity Launch(World world, Position at, int angle, CastProjectile projectile, Entity? passing = null)
    {
        var (sin, cos) = IntMath.SinCos(angle);
        var speed = projectile.Stats.Speed;
        var p = new Projectile(projectile.Spell, projectile.Stats, (int)IntMath.Scale(speed, sin), -(int)IntMath.Scale(speed, cos), 0, projectile.Payload, passing);
        return world.Create(at, p);
    }

    /// <summary>
    /// Puts <paramref name="projectile"/> into the world as the Wand casts it: from a Wizard standing at ground point
    /// <paramref name="feet"/>, leaving from the Wand's orb over <paramref name="orb"/>, flying at <paramref name="angle"/>.
    /// Its next tick crosses from the Wizard to the orb before it flies on.
    /// </summary>
    public Entity Cast(World world, Position feet, Position orb, int angle, CastProjectile projectile)
    {
        var entity = Launch(world, feet, angle, projectile);
        _leaving.Add((entity, orb));
        return entity;
    }

    public void Update(Run run)
    {
        var world = run.World;
        _impacts.Clear();
        _dummies.Clear();
        _enemies.Clear();
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var at = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (enemies[i].Active)
                {
                    var kind = run.Content.Enemies[enemies[i].Kind];
                    _enemies.Add((chunk.Entities[i], at[i], kind.Radius + EnemyReach, EnemyKnock * kind.KnockPercent / 100));
                }
            }
        }

        foreach (ref var chunk in world.Query(Dummies))
        {
            var dummies = chunk.GetSpan<Dummy>();
            var at = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                dummies[i].ShownTicks = Math.Max(0, dummies[i].ShownTicks - 1);
                _dummies.Add((chunk.Entities[i], at[i]));
            }
        }

        foreach (ref var chunk in world.Query(Flying))
        {
            var projectiles = chunk.GetSpan<Projectile>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (!Fly(world, ref projectiles[i], ref positions[i], Orb(chunk.Entities[i])))
                {
                    _gone.Add(chunk.Entities[i]);
                }
            }
        }

        foreach (var entity in _gone)
        {
            world.Destroy(entity);
        }

        foreach (var (at, angle, projectile, body) in _released)
        {
            Launch(world, at, angle, projectile, body);
        }

        _gone.Clear();
        _released.Clear();
        _leaving.Clear();
    }

    /// <summary>The orb a Projectile cast since the last tick leaves from, or null.</summary>
    private Position? Orb(Entity entity)
    {
        foreach (var (leaving, orb) in _leaving)
        {
            if (leaving == entity)
            {
                return orb;
            }
        }

        return null;
    }

    /// <summary>One tick of flight, first across to <paramref name="orb"/> when it was just cast; false when the Projectile is gone.</summary>
    private bool Fly(World world, ref Projectile p, ref Position at, Position? orb)
    {
        if (++p.Age > p.Stats.Lifetime)
        {
            return false;
        }

        // Launched from inside a wall: it hits the wall at once.
        if (Walled(at.CellX, at.CellY))
        {
            Hit(ImpactKind.Wall, p, at);
            return false;
        }

        if (orb is { } o)
        {
            var crossed = Move(world, ref p, ref at, o.X - at.X, o.Y - at.Y, trail: false);
            if (crossed != Flight.On)
            {
                return crossed == Flight.Bounced;
            }
        }

        return Move(world, ref p, ref at, p.Vx, p.Vy, trail: true) != Flight.Gone;
    }

    /// <summary>Moves by (<paramref name="dx"/>, <paramref name="dy"/>) a Cell at a time, leaving its trail when <paramref name="trail"/>, until it bounces or is gone.</summary>
    private Flight Move(World world, ref Projectile p, ref Position at, int dx, int dy, bool trail)
    {
        var steps = (Math.Max(Math.Abs(dx), Math.Abs(dy)) / Position.SubCells) + 1;
        var start = at;
        for (var s = 1; s <= steps; s++)
        {
            var next = new Position(start.X + (dx * s / steps), start.Y + (dy * s / steps));
            var (cx, cy) = (next.CellX, next.CellY);
            if ((cx, cy) != (at.CellX, at.CellY))
            {
                if (Walled(cx, cy))
                {
                    if (p.Stats.Bounces > 0)
                    {
                        Bounce(ref p, at, cx, cy);
                        _impacts.Add(new(ImpactKind.Bounce, p.Spell, at.CellX, at.CellY));
                        return Flight.Bounced;
                    }

                    Hit(ImpactKind.Wall, p, at);
                    return Flight.Gone;
                }

                if (trail)
                {
                    Trail(ref p, cx, cy);
                }
            }

            at = next;
            foreach (var (entity, foot) in _dummies)
            {
                if (Meets(ref p, entity, at, foot, Dummy.Radius))
                {
                    world.Get<Dummy>(entity).Hit(p.Stats.Damage);
                    Hit(ImpactKind.Dummy, p, at, entity);
                    return Flight.Gone;
                }
            }

            foreach (var (entity, foot, reach, knock) in _enemies)
            {
                ref var health = ref world.Get<Health>(entity);
                if (Meets(ref p, entity, at, foot, reach) && !health.Dead)
                {
                    var (kx, ky) = Steering.Toward((long)p.Vx * 64, (long)p.Vy * 64, knock);
                    health.Hurt(p.Stats.Damage, 0, kx, ky);
                    if (p.Stats.Trail == MaterialId.Fire)
                    {
                        health.Burning = Math.Max(health.Burning, HealthSystem.EnemyBurnTicks);
                    }

                    Hit(ImpactKind.Enemy, p, at, entity);
                    return Flight.Gone;
                }
            }
        }

        return Flight.On;
    }

    private bool Walled(int x, int y) => FootingCatalog.At(layer, x, y).Impassable;

    /// <summary>
    /// Whether a Projectile at <paramref name="at"/> meets <paramref name="body"/>, standing at <paramref name="foot"/>, within
    /// <paramref name="reach"/> Cells: never the body it passes through, until it is out of reach and flying away from it.
    /// </summary>
    private static bool Meets(ref Projectile p, Entity body, Position at, Position foot, int reach)
    {
        var within = Steering.Within(at, foot, reach);
        if (p.Passing != body)
        {
            return within;
        }

        // Flying away, not just out of reach: a body knocked on ahead of it is not met again at once.
        if (!within && (((long)(foot.X - at.X) * p.Vx) + ((long)(foot.Y - at.Y) * p.Vy)) < 0)
        {
            p.Passing = null;
        }

        return false;
    }

    /// <summary>Turns the velocity off the wall at (cx, cy): the side it crossed, or straight back off a corner.</summary>
    private void Bounce(ref Projectile p, Position at, int cx, int cy)
    {
        var acrossX = cx != at.CellX && Walled(cx, at.CellY);
        var acrossY = cy != at.CellY && Walled(at.CellX, cy);
        if (acrossX || !acrossY)
        {
            p.Vx = -p.Vx;
        }

        if (acrossY || !acrossX)
        {
            p.Vy = -p.Vy;
        }

        p.Stats = p.Stats with { Bounces = p.Stats.Bounces - 1 };
    }

    /// <summary>Records the hit and the Payload to release where it hit, around the way it was flying, passing through <paramref name="body"/>.</summary>
    private void Hit(ImpactKind kind, in Projectile p, Position at, Entity? body = null)
    {
        _impacts.Add(new(kind, p.Spell, at.CellX, at.CellY, kind is ImpactKind.Enemy or ImpactKind.Dummy ? p.Stats.Damage : 0, p.Payload is { Count: > 0 }));
        var heading = IntMath.Angle(p.Vx, p.Vy);
        foreach (var released in p.Payload ?? [])
        {
            _released.Add((at, heading + released.Offset, released, body));
        }
    }

    private void Trail(ref Projectile p, int x, int y)
    {
        if (!layer.TryGetCell(x, y, out var cell))
        {
            return;
        }

        var trail = p.Stats.Trail;
        if (trail == MaterialId.None)
        {
            if (cell.Material == MaterialId.Fire || HealthSystem.NearFlame(_braziers, x, y, FlameReach))
            {
                p.Stats = p.Stats with { Trail = MaterialId.Fire };
                _impacts.Add(new(ImpactKind.Kindle, p.Spell, x, y));
            }
        }
        else if (cell.Material is MaterialId.Water or MaterialId.ChargedWater)
        {
            p.Stats = p.Stats with { Trail = MaterialId.None };
            _impacts.Add(new(ImpactKind.Quench, p.Spell, x, y));
        }
        else if (cell.Material != trail && cell.Material != MaterialId.Ice)
        {
            layer.Place(x, y, trail);
        }
    }
}
