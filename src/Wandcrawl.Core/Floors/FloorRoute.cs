using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// A way across a Floor, as straight runs between waypoints: from the middle of one Room along the
/// clear lanes to a Door, down its Passage and on to the middle of the next Room, Room after Room by the
/// fewest Doors. <see cref="Next"/> gives the Tick Input that walks the Wizard along it, for the bench,
/// the tools and tests.
/// </summary>
public sealed class FloorRoute
{
    // Cells from a waypoint at which the walk turns to the next.
    private const int Near = 2;

    private readonly List<(int X, int Y)> _points;
    private int _next;

    public FloorRoute(IEnumerable<(int X, int Y)> points) => _points = [.. points];

    public IReadOnlyList<(int X, int Y)> Points => _points;

    /// <summary>Whether the walk has reached its last waypoint.</summary>
    public bool Done => _next >= _points.Count;

    /// <summary>The route from the middle of Room <paramref name="from"/> to the middle of Room <paramref name="to"/>, and on down the stairs when it is the exit.</summary>
    public static FloorRoute Between(FloorPlan plan, int from, int to)
    {
        var came = Enumerable.Repeat(-1, plan.Rooms.Count).ToArray();
        var queue = new Queue<int>([from]);
        came[from] = int.MaxValue;
        while (queue.TryDequeue(out var at) && at != to)
        {
            foreach (var door in plan.Rooms[at].Doors)
            {
                var next = plan.Beyond(door);
                if (came[next] < 0)
                {
                    came[next] = door;
                    queue.Enqueue(next);
                }
            }
        }

        var doors = new List<int>();
        for (var at = to; at != from; at = plan.Doors[came[at]].Room)
        {
            doors.Add(came[at]);
        }

        doors.Reverse();
        var points = new List<(int X, int Y)> { plan.ShapeOf(from).Center };
        foreach (var door in doors)
        {
            var there = plan.Facing(door);
            var (_, turn, mouth) = plan.ShapeOf(plan.Doors[door].Room).Way(plan.Doors[door]);
            var (middle, turnThere, mouthThere) = plan.ShapeOf(plan.Doors[there].Room).Way(plan.Doors[there]);
            points.AddRange([turn, mouth, mouthThere, turnThere, middle]);
        }

        if (to == plan.Exit)
        {
            points.Add(plan.ShapeOf(to).Landing.Center);
        }

        return new FloorRoute(points);
    }

    /// <summary>The Tick Input that walks the Wizard at <paramref name="at"/> toward the next waypoint, passing those it has reached.</summary>
    public TickInput Next(Position at)
    {
        while (!Done && Math.Abs(_points[_next].X - at.CellX) <= Near && Math.Abs(_points[_next].Y - at.CellY) <= Near)
        {
            _next++;
        }

        if (Done)
        {
            return default;
        }

        var (x, y) = _points[_next];
        return TickInput.Idle with { MoveX = Toward(x - at.CellX), MoveY = Toward(y - at.CellY) };
    }

    private static sbyte Toward(int cells) => (sbyte)Math.Clamp(cells * 16, -TickInput.MoveMax, TickInput.MoveMax);
}
