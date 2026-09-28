using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Wands;

/// <summary>What a Projectile met on a tick: a wall, a bounce, a Training Dummy, water putting its trail out, an enemy, fire lighting it, an arc on to another body, or its Blast.</summary>
public enum ImpactKind : byte
{
    Wall,
    Bounce,
    Dummy,
    Quench,
    Enemy,
    Kindle,
    Arc,
    Blast,
}

/// <summary>
/// Where a Projectile of <paramref name="Spell"/> met something on the last tick, on the ground, in Cells, the damage it
/// dealt there and whether it released a Payload; a Blast's <paramref name="Radius"/> in Cells, and the Cell an arc leapt
/// from (<paramref name="FromX"/>, <paramref name="FromY"/>). Output for sound and sight, never read back.
/// </summary>
public readonly record struct Impact(ImpactKind Kind, SpellId Spell, int X, int Y, int Damage = 0, bool Released = false, int Radius = 0, int FromX = 0, int FromY = 0);

/// <summary>
/// Moves every Projectile in Entity order, a Cell at a time so none passes through a wall: it bounces
/// off walls while it has Bounces left, else a wall stops it; it hits the first body it comes near, a Training Dummy
/// within <see cref="Dummy.Radius"/> or an enemy past its spawn Telegraph within <see cref="EnemyReach"/> Cells of its
/// body (both grown by its Area), which it hurts and knocks along its way (a burning trail, or one that ignites, sets it
/// Burning); one carrying a Payload releases it where it hits, around the way it was flying, and a Payload released on a body passes through that body until it is clear of it; one with a Blast explodes
/// where it hits, hurting every other body within its radius and, when it ignites, setting the Cells there alight; its
/// first hit arcs on to its Chains more bodies, each the nearest one not yet struck within <see cref="ChainReach"/> Cells in sight of the last; it passes
/// through its Pierces bodies, never meeting one again, and a body that stops it splits it into its Forks, which pass through that body as a Payload does and meet none it pierced; one that homes turns toward the nearest
/// body within <see cref="HomingReach"/> Cells; a trail sets the Cells it passes to its Material (passing over ice), until water puts it out; fire it
/// flies through, or the flame of a lit brazier within <see cref="FlameReach"/> Cells across and down alike, gives it a fire trail; and a
/// Projectile past its lifetime is gone without a hit. A Projectile passing within <see cref="Breakable.Radius"/> of a
/// Breakable, or a Blast reaching one, breaks it without stopping, and it spills its Material and drops its Gold where it stood. A Projectile cast from the Wand first crosses from the
/// Wizard to the Wand's orb, meeting walls and bodies but leaving no trail and catching no fire, so it never skips what stands between.
/// </summary>
/// <param name="braziers">The foot of every lit brazier, which the scene may refill between Floors.</param>
public sealed class ProjectileSystem(MaterialLayer layer, IReadOnlyList<(int X, int Y)>? braziers = null) : ISystem
{
    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Projectile, Position>();
    private static readonly QueryDescription Dummies = new QueryDescription().WithAll<Dummy, Position>();
    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();
    private static readonly QueryDescription Breakables = new QueryDescription().WithAll<Breakable, Position>();

    /// <summary>How far past an enemy's body a Projectile's ground point may pass and still hit it, in Cells.</summary>
    public const int EnemyReach = 2;

    /// <summary>How near a lit brazier's foot a Projectile's ground point passes through its flame, in Cells across and down alike.</summary>
    public const int FlameReach = 3;

    /// <summary>How hard a Projectile knocks an enemy, in sub-Cells per tick at first.</summary>
    public const int EnemyKnock = Position.SubCells * 2;

    /// <summary>How far an arc leaps from one body to the next, in Cells.</summary>
    public const int ChainReach = 64;

    /// <summary>How near a body must be for a homing Projectile to turn toward it, in Cells.</summary>
    public const int HomingReach = 96;

    /// <summary>The widest a Blast reaches, in Cells, however grown: it bounds the Cells one sets alight.</summary>
    public const int MostBlast = 24;

    /// <summary>How far either way of its heading the outermost of the Projectiles a Fork splits into flies, in 1/<see cref="Turns.Whole"/> of a turn.</summary>
    public const int ForkSpread = Turns.Whole / 12;

    private readonly List<Entity> _gone = [];
    private readonly List<(Position At, int Angle, CastProjectile Projectile, Entity? Body, IReadOnlyList<Entity>? Pierced)> _released = [];
    // Projectiles cast since the last tick and the orb each leaves from; empty between ticks.
    private readonly List<(Entity Entity, Position Orb)> _leaving = [];
    private readonly List<Target> _targets = [];
    private readonly List<int> _chained = [];
    private readonly List<Impact> _impacts = [];

    // The Breakables standing at the start of the tick, and those broken on it, in the order broken.
    private readonly List<(Entity Entity, Position At, Breakable Breakable)> _standing = [];
    private readonly List<(Entity Entity, Position At, Breakable Breakable)> _broken = [];
    private readonly List<(PropKind Look, int X, int Y)> _brokenLooks = [];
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

    /// <summary>The Breakables broken on the last tick, how each looked and the Cell it stood on, in the order broken.</summary>
    public IReadOnlyList<(PropKind Look, int X, int Y)> Broken => _brokenLooks;

    /// <summary>
    /// Puts <paramref name="projectile"/> into the world at ground point <paramref name="at"/>, flying at <paramref name="angle"/>,
    /// passing through <paramref name="passing"/> until it is clear of it and never meeting the bodies <paramref name="pierced"/>.
    /// </summary>
    public static Entity Launch(World world, Position at, int angle, CastProjectile projectile, Entity? passing = null, IReadOnlyList<Entity>? pierced = null)
    {
        var (sin, cos) = IntMath.SinCos(angle);
        var speed = projectile.Stats.Speed;
        var p = new Projectile(projectile.Spell, projectile.Stats, (int)IntMath.Scale(speed, sin), -(int)IntMath.Scale(speed, cos), 0, projectile.Payload, passing) { Pierced = pierced };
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
        _targets.Clear();
        _standing.Clear();
        _brokenLooks.Clear();
        foreach (ref var chunk in world.Query(Breakables))
        {
            var breakables = chunk.GetSpan<Breakable>();
            var at = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                _standing.Add((chunk.Entities[i], at[i], breakables[i]));
            }
        }

        foreach (ref var chunk in world.Query(Dummies))
        {
            var dummies = chunk.GetSpan<Dummy>();
            var at = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                dummies[i].ShownTicks = Math.Max(0, dummies[i].ShownTicks - 1);
                _targets.Add(new(chunk.Entities[i], at[i], Dummy.Radius, 0, IsDummy: true));
            }
        }

        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var at = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var kind = run.Content.Enemies[enemies[i].Kind];
                if (enemies[i].Active && !kind.Brain.Untouchable(enemies[i]))
                {
                    _targets.Add(new(chunk.Entities[i], at[i], kind.Radius + EnemyReach, EnemyKnock * kind.KnockPercent / 100, IsDummy: false));
                }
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

        foreach (var (at, angle, projectile, body, pierced) in _released)
        {
            Launch(world, at, angle, projectile, body, pierced);
        }

        foreach (var (entity, at, breakable) in _broken)
        {
            world.Destroy(entity);
            layer.Deposit(at.CellX, at.CellY, breakable.Spill, Breakable.SpillCells, onto: cell => !FootingCatalog.Of(cell).Impassable);
            if (breakable.Gold > 0)
            {
                CoinSystem.Drop(world, layer, at.CellX, at.CellY, breakable.Gold);
            }

            _brokenLooks.Add((breakable.Look, at.CellX, at.CellY));
        }

        _broken.Clear();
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
            Hit(world, ImpactKind.Wall, p, at);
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

        if (p.Stats.Homing > 0)
        {
            Home(world, ref p, at);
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

                    Hit(world, ImpactKind.Wall, p, at);
                    return Flight.Gone;
                }

                if (trail)
                {
                    Trail(ref p, cx, cy);
                }
            }

            at = next;
            Break(at, p.Stats.Grown(Breakable.Radius));
            var struck = Reached(world, ref p, at);
            if (struck < 0)
            {
                continue;
            }

            var target = _targets[struck];
            Hurt(world, p.Stats, target, p.Vx, p.Vy);
            Hit(world, target.IsDummy ? ImpactKind.Dummy : ImpactKind.Enemy, p, at, target.Entity);
            Chain(world, ref p, struck);
            if (p.Stats.Pierces > 0)
            {
                p.Stats = p.Stats with { Pierces = p.Stats.Pierces - 1 };
                p.Pierced = [.. p.Pierced ?? [], target.Entity];
                continue;
            }

            Fork(p, at, target.Entity);
            return Flight.Gone;
        }

        return Flight.On;
    }

    /// <summary>The first body, in the order gathered, that a Projectile at <paramref name="at"/> meets, or -1.</summary>
    private int Reached(World world, ref Projectile p, Position at)
    {
        for (var i = 0; i < _targets.Count; i++)
        {
            var t = _targets[i];
            if (Meets(ref p, t.Entity, at, t.At, p.Stats.Grown(t.Reach)) && Alive(world, t))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Whether a Projectile at <paramref name="at"/> meets <paramref name="body"/>, standing at <paramref name="foot"/>, within
    /// <paramref name="reach"/> Cells: never a body it pierced, nor the body it passes through until it is out of reach and flying away from it.
    /// </summary>
    private static bool Meets(ref Projectile p, Entity body, Position at, Position foot, int reach)
    {
        if (p.Pierced?.Contains(body) == true)
        {
            return false;
        }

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

    private static bool Alive(World world, in Target t) => t.IsDummy || !world.Get<Health>(t.Entity).Dead;

    /// <summary>Hurts <paramref name="target"/> as <paramref name="stats"/> say, knocking it along (<paramref name="dx"/>, <paramref name="dy"/>).</summary>
    private static void Hurt(World world, in ProjectileStats stats, in Target target, int dx, int dy)
    {
        if (target.IsDummy)
        {
            world.Get<Dummy>(target.Entity).Hit(stats.Damage);
            return;
        }

        ref var health = ref world.Get<Health>(target.Entity);
        var (kx, ky) = Steering.Toward((long)dx * 64, (long)dy * 64, target.Knock);
        health.Hurt(stats.Damage, 0, kx, ky);
        if (stats.Ignites || stats.Trail == MaterialId.Fire)
        {
            health.Burning = Math.Max(health.Burning, HealthSystem.EnemyBurnTicks);
        }
    }

    /// <summary>Hurts a body a Projectile did not fly into, an arc's or a Blast's, and records the hit at its foot.</summary>
    private void Strike(World world, SpellId spell, in ProjectileStats stats, in Target target, int dx, int dy)
    {
        Hurt(world, stats, target, dx, dy);
        _impacts.Add(new(target.IsDummy ? ImpactKind.Dummy : ImpactKind.Enemy, spell, target.At.CellX, target.At.CellY, stats.Damage));
    }

    /// <summary>
    /// Arcs on from the body at <paramref name="struck"/> to <see cref="ProjectileStats.Chains"/> more, each the nearest
    /// living one not yet struck within <see cref="ChainReach"/> Cells in sight of the last; each explodes when it carries a Blast. Spends every Chain.
    /// </summary>
    private void Chain(World world, ref Projectile p, int struck)
    {
        if (p.Stats.Chains <= 0)
        {
            return;
        }

        _chained.Clear();
        _chained.Add(struck);
        var from = _targets[struck].At;
        for (var c = 0; c < p.Stats.Chains; c++)
        {
            var (next, best) = (-1, long.MaxValue);
            for (var i = 0; i < _targets.Count; i++)
            {
                var t = _targets[i];
                var (dx, dy) = ((long)t.At.X - from.X, (long)t.At.Y - from.Y);
                var d = (dx * dx) + (dy * dy);
                if (d < best && !_chained.Contains(i) && Alive(world, t) && Steering.Within(from, t.At, ChainReach) && InSight(from, t.At))
                {
                    (next, best) = (i, d);
                }
            }

            if (next < 0)
            {
                break;
            }

            var to = _targets[next];
            Strike(world, p.Spell, p.Stats, to, to.At.X - from.X, to.At.Y - from.Y);
            _impacts.Add(new(ImpactKind.Arc, p.Spell, to.At.CellX, to.At.CellY, FromX: from.CellX, FromY: from.CellY));
            if (p.Stats.Blast > 0)
            {
                Explode(world, p.Spell, p.Stats, to.At, to.Entity);
            }

            _chained.Add(next);
            from = to.At;
        }

        p.Stats = p.Stats with { Chains = 0 };
    }

    /// <summary>Whether no wall stands on the straight line between <paramref name="a"/> and <paramref name="b"/>.</summary>
    private bool InSight(Position a, Position b)
    {
        var (dx, dy) = (b.X - a.X, b.Y - a.Y);
        var steps = (Math.Max(Math.Abs(dx), Math.Abs(dy)) / Position.SubCells) + 1;
        for (var s = 1; s < steps; s++)
        {
            var at = new Position(a.X + (dx * s / steps), a.Y + (dy * s / steps));
            if (Walled(at.CellX, at.CellY))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// A Blast of <paramref name="stats"/> at <paramref name="at"/>: every living body within its radius but Entity
    /// <paramref name="struck"/>, the body it went off on, is hurt and knocked outward, and, when it ignites, every Cell within it that is not a wall, a chasm or water is set alight.
    /// </summary>
    private void Explode(World world, SpellId spell, in ProjectileStats stats, Position at, Entity? struck = null)
    {
        var radius = Math.Min(MostBlast, stats.Grown(stats.Blast));
        _impacts.Add(new(ImpactKind.Blast, spell, at.CellX, at.CellY, Radius: radius));
        Break(at, radius);
        foreach (var t in _targets)
        {
            if (t.Entity != struck && Alive(world, t) && Steering.Within(at, t.At, radius))
            {
                Strike(world, spell, stats, t, t.At.X - at.X, t.At.Y - at.Y);
            }
        }

        if (!stats.Ignites)
        {
            return;
        }

        for (var y = -radius; y <= radius; y++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                var (cx, cy) = (at.CellX + x, at.CellY + y);
                if ((x * x) + (y * y) <= radius * radius && layer.TryGetCell(cx, cy, out var cell) && !FootingCatalog.Of(cell).Impassable
                    && cell.Material is not (MaterialId.Water or MaterialId.ChargedWater or MaterialId.Ice or MaterialId.Fire))
                {
                    layer.Place(cx, cy, MaterialId.Fire);
                }
            }
        }
    }

    /// <summary>Splits a Projectile stopped at <paramref name="at"/> by <paramref name="body"/> into its Forks, fanned about its heading; they carry no Payload, pass through that body and split no more.</summary>
    private void Fork(in Projectile p, Position at, Entity body)
    {
        var count = p.Stats.Forks;
        if (count < 2)
        {
            return;
        }

        var heading = IntMath.Angle(p.Vx, p.Vy);
        var stats = p.Stats with { Forks = 0, Lifetime = Math.Max(1, p.Stats.Lifetime - p.Age) };
        for (var i = 0; i < count; i++)
        {
            _released.Add((at, heading - ForkSpread + (i * 2 * ForkSpread / (count - 1)), new CastProjectile(p.Spell, stats, 0, null), body, p.Pierced));
        }
    }

    /// <summary>Turns a homing Projectile at <paramref name="at"/> by at most its Homing toward the nearest living body within <see cref="HomingReach"/> Cells.</summary>
    private void Home(World world, ref Projectile p, Position at)
    {
        var (target, best) = (-1, long.MaxValue);
        for (var i = 0; i < _targets.Count; i++)
        {
            var t = _targets[i];
            var (dx, dy) = ((long)t.At.X - at.X, (long)t.At.Y - at.Y);
            var d = (dx * dx) + (dy * dy);
            if (d < best && t.Entity != p.Passing && p.Pierced?.Contains(t.Entity) != true && Alive(world, t) && Steering.Within(at, t.At, HomingReach))
            {
                (target, best) = (i, d);
            }
        }

        if (target < 0)
        {
            return;
        }

        var heading = IntMath.Angle(p.Vx, p.Vy);
        var want = IntMath.Angle(_targets[target].At.X - at.X, _targets[target].At.Y - at.Y);
        var turn = ((((want - heading) % Turns.Whole) + Turns.Whole + (Turns.Whole / 2)) % Turns.Whole) - (Turns.Whole / 2);
        var (sin, cos) = IntMath.SinCos(heading + Math.Clamp(turn, -p.Stats.Homing, p.Stats.Homing));
        (p.Vx, p.Vy) = ((int)IntMath.Scale(p.Stats.Speed, sin), -(int)IntMath.Scale(p.Stats.Speed, cos));
    }

    /// <summary>Breaks every Breakable still standing within <paramref name="reach"/> Cells of <paramref name="at"/>.</summary>
    private void Break(Position at, int reach)
    {
        for (var i = 0; i < _standing.Count; i++)
        {
            if (Steering.Within(at, _standing[i].At, reach))
            {
                _broken.Add(_standing[i]);
                _standing.RemoveAt(i--);
            }
        }
    }

    // A chasm is flown over, never walled.
    private bool Walled(int x, int y) => FootingCatalog.At(layer, x, y).StopsFlight;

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

    /// <summary>
    /// Records the hit, the Payload to release where it hit, around the way it was flying, passing through <paramref name="body"/>,
    /// and the Blast there, which spares that body.
    /// </summary>
    private void Hit(World world, ImpactKind kind, in Projectile p, Position at, Entity? body = null)
    {
        _impacts.Add(new(kind, p.Spell, at.CellX, at.CellY, kind is ImpactKind.Enemy or ImpactKind.Dummy ? p.Stats.Damage : 0, p.Payload is { Count: > 0 }));
        var heading = IntMath.Angle(p.Vx, p.Vy);
        foreach (var released in p.Payload ?? [])
        {
            _released.Add((at, heading + released.Offset, released, body, null));
        }

        if (p.Stats.Blast > 0)
        {
            Explode(world, p.Spell, p.Stats, at, body);
        }
    }

    private void Trail(ref Projectile p, int x, int y)
    {
        // Nothing is laid in a chasm flown over: it would fill it and let walkers in.
        if (!layer.TryGetCell(x, y, out var cell) || FootingCatalog.Of(cell).Impassable)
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

    /// <summary>A body a Projectile can hit: a Training Dummy or an enemy past its spawn Telegraph, where it stands, how near it must be passed, and how hard it is knocked.</summary>
    private readonly record struct Target(Entity Entity, Position At, int Reach, int Knock, bool IsDummy);
}
