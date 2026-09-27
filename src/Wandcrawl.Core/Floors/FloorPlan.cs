using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Floors;

/// <summary>Which wall of a Room a Door stands in.</summary>
public enum Side : byte
{
    North,
    East,
    South,
    West,
}

/// <summary>
/// One Room of a Floor: where it sits in the Floor's grid, its <see cref="Bounds"/> (walls included),
/// the open floor <see cref="Inside"/> them, its kind, the seed its Room Script varies by, and its Doors.
/// </summary>
public sealed record RoomPlan(int Index, int Column, int Row, Box Bounds, Box Inside, RoomKindId Kind, ulong Seed)
{
    /// <summary>The indices of its Doors in <see cref="FloorPlan.Doors"/>, in the order they were laid.</summary>
    public List<int> Doors { get; } = [];
}

/// <summary>
/// A Door: the gap through one wall of <see cref="Room"/> where <see cref="Passage"/> leads away.
/// <see cref="Opening"/> is the wall's Cells it spans, which fill with a slab while it is shut.
/// </summary>
public readonly record struct DoorPlan(int Room, int Passage, Side Side, Box Opening)
{
    public (int X, int Y) Center => Opening.Center;
}

/// <summary>
/// A Passage: the straight corridor from a Door of Room <see cref="From"/> to a Door of Room
/// <see cref="To"/>, whose floor is <see cref="Floor"/>, walled along both sides. <see cref="Across"/>
/// when it runs east from <see cref="From"/>, else south.
/// </summary>
public readonly record struct PassagePlan(int From, int To, int FromDoor, int ToDoor, Box Floor, bool Across);

/// <summary>
/// The layout of one Floor, a pure function of its Rng and the Room kinds of its Floor in a <see cref="Content"/>:
/// Rooms grown one by one into free neighboring bays of a grid from a random start bay (so every Room
/// is reachable from the start), a few extra links between neighbors to make loops, and each link a
/// straight Passage between two Doors. No two Rooms of a Floor are of one kind. A Room of a kind with a
/// size of its own, such as a Room Map, is built to it in the middle of its bay. The exit Room is the one
/// most Doors away from the start; on a Floor whose Boss names an arena, it is that arena, as large as
/// fits the view, in the middle of its bay. One other Room, neither start nor exit, is the Shop.
/// </summary>
public sealed class FloorPlan
{
    public const int Columns = 5;
    public const int Rows = 4;
    public const int BayWidth = 512;
    public const int BayHeight = 384;

    /// <summary>Rooms of a Floor, about a dozen.</summary>
    public const int RoomCount = 12;

    /// <summary>Width of every Door and Passage: three Wizards abreast.</summary>
    public const int DoorWidth = 3 * Wizard.Width;

    public const int DoorHalf = DoorWidth / 2;

    /// <summary>Thickness of a Room's walls, and of a Passage's.</summary>
    public const int Wall = 10;

    /// <summary>The north wall is thick enough to show its face.</summary>
    public const int NorthWall = 28;

    /// <summary>Height of every Room's floor.</summary>
    public const byte FloorHeight = 64;

    private const int LoopPercent = 15;

    // Half sides of a Room's bounds, and how far its Inside always reaches past the middle of its bay, so Doors of neighbors line up.
    private const int MinHalfWidth = 100;
    private const int MaxHalfWidth = 226;
    private const int MinHalfHeight = 80;
    private const int MaxHalfHeight = 162;
    private const int Reach = DoorHalf + 16;
    private const int Pad = 12;

    // An arena's bounds fit the 480x270 view, so the whole fight shows without the camera moving.
    private const int ArenaHalfWidth = MaxHalfWidth;
    private const int ArenaHalfHeight = (Framebuffer.WorldHeight - 1) / 2;

    // How far a Door keeps from the corners of the Inside it opens from.
    private const int DoorCorner = DoorHalf + 8;

    private readonly List<RoomPlan> _rooms = [];
    private readonly List<DoorPlan> _doors = [];
    private readonly List<PassagePlan> _passages = [];
    private readonly List<RoomShape> _shapes = [];

    // The Room in each bay, row by row; -1 where none is.
    private readonly int[] _grid = [.. Enumerable.Repeat(-1, Columns * Rows)];

    private FloorPlan(ulong seed, int left)
    {
        Seed = seed;
        Area = new Box(left, 0, left + (Columns * BayWidth) - 1, (Rows * BayHeight) - 1);
    }

    /// <summary>The seed the Floor was laid out from, which its Material Layer is seeded with.</summary>
    public ulong Seed { get; }

    public IReadOnlyList<RoomPlan> Rooms => _rooms;

    public IReadOnlyList<DoorPlan> Doors => _doors;

    public IReadOnlyList<PassagePlan> Passages => _passages;

    public int Start { get; private set; }

    public int Exit { get; private set; }

    /// <summary>The Room built as the Shop.</summary>
    public int Shop { get; private set; }

    /// <summary>Every Cell of the Floor lies in this box.</summary>
    public Box Area { get; }

    /// <summary>
    /// Lays out Floor <paramref name="depth"/> of a run from <paramref name="seed"/>, its west edge at world
    /// column <paramref name="left"/>, its Rooms of the kinds in <paramref name="content"/>.
    /// </summary>
    public static FloorPlan Generate(ulong seed, Content content, int depth, int left = 0)
    {
        var rng = new Rng(seed);
        var plan = new FloorPlan(seed, left);
        var links = plan.Grow(rng);
        plan.Start = 0;
        plan.Exit = plan.Farthest(links);
        plan.PickKinds(rng, content, depth);
        plan.PickShop(content);
        plan.FitKinds(content);
        if (content.BossOf(depth) is { } boss && content.Enemies[boss].Arena is { } arena)
        {
            plan.BuildArena(plan.Exit, content.RoomKinds.HandleOf(arena));
        }

        foreach (var (a, b) in links)
        {
            plan.Link(rng, a, b);
        }

        foreach (var room in plan._rooms)
        {
            plan._shapes.Add(new RoomShape(room.Index, room.Bounds, room.Inside, [.. room.Doors.Select(d => plan._doors[d])], room.Seed, room.Index == plan.Exit));
        }

        return plan;
    }

    /// <summary>The Room whose bounds hold world Cell (x, y), or -1 between them.</summary>
    public int RoomAt(int x, int y)
    {
        if (!Area.Contains(x, y))
        {
            return -1;
        }

        var index = _grid[(((y - Area.Top) / BayHeight) * Columns) + ((x - Area.Left) / BayWidth)];
        return index >= 0 && _rooms[index].Bounds.Contains(x, y) ? index : -1;
    }

    /// <summary>The Room across Door <paramref name="door"/>'s Passage.</summary>
    public int Beyond(int door)
    {
        var passage = _passages[_doors[door].Passage];
        return passage.FromDoor == door ? passage.To : passage.From;
    }

    /// <summary>The Door at the far end of Door <paramref name="door"/>'s Passage.</summary>
    public int Facing(int door)
    {
        var passage = _passages[_doors[door].Passage];
        return passage.FromDoor == door ? passage.ToDoor : passage.FromDoor;
    }

    /// <summary>The Room Scripts and Passages of the Floor stamped over solid rock: its Material Layer's source.</summary>
    public StructureLayout Build(Content content)
    {
        var scripts = new List<StructureScript>();
        for (var i = 0; i < _passages.Count; i++)
        {
            scripts.Add(new PassageScript(_passages[i], Seed + (ulong)i));
        }

        foreach (var room in _rooms)
        {
            scripts.Add(content.RoomKinds[room.Kind].Build(ShapeOf(room.Index)));
        }

        return new StructureLayout(new RockChunks(), scripts);
    }

    /// <summary>What the Room Script of Room <paramref name="room"/> builds from.</summary>
    public RoomShape ShapeOf(int room) => _shapes[room];

    private List<(int A, int B)> Grow(Rng rng)
    {
        var links = new List<(int A, int B)>();
        Place(rng, rng.NextInt(Columns), rng.NextInt(Rows));
        while (_rooms.Count < RoomCount)
        {
            var from = _rooms[rng.NextInt(_rooms.Count)];
            var (column, row) = Step(from.Column, from.Row, (Side)rng.NextInt(4));
            if (column is >= 0 and < Columns && row is >= 0 and < Rows && _grid[(row * Columns) + column] < 0)
            {
                links.Add((from.Index, Place(rng, column, row).Index));
            }
        }

        foreach (var room in _rooms)
        {
            foreach (var side in (Side[])[Side.East, Side.South])
            {
                var (column, row) = Step(room.Column, room.Row, side);
                var other = column < Columns && row < Rows ? _grid[(row * Columns) + column] : -1;
                if (other >= 0 && !links.Contains((room.Index, other)) && !links.Contains((other, room.Index)) && rng.NextInt(100) < LoopPercent)
                {
                    links.Add((room.Index, other));
                }
            }
        }

        return links;
    }

    private static (int Column, int Row) Step(int column, int row, Side side) => side switch
    {
        Side.North => (column, row - 1),
        Side.East => (column + 1, row),
        Side.South => (column, row + 1),
        _ => (column - 1, row),
    };

    private RoomPlan Place(Rng rng, int column, int row)
    {
        var (bx, by) = (Area.Left + (column * BayWidth) + (BayWidth / 2), Area.Top + (row * BayHeight) + (BayHeight / 2));
        var hw = rng.NextInt(MinHalfWidth, MaxHalfWidth + 1);
        var hh = rng.NextInt(MinHalfHeight, MaxHalfHeight + 1);
        var sway = Math.Min((BayWidth / 2) - hw - Pad, hw - Wall - Reach);
        var cx = bx + rng.NextInt(-sway, sway + 1);
        var up = Math.Min((BayHeight / 2) - hh - Pad, hh - NorthWall - Reach);
        var down = Math.Min((BayHeight / 2) - hh - Pad, hh - Wall - Reach);
        var cy = by + rng.NextInt(-down, up + 1);
        var bounds = new Box(cx - hw, cy - hh, cx + hw, cy + hh);
        var inside = new Box(bounds.Left + Wall, bounds.Top + NorthWall, bounds.Right - Wall, bounds.Bottom - Wall);
        var room = new RoomPlan(_rooms.Count, column, row, bounds, inside, default, rng.NextUInt64());
        _grid[(row * Columns) + column] = room.Index;
        _rooms.Add(room);
        return room;
    }

    /// <summary>The Room most links from the start, the first of those on a tie.</summary>
    private int Farthest(List<(int A, int B)> links)
    {
        var steps = Enumerable.Repeat(-1, _rooms.Count).ToArray();
        var queue = new Queue<int>([Start]);
        steps[Start] = 0;
        while (queue.TryDequeue(out var at))
        {
            foreach (var (a, b) in links)
            {
                var next = a == at ? b : b == at ? a : -1;
                if (next >= 0 && steps[next] < 0)
                {
                    steps[next] = steps[at] + 1;
                    queue.Enqueue(next);
                }
            }
        }

        return Array.IndexOf(steps, steps.Max());
    }

    /// <summary>
    /// Makes Room <paramref name="room"/> an arena of <paramref name="kind"/>, as large as fits the view in the
    /// middle of its bay, before its Doors are laid. No Rng is drawn, so the other Rooms come out as they would.
    /// </summary>
    private void BuildArena(int room, RoomKindId kind) =>
        _rooms[room] = Centered(_rooms[room], (2 * ArenaHalfWidth) + 1, (2 * ArenaHalfHeight) + 1) with { Kind = kind };

    /// <summary>
    /// Makes a Room other than the start and the exit the Shop, picked from a stream of its own, so the
    /// other Rooms come out as they would.
    /// </summary>
    private void PickShop(Content content)
    {
        var rooms = _rooms.Where(r => r.Index != Start && r.Index != Exit).ToList();
        var room = rooms[Rng.Stream(Seed, "floor.shop").NextInt(rooms.Count)].Index;
        (Shop, _rooms[room]) = (room, _rooms[room] with { Kind = content.RoomKinds.HandleOf(NamespacedId.Of(RoomKind.Shop)) });
    }

    /// <summary>Builds each Room whose kind has a size of its own to that size, in the middle of its bay. No Rng is drawn.</summary>
    private void FitKinds(Content content)
    {
        for (var i = 0; i < _rooms.Count; i++)
        {
            if (content.RoomKinds[_rooms[i].Kind].Inside is var (width, height))
            {
                _rooms[i] = Centered(_rooms[i], width + (2 * Wall), height + NorthWall + Wall);
            }
        }
    }

    /// <summary>Room <paramref name="plan"/> resized to bounds of <paramref name="width"/> by <paramref name="height"/> Cells, walls included, in the middle of its bay.</summary>
    private RoomPlan Centered(RoomPlan plan, int width, int height)
    {
        var (cx, cy) = (Area.Left + (plan.Column * BayWidth) + (BayWidth / 2), Area.Top + (plan.Row * BayHeight) + (BayHeight / 2));
        var bounds = new Box(cx - (width / 2), cy - (height / 2), cx - (width / 2) + width - 1, cy - (height / 2) + height - 1);
        var inside = new Box(bounds.Left + Wall, bounds.Top + NorthWall, bounds.Right - Wall, bounds.Bottom - Wall);

        // Within the bay's padding, and reaching past its middle on every side, so the Doors of neighbors line up.
        if (width > BayWidth - (2 * Pad) || height > BayHeight - (2 * Pad) || !inside.Contains(cx - Reach, cy - Reach) || !inside.Contains(cx + Reach, cy + Reach))
        {
            throw new InvalidOperationException($"A Room of {width} by {height} Cells does not fit a bay of the Floor.");
        }

        return plan with { Bounds = bounds, Inside = inside };
    }

    /// <summary>
    /// Gives every Room a kind no other Room of the Floor has: the start and exit first, from the quiet kinds,
    /// so the Rooms before them cannot use the quiet kinds up; the exit's even when an arena replaces it.
    /// </summary>
    private void PickKinds(Rng rng, Content content, int depth)
    {
        var left = content.RoomKinds.Handles.Where(h => !content.RoomKinds.IsExcluded(h) && content.RoomKinds[h].Floor == depth).ToList();
        if (left.Count < _rooms.Count || left.Count(h => content.RoomKinds[h].Quiet) < 2)
        {
            throw new InvalidOperationException($"Floor {depth} needs at least {_rooms.Count} Room kinds, two of them quiet, as no two of its Rooms share one.");
        }

        RoomKindId Take(bool quiet)
        {
            var pool = left.Where(h => !quiet || content.RoomKinds[h].Quiet).ToList();
            var kind = pool[rng.NextInt(pool.Count)];
            left.Remove(kind);
            return kind;
        }

        _rooms[Start] = _rooms[Start] with { Kind = Take(quiet: true) };
        _rooms[Exit] = _rooms[Exit] with { Kind = Take(quiet: true) };
        for (var i = 0; i < _rooms.Count; i++)
        {
            if (i != Start && i != Exit)
            {
                _rooms[i] = _rooms[i] with { Kind = Take(quiet: false) };
            }
        }
    }

    /// <summary>Joins Room <paramref name="a"/> to its neighbor <paramref name="b"/> by a Passage between two Doors, lined up across the gap.</summary>
    private void Link(Rng rng, int a, int b)
    {
        var (from, to) = _rooms[a].Column < _rooms[b].Column || _rooms[a].Row < _rooms[b].Row ? (_rooms[a], _rooms[b]) : (_rooms[b], _rooms[a]);
        var across = from.Row == to.Row;
        var index = _passages.Count;
        Box floor, fromOpening, toOpening;
        if (across)
        {
            var low = Math.Max(from.Inside.Top, to.Inside.Top) + DoorCorner;
            var high = Math.Min(from.Inside.Bottom, to.Inside.Bottom) - DoorCorner;
            var y = rng.NextInt(low, high + 1);
            var (top, bottom) = (y - DoorHalf, y + DoorHalf - 1);
            fromOpening = new Box(from.Inside.Right + 1, top, from.Bounds.Right, bottom);
            toOpening = new Box(to.Bounds.Left, top, to.Inside.Left - 1, bottom);
            floor = new Box(from.Bounds.Right + 1, top, to.Bounds.Left - 1, bottom);
        }
        else
        {
            var low = Math.Max(from.Inside.Left, to.Inside.Left) + DoorCorner;
            var high = Math.Min(from.Inside.Right, to.Inside.Right) - DoorCorner;
            var x = rng.NextInt(low, high + 1);
            var (left, right) = (x - DoorHalf, x + DoorHalf - 1);
            fromOpening = new Box(left, from.Inside.Bottom + 1, right, from.Bounds.Bottom);
            toOpening = new Box(left, to.Bounds.Top, right, to.Inside.Top - 1);
            floor = new Box(left, from.Bounds.Bottom + 1, right, to.Bounds.Top - 1);
        }

        var fromDoor = AddDoor(new DoorPlan(from.Index, index, across ? Side.East : Side.South, fromOpening));
        var toDoor = AddDoor(new DoorPlan(to.Index, index, across ? Side.West : Side.North, toOpening));
        _passages.Add(new PassagePlan(from.Index, to.Index, fromDoor, toDoor, floor, across));
    }

    private int AddDoor(DoorPlan door)
    {
        _doors.Add(door);
        _rooms[door.Room].Doors.Add(_doors.Count - 1);
        return _doors.Count - 1;
    }
}
