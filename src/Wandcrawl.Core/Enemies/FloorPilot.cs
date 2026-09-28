using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// Plays a Floor for the bench, the tools and tests: walks the <see cref="FloorRoute"/> from the start
/// Room to the exit stairs, Floor after Floor (or to one Room of the first Floor), and in a Room whose
/// Doors are locked it fights. It aims
/// at the nearest enemy past its spawn Telegraph (and, given its Enemy Kinds, within reach of its Spells) and casts, and holds the clear middle of the Room:
/// stepping out from under a Lob about to land, and off the ring of cracks where a buried enemy is about to burst up, stepping aside from the nearest Shot coming at it
/// (blinking away from one about to hit), backing off from an enemy too close, circling otherwise; when no
/// enemy has fallen or been hurt for <see cref="StallTicks"/>, as when the last stands past a chasm its casts cannot cross,
/// it comes at the target from one side after another, by way of the middle, and back to the middle once the Room opens. A careful
/// player's stand-in, so a run with a capable Wand shows the game can be won. It does not seek Spells
/// on Pedestals, so with the lone starting Spark Bolt it cannot clear Floor 1.
/// </summary>
public sealed class FloorPilot
{
    // Half the side of the square in the middle of a Room it fights in, inside the clear middle.
    private const int Hold = 28;

    // Cells within which an enemy is too close, and within which a Shot is dodged.
    private const int TooClose = 72;
    private const int Dodge = 48;

    private const int CircleTicks = 150;

    /// <summary>
    /// Ticks of a fight with no enemy slain or hurt after which it leaves the middle and comes at the target. A long fight
    /// that is going well, as against a Boss, is never a stall.
    /// </summary>
    public const int StallTicks = 600;

    // Ticks without moving after which a stalled approach gives up for the next.
    private const int StuckTicks = 20;

    // Where a stalled fight comes at the target from, in Cells from it, in turn.
    private static readonly (int X, int Y)[] Approaches = [(0, 0), (64, 0), (-64, 0), (0, 64), (0, -64)];

    // Cells within which a Shot about to hit is blinked away from, and round a Lob's landing that it keeps out of.
    private const int Blink = 10;
    private const int LobMargin = 8;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Position>();
    private static readonly QueryDescription Bodies = new QueryDescription().WithAll<Enemy, Health>();
    private static readonly QueryDescription Shots = new QueryDescription().WithAll<Shot, Position>();
    private static readonly QueryDescription Lobs = new QueryDescription().WithAll<Lob>();

    private readonly int? _to;
    private readonly Registry<EnemyKindId, EnemyKind>? _kinds;
    private FloorRoute? _route;
    private int _depth;
    private long _ticks;

    // The enemies at the last tick of a fight and their Health all told, and the ticks since one fell or was hurt.
    private int _left;
    private int _health;
    private int _stall;

    // A stalled fight's approach, whether it heads back to the middle first, the ticks it has not moved and where it stood,
    // and whether it has left the lanes, so walks back to the middle before its route goes on.
    private int _approach;
    private bool _toMiddle;
    private int _still;
    private Position _last;
    private bool _strayed;

    /// <param name="to">The Room of the first Floor to walk to, in place of the exit.</param>
    /// <param name="kinds">The Enemy Kinds, to pass over an enemy out of reach (buried, vanished or fallen); without them it aims at any.</param>
    public FloorPilot(int? to = null, Registry<EnemyKindId, EnemyKind>? kinds = null) => (_to, _kinds) = (to, kinds);

    /// <summary>Whether it has reached the end of its route.</summary>
    public bool Done => _route?.Done == true;

    /// <summary>The Tick Input for the Wizard standing at <paramref name="wizard"/> on <paramref name="floor"/>, among the Entities of <paramref name="world"/>.</summary>
    public TickInput Next(Floor floor, World world, Position wizard)
    {
        _ticks++;
        if (_route is null || floor.Depth != _depth)
        {
            (_route, _depth) = (FloorRoute.Between(floor.Plan, floor.Plan.Start, _to ?? floor.Plan.Exit), floor.Depth);
        }

        var room = floor.Current;
        var locked = room >= 0 && floor.Plan.Rooms[room].Doors.Any(d => floor.DoorAt(d) == DoorState.Locked);
        if (!locked)
        {
            if (_strayed && room >= 0 && !Near(wizard, floor.Plan.ShapeOf(room).Center))
            {
                return Toward(wizard, floor.Plan.ShapeOf(room).Center);
            }

            _strayed = false;
            return _route.Next(wizard);
        }

        var target = Nearest(world, wizard);
        var left = world.CountEntities(Enemies);
        var health = 0;
        world.Query(Bodies, (ref Health h) => health += h.Points);
        (_stall, _left, _health) = (left != _left || health < _health ? 0 : _stall + 1, left, health);
        var center = floor.Plan.ShapeOf(room).Center;
        var (ox, oy) = (wizard.CellX - center.X, wizard.CellY - center.Y);
        TickInput walk;
        if (_stall > StallTicks && target is { } hiding)
        {
            walk = Approach(wizard, hiding, center);
        }
        else if (Math.Abs(ox) > Hold || Math.Abs(oy) > Hold)
        {
            walk = _route.Next(wizard);
        }
        else
        {
            var (mx, my, blink) = Evade(world, wizard, target);
            walk = TickInput.Idle with { MoveX = Clamp(mx - (ox * 2)), MoveY = Clamp(my - (oy * 2)), Actions = blink ? InputActions.Dodge : InputActions.None };
        }

        if (target is not { } t)
        {
            return walk;
        }

        // Aimed from the Wizard, the Wand's orb lies on the line to the target, so the cast flies along it.
        return walk with { Actions = walk.Actions | InputActions.Cast, Aim = (short)IntMath.Angle(t.X - wizard.X, t.Y - wizard.Y) };
    }

    /// <summary>
    /// Comes at the target standing at <paramref name="target"/> from the side of the approach in turn, back through the middle
    /// at <paramref name="center"/> between approaches, taking the next when it stops moving or has tried a while.
    /// </summary>
    private TickInput Approach(Position wizard, Position target, (int X, int Y) center)
    {
        _strayed = true;
        (_still, _last) = (wizard == _last ? _still + 1 : 0, wizard);
        if (_toMiddle)
        {
            _toMiddle = !Near(wizard, center);
            return Toward(wizard, center);
        }

        if (_still > StuckTicks || _stall % CircleTicks == 0)
        {
            (_approach, _toMiddle, _still) = ((_approach + 1) % Approaches.Length, true, 0);
        }

        var (dx, dy) = Approaches[_approach];
        return Toward(wizard, (target.CellX + dx, target.CellY + dy));
    }

    private static bool Near(Position wizard, (int X, int Y) at) => Math.Abs(wizard.CellX - at.X) <= Hold && Math.Abs(wizard.CellY - at.Y) <= Hold;

    private static TickInput Toward(Position wizard, (int X, int Y) at) =>
        TickInput.Idle with { MoveX = Clamp(2 * (at.X - wizard.CellX)), MoveY = Clamp(2 * (at.Y - wizard.CellY)) };

    /// <summary>The nearest enemy past its spawn Telegraph, if any.</summary>
    private Position? Nearest(World world, Position wizard)
    {
        Position? best = null;
        var bestDistance = long.MaxValue;
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (dx, dy) = ((long)positions[i].X - wizard.X, (long)positions[i].Y - wizard.Y);
                if (enemies[i].Active && _kinds?[enemies[i].Kind].Brain.Untouchable(enemies[i]) != true && (dx * dx) + (dy * dy) < bestDistance)
                {
                    (best, bestDistance) = (positions[i], (dx * dx) + (dy * dy));
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Which way to move, in Cells, and whether to blink: out from under a Lob or off a ring of cracks, aside from the nearest Shot
    /// coming at it (blinking when it is about to hit), away from an enemy too close, else round the target.
    /// </summary>
    private (int X, int Y, bool Blink) Evade(World world, Position wizard, Position? target)
    {
        foreach (ref var chunk in world.Query(Lobs))
        {
            foreach (var lob in chunk.GetSpan<Lob>()[..chunk.Count])
            {
                var (dx, dy) = (wizard.CellX - (lob.ToX >> Position.SubCellShift), wizard.CellY - (lob.ToY >> Position.SubCellShift));
                if (Math.Abs(dx) + Math.Abs(dy) < Lob.Reach + LobMargin)
                {
                    return (dx == 0 && dy == 0 ? 64 : dx * 16, dy * 16, false);
                }
            }
        }

        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count && _kinds is not null; i++)
            {
                var brain = _kinds[enemies[i].Kind].Brain;
                var (dx, dy) = (wizard.CellX - positions[i].CellX, wizard.CellY - positions[i].CellY);
                if (brain.Buried(enemies[i]) && brain.Telegraph(enemies[i]) >= 0 && Math.Abs(dx) + Math.Abs(dy) < _kinds[enemies[i].Kind].Radius + LobMargin + Lob.Reach)
                {
                    return (dx == 0 && dy == 0 ? 64 : dx * 16, dy * 16, false);
                }
            }
        }

        // The nearest Shot coming at the Wizard whose path passes within its reach.
        var (nearest, vx, vy, sx, sy) = (int.MaxValue, 0, 0, 0, 0);
        foreach (ref var chunk in world.Query(Shots))
        {
            var shots = chunk.GetSpan<Shot>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (dx, dy) = (wizard.CellX - positions[i].CellX, wizard.CellY - positions[i].CellY);
                var along = ((long)dx * shots[i].Vx) + ((long)dy * shots[i].Vy);
                var across = ((long)dx * shots[i].Vy) - ((long)dy * shots[i].Vx);
                var distance = Math.Abs(dx) + Math.Abs(dy);
                if (along > 0 && Math.Abs(across) <= (long)(Shot.Reach + 2) * Steering.Length(shots[i].Vx, shots[i].Vy) && distance < Math.Min(Dodge, nearest))
                {
                    (nearest, vx, vy, sx, sy) = (distance, shots[i].Vx, shots[i].Vy, dx, dy);
                }
            }
        }

        if (nearest < Dodge)
        {
            // Across its path, on the side the Wizard already leans to.
            var side = ((long)sx * vy) - ((long)sy * vx) > 0 ? 1 : -1;
            return (Math.Sign(-vy) * side * 64, Math.Sign(vx) * side * 64, nearest < Blink);
        }

        if (target is not { } t)
        {
            return (0, 0, false);
        }

        var (ax, ay) = (wizard.CellX - t.CellX, wizard.CellY - t.CellY);
        if (Math.Abs(ax) + Math.Abs(ay) < TooClose)
        {
            return (ax * 4, ay * 4, false);
        }

        var turn = _ticks / CircleTicks % 2 == 0 ? 1 : -1;
        return (-ay * turn, ax * turn, false);
    }

    private static sbyte Clamp(int move) => (sbyte)Math.Clamp(move, -TickInput.MoveMax, TickInput.MoveMax);
}
