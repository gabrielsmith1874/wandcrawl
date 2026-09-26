using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// Plays a Floor for the bench, the tools and tests: walks the <see cref="FloorRoute"/> from the start
/// Room to the exit stairs, Floor after Floor (or to one Room of the first Floor), and in a Room whose
/// Doors are locked it fights. It aims
/// at the nearest enemy past its spawn Telegraph and casts, and holds the clear middle of the Room:
/// backing off from an enemy too close, stepping aside from a Shot coming at it, circling otherwise.
/// A careful player's stand-in, so a fresh run shows the game can be won.
/// </summary>
public sealed class FloorPilot
{
    // Half the side of the square in the middle of a Room it fights in, inside the clear middle.
    private const int Hold = 28;

    // Cells within which an enemy is too close, and within which a Shot is dodged.
    private const int TooClose = 72;
    private const int Dodge = 48;

    private const int CircleTicks = 150;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Position>();
    private static readonly QueryDescription Shots = new QueryDescription().WithAll<Shot, Position>();

    private readonly int? _to;
    private FloorRoute? _route;
    private int _depth;
    private long _ticks;

    /// <param name="to">The Room of the first Floor to walk to, in place of the exit.</param>
    public FloorPilot(int? to = null) => _to = to;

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
            return _route.Next(wizard);
        }

        var target = Nearest(world, wizard);
        var center = floor.Plan.ShapeOf(room).Center;
        var (ox, oy) = (wizard.CellX - center.X, wizard.CellY - center.Y);
        TickInput walk;
        if (Math.Abs(ox) > Hold || Math.Abs(oy) > Hold)
        {
            walk = _route.Next(wizard);
        }
        else
        {
            var (mx, my) = Evade(world, wizard, target);
            walk = new TickInput(Clamp(mx - (ox * 2)), Clamp(my - (oy * 2)), 0, 0, InputActions.None);
        }

        if (target is not { } t)
        {
            return walk;
        }

        var focus = WandSystem.Focus(wizard, t.X < wizard.X);
        return walk with { Actions = InputActions.Cast, Aim = (short)IntMath.Angle(t.X - focus.X, t.Y - focus.Y) };
    }

    /// <summary>The nearest enemy past its spawn Telegraph, if any.</summary>
    private static Position? Nearest(World world, Position wizard)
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
                if (enemies[i].Active && (dx * dx) + (dy * dy) < bestDistance)
                {
                    (best, bestDistance) = (positions[i], (dx * dx) + (dy * dy));
                }
            }
        }

        return best;
    }

    /// <summary>Which way to move, in Cells: aside from a Shot coming close, away from an enemy too close, else round the target.</summary>
    private (int X, int Y) Evade(World world, Position wizard, Position? target)
    {
        foreach (ref var chunk in world.Query(Shots))
        {
            var shots = chunk.GetSpan<Shot>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var (dx, dy) = (wizard.CellX - positions[i].CellX, wizard.CellY - positions[i].CellY);
                var coming = ((long)dx * shots[i].Vx) + ((long)dy * shots[i].Vy) > 0;
                if (coming && Math.Abs(dx) + Math.Abs(dy) < Dodge)
                {
                    // Across its path, on the side the Wizard already leans to.
                    var side = ((long)dx * shots[i].Vy) - ((long)dy * shots[i].Vx) > 0 ? 1 : -1;
                    return (Math.Sign(-shots[i].Vy) * side * 64, Math.Sign(shots[i].Vx) * side * 64);
                }
            }
        }

        if (target is not { } t)
        {
            return (0, 0);
        }

        var (ax, ay) = (wizard.CellX - t.CellX, wizard.CellY - t.CellY);
        if (Math.Abs(ax) + Math.Abs(ay) < TooClose)
        {
            return (ax * 4, ay * 4);
        }

        var turn = _ticks / CircleTicks % 2 == 0 ? 1 : -1;
        return (-ay * turn, ax * turn);
    }

    private static sbyte Clamp(int move) => (sbyte)Math.Clamp(move, -TickInput.MoveMax, TickInput.MoveMax);
}
