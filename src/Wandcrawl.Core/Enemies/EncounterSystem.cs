using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Encounters of a Floor. <see cref="Begin"/> rolls the enemies of every Room but the start and
/// exit Rooms and guards those Rooms. Once the Wizard is inside one and its Doors have locked, its
/// enemies spawn at open Cells of the Room reachable from its middle, away from the Wizard and the
/// Doors, each behind a spawn Telegraph; when the last is slain the Room is cleared, gives the Wizard
/// back <see cref="ClearHeal"/> Health, and stays cleared. Simulation state, covered by the State Hash.
/// </summary>
public sealed class EncounterSystem(Entity wizard, MaterialLayer layer, Rng rng) : ISystem, IStateHashed
{
    /// <summary>Ticks an enemy's spawn Telegraph shows before it moves.</summary>
    public const int SpawnTicks = 60;

    /// <summary>Cells from the Wizard an enemy spawns at least, when the Room is large enough.</summary>
    public const int Clearance = 80;

    /// <summary>Health the Wizard gets back for clearing a Room.</summary>
    public const int ClearHeal = 1;

    private const int MostEnemies = 8;

    // Spawn points are looked for on a grid this many Cells apart, this far from the Doors and each other.
    private const int Grid = 4;
    private const int DoorClearance = 40;
    private const int Apart = 20;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy>();

    private readonly List<int> _alive = [];
    private Cell[] _cells = [];
    private Floor _floor = null!;
    private EnemyKindId[][] _rosters = [];
    private bool[] _spawned = [];

    /// <summary>The Room whose enemies began to spawn on the last tick, or -1.</summary>
    public int Spawned { get; private set; } = -1;

    /// <summary>The Room cleared on the last tick, or -1.</summary>
    public int Cleared { get; private set; } = -1;

    /// <summary>The enemies Room <paramref name="room"/> holds when its fight begins; none for a Room without one.</summary>
    public IReadOnlyList<EnemyKindId> Roster(int room) => _rosters[room];

    /// <summary>Whether the enemies of Room <paramref name="room"/> have spawned.</summary>
    public bool HasSpawned(int room) => _spawned[room];

    /// <summary>Rolls the enemies of every Room of <paramref name="floor"/> but its start and exit, and guards those Rooms.</summary>
    public void Begin(Floor floor, Content content)
    {
        _floor = floor;
        var plan = floor.Plan;
        _rosters = new EnemyKindId[plan.Rooms.Count][];
        _spawned = new bool[plan.Rooms.Count];
        for (var room = 0; room < plan.Rooms.Count; room++)
        {
            _rosters[room] = room == plan.Start || room == plan.Exit ? [] : Roll(content, plan.Rooms[room].Inside, floor.Depth);
            if (_rosters[room].Length > 0)
            {
                floor.Guard(room);
            }
        }
    }

    public void Update(Run run)
    {
        var world = run.World;
        (Spawned, Cleared) = (-1, -1);
        var room = _floor.Current;
        if (room >= 0 && _floor.IsGuarded(room) && !_spawned[room] && _floor.Plan.Rooms[room].Doors.Any(d => _floor.DoorAt(d) == DoorState.Locked))
        {
            Spawn(world, run.Content, room);
            (_spawned[room], Spawned) = (true, room);
        }

        _alive.Clear();
        _alive.AddRange(Enumerable.Repeat(0, _spawned.Length));
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (enemies[i].Room >= 0 && enemies[i].Room < _alive.Count)
                {
                    _alive[enemies[i].Room]++;
                }
            }
        }

        for (var r = 0; r < _spawned.Length; r++)
        {
            if (_spawned[r] && _alive[r] == 0 && _floor.IsGuarded(r))
            {
                _floor.Clear(r);
                Cleared = r;
                ref var health = ref world.Get<Health>(wizard);
                if (!health.Dead)
                {
                    health.Points = Math.Min(health.Max, health.Points + ClearHeal);
                }
            }
        }
    }

    public void AddTo(StateHasher hasher)
    {
        for (var room = 0; room < _rosters.Length; room++)
        {
            hasher.Add(_spawned[room] ? 1 : 0);
            hasher.Add(_rosters[room].Length);
            foreach (var kind in _rosters[room])
            {
                hasher.Add(kind.Index);
            }
        }
    }

    /// <summary>
    /// The enemies of a Room of <paramref name="inside"/> on Floor <paramref name="depth"/>: three, one more
    /// for every 50 000 Cells of floor and every Floor down, at most <see cref="MostEnemies"/>, each kind
    /// picked by its weight until it has its most per Room.
    /// </summary>
    private EnemyKindId[] Roll(Content content, Box inside, int depth)
    {
        var kinds = content.Enemies;
        var count = Math.Min(MostEnemies, 3 + (inside.Width * inside.Height / 50_000) + depth - 1);
        var roster = new List<EnemyKindId>();
        for (var n = 0; n < count; n++)
        {
            var open = kinds.Handles.Where(h => !kinds.IsExcluded(h) && roster.Count(k => k == h) < kinds[h].MostPerRoom).ToArray();
            var total = open.Sum(h => kinds[h].Weight);
            if (total <= 0)
            {
                break;
            }

            var roll = rng.NextInt(total);
            foreach (var h in open)
            {
                roll -= kinds[h].Weight;
                if (roll < 0)
                {
                    roster.Add(h);
                    break;
                }
            }
        }

        return [.. roster];
    }

    private void Spawn(World world, Content content, int room)
    {
        var shape = _floor.Plan.ShapeOf(room);
        var wizardAt = world.Get<Position>(wizard);
        var taken = new List<(int X, int Y)>();
        var open = Reachable(shape, _rosters[room].Max(id => content.Enemies[id].Radius));
        var far = open.Where(p => !Near(p, (wizardAt.CellX, wizardAt.CellY), Clearance)).ToList();
        var pool = far.Count > 0 ? far : open;
        foreach (var id in _rosters[room])
        {
            var kind = content.Enemies[id];
            var (x, y) = shape.Center;
            for (var attempt = 0; attempt < 16 && pool.Count > 0; attempt++)
            {
                (x, y) = pool[rng.NextInt(pool.Count)];
                if (!taken.Exists(t => Near(t, (x, y), Apart)))
                {
                    break;
                }
            }

            (x, y) = Body.NearestFit(layer, x, y, kind.Radius, reach: Grid);
            taken.Add((x, y));
            var health = kind.Health * (100 + (25 * (_floor.Depth - 1))) / 100;
            world.Create(Position.FromCells(x, y), new Health(health, health), new Enemy(id, room) { Phase = Enemy.Spawning, Timer = SpawnTicks });
        }
    }

    /// <summary>
    /// Every open, dry Cell of the grid over the Room where a body of <paramref name="radius"/> fits and
    /// that a walker can reach from the middle, away from the Doors, in the order a flood from the middle
    /// finds them. The Room's Cells are read once into a reused scratch buffer (never hashed), so the flood
    /// never looks a Cell up in the Material Layer.
    /// </summary>
    private List<(int X, int Y)> Reachable(RoomShape shape, int radius)
    {
        var inside = shape.Inside;
        var (width, height) = (inside.Width, inside.Height);
        if (_cells.Length < width * height)
        {
            _cells = new Cell[width * height];
        }

        layer.CopyCells(inside.Left, inside.Top, width, height, _cells);
        bool Blocked(int x, int y) => x < 0 || y < 0 || x >= width || y >= height || FootingCatalog.Of(_cells[(y * width) + x]).Impassable;

        // The middle and eight points round the rim: close enough to Body.Fits for choosing where to stand.
        var diagonal = radius * 7 / 10;
        bool Fits(int x, int y) => !Blocked(x, y) && !Blocked(x - radius, y) && !Blocked(x + radius, y) && !Blocked(x, y - radius) && !Blocked(x, y + radius)
            && !Blocked(x - diagonal, y - diagonal) && !Blocked(x + diagonal, y - diagonal) && !Blocked(x - diagonal, y + diagonal) && !Blocked(x + diagonal, y + diagonal);
        bool Open(int x, int y)
        {
            var cell = _cells[(y * width) + x];
            return cell.Material != MaterialId.Fire && FootingCatalog.Of(cell).SpeedPercent == 100;
        }

        var (columns, rows) = ((width + Grid - 1) / Grid, (height + Grid - 1) / Grid);
        var seen = new bool[columns * rows];
        var queue = new Queue<(int C, int R)>();
        var found = new List<(int X, int Y)>();
        var mouths = shape.Doors.Select(d => shape.Way(d).Mouth).ToArray();
        var (cx, cy) = ((shape.Center.X - inside.Left) / Grid, (shape.Center.Y - inside.Top) / Grid);
        seen[(cy * columns) + cx] = true;
        queue.Enqueue((cx, cy));
        while (queue.TryDequeue(out var node))
        {
            var (x, y) = (inside.Left + (node.C * Grid), inside.Top + (node.R * Grid));
            if (Open(node.C * Grid, node.R * Grid) && !Array.Exists(mouths, m => Near(m, (x, y), DoorClearance)))
            {
                found.Add((x, y));
            }

            foreach (var (dc, dr) in (ReadOnlySpan<(int, int)>)[(1, 0), (-1, 0), (0, 1), (0, -1)])
            {
                var (c, r) = (node.C + dc, node.R + dr);
                if (c >= 0 && r >= 0 && c < columns && r < rows && !seen[(r * columns) + c])
                {
                    seen[(r * columns) + c] = true;
                    if (Fits(c * Grid, r * Grid))
                    {
                        queue.Enqueue((c, r));
                    }
                }
            }
        }

        return found;
    }

    private static bool Near((int X, int Y) a, (int X, int Y) b, int cells) =>
        (((long)(a.X - b.X) * (a.X - b.X)) + ((long)(a.Y - b.Y) * (a.Y - b.Y))) < (long)cells * cells;
}
