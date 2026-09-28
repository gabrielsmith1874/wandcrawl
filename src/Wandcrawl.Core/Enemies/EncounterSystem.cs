using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Encounters of a Floor. <see cref="Begin"/> rolls the enemies of every Room but the start, the
/// exit and the Shop and guards those Rooms; the exit Room of a Floor that has a Boss (an Enemy Kind whose
/// <see cref="EnemyKind.BossOf"/> is its depth) is guarded by the Boss alone, and is the Boss Room. Once
/// the Wizard is inside a guarded Room and its Doors have locked, its enemies spawn at open Cells of the
/// Room reachable from its middle, away from the Wizard and the Doors (a Boss as near the middle as it
/// can), each behind a spawn Telegraph, and each worth its kind's Gold.
/// Adds a Boss summons, worth no Gold, (read from <paramref name="enemies"/>) spawn the same way round it, while the Room
/// holds fewer than the Boss allows; when the Boss is slain its adds die with it, and the Room stays shut
/// <see cref="BossFallTicks"/> while it falls. When the last enemy is slain the Room is cleared, gives the Wizard back <see cref="ClearHeal"/> Health, and stays cleared.
/// With a <paramref name="calamities"/> stream, every guarded Room but the Boss Room may be struck by a
/// <see cref="Calamity"/>, rolled in <see cref="Begin"/> on that stream alone, so the Encounters rolled on
/// <paramref name="rng"/> never shift with it: it shapes the Room's enemies, spawns its further
/// waves as each is slain, and throws its Barrage at the Wizard while the fight lasts.
/// Simulation state, covered by the State Hash.
/// </summary>
public sealed class EncounterSystem(Entity wizard, MaterialLayer layer, Rng rng, EnemySystem? enemies = null, Rng? calamities = null, HealthSystem? bodies = null) : ISystem, IStateHashed
{
    /// <summary>Ticks an enemy's spawn Telegraph shows before it moves, unless its kind rises for longer.</summary>
    public const int SpawnTicks = 60;

    /// <summary>Cells from the Wizard an enemy spawns at least, when the Room is large enough.</summary>
    public const int Clearance = 80;

    /// <summary>Ticks a Boss Room stays shut after its Boss is slain, while it falls.</summary>
    public const int BossFallTicks = 90;

    /// <summary>Health the Wizard gets back for clearing a Room.</summary>
    public const int ClearHeal = 1;

    /// <summary>The most enemies an Encounter holds, the count the performance budget is set for.</summary>
    public const int MostEnemies = 8;

    // Spawn points are looked for on a grid this many Cells apart, this far from the Doors and each other.
    private const int Grid = 4;
    private const int DoorClearance = 40;
    private const int Apart = 20;

    // Adds rise within this many Cells of their summoner where the Room allows, and at least this far from the Wizard.
    private const int AddReach = 64;
    private const int AddClearance = 48;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy>();

    private readonly List<int> _alive = [];
    private readonly List<int> _bosses = [];
    private readonly List<Entity> _withering = [];
    private Cell[] _cells = [];
    private Floor _floor = null!;
    private EnemyKindId[][] _rosters = [];
    private bool[] _spawned = [];
    private bool[] _bossRoom = [];
    private CalamityId?[] _calamities = [];

    // Waves left to spawn in each Room struck by a Calamity that sends them.
    private int[] _waves = [];

    // Ticks the fight in the Room the Wizard is in has lasted, which times a Calamity's Barrage.
    private int _barrage;

    // Ticks left of each Boss Room's wait for its fallen Boss; 0 while its Boss lives or it has none.
    private int[] _falling = [];

    /// <summary>The Room whose enemies began to spawn on the last tick, or -1.</summary>
    public int Spawned { get; private set; } = -1;

    /// <summary>The Room cleared on the last tick, or -1.</summary>
    public int Cleared { get; private set; } = -1;

    /// <summary>The Room whose next wave began to spawn on the last tick, or -1.</summary>
    public int Surged { get; private set; } = -1;

    /// <summary>The Calamity that strikes Room <paramref name="room"/> as its Doors lock, or null.</summary>
    public CalamityId? StruckBy(int room) => _calamities[room];

    /// <summary>The waves still to spawn in Room <paramref name="room"/> after the one it holds.</summary>
    public int WavesLeft(int room) => _waves[room];

    /// <summary>The enemies Room <paramref name="room"/> holds when its fight begins; none for a Room without one.</summary>
    public IReadOnlyList<EnemyKindId> Roster(int room) => _rosters[room];

    /// <summary>Whether the enemies of Room <paramref name="room"/> have spawned.</summary>
    public bool HasSpawned(int room) => _spawned[room];

    /// <summary>
    /// Rolls the enemies of every Room of <paramref name="floor"/> but its start, exit and Shop, and the Calamity
    /// that strikes it, if any, gives the exit Room the Floor's Boss if it has one, and guards those Rooms.
    /// </summary>
    public void Begin(Floor floor, Content content)
    {
        _floor = floor;
        var plan = floor.Plan;
        _rosters = new EnemyKindId[plan.Rooms.Count][];
        _spawned = new bool[plan.Rooms.Count];
        _falling = new int[plan.Rooms.Count];
        _calamities = new CalamityId?[plan.Rooms.Count];
        _waves = new int[plan.Rooms.Count];
        _barrage = 0;
        EnemyKindId[] boss = content.BossOf(floor.Depth) is { } found ? [found] : [];
        for (var room = 0; room < plan.Rooms.Count; room++)
        {
            _calamities[room] = room == plan.Start || room == plan.Exit || room == plan.Shop ? null : Strike(content, floor.Depth);
            var calamity = Of(content, room);
            _waves[room] = calamity?.Waves ?? 0;
            _rosters[room] = room == plan.Start || room == plan.Shop ? [] : room == plan.Exit ? boss : Roll(content, plan.Rooms[room].Inside, floor.Depth, calamity);
            if (_rosters[room].Length > 0)
            {
                floor.Guard(room);
            }
        }

        _bossRoom = [.. _rosters.Select(roster => Array.Exists(roster, k => content.Enemies[k].IsBoss))];
    }

    public void Update(Run run)
    {
        var world = run.World;
        (Spawned, Cleared, Surged) = (-1, -1, -1);
        var room = _floor.Current;
        if (room >= 0 && _floor.IsGuarded(room) && !_spawned[room] && _floor.Plan.Rooms[room].Doors.Any(d => _floor.DoorAt(d) == DoorState.Locked))
        {
            Spawn(world, run.Content, room);
            (_spawned[room], Spawned, _barrage) = (true, room, 0);
        }

        if (room >= 0 && _spawned[room] && _floor.IsGuarded(room) && Of(run.Content, room) is { Barrage: { } barrage } struck && ++_barrage % struck.BarrageEvery == 0)
        {
            Throw(world, room, barrage);
        }

        if (enemies is not null)
        {
            foreach (var (at, from, summon) in enemies.Summons)
            {
                Summon(world, run.Content, at, from, summon);
            }

            foreach (var (enemy, from, move) in enemies.Relocations)
            {
                Relocate(world, run.Content, enemy, from, move);
            }
        }

        if (bodies is not null)
        {
            foreach (var (at, from, split) in bodies.Splits)
            {
                Summon(world, run.Content, at, from, split);
            }
        }

        Count(world, run.Content);
        Wither(world);
        for (var r = 0; r < _spawned.Length; r++)
        {
            if (_bossRoom[r] && _spawned[r] && _bosses[r] == 0 && _floor.IsGuarded(r))
            {
                _falling[r] = _falling[r] == 0 ? BossFallTicks : _falling[r] - 1;
            }

            if (_spawned[r] && _alive[r] == 0 && _floor.IsGuarded(r) && _waves[r] > 0)
            {
                _waves[r]--;
                _rosters[r] = Roll(run.Content, _floor.Plan.Rooms[r].Inside, _floor.Depth, Of(run.Content, r));
                if (_rosters[r].Length > 0)
                {
                    Spawn(world, run.Content, r);
                    Surged = r;
                    continue;
                }
            }

            if (_spawned[r] && _alive[r] == 0 && _floor.IsGuarded(r) && (!_bossRoom[r] || _falling[r] == 1))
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
            hasher.Add(_falling[room]);
            hasher.Add(_calamities[room]?.Index ?? -1);
            hasher.Add(_waves[room]);
            hasher.Add(_rosters[room].Length);
            foreach (var kind in _rosters[room])
            {
                hasher.Add(kind.Index);
            }
        }

        hasher.Add(_barrage);
    }

    /// <summary>Cuts the rise of the Boss still rising in Room <paramref name="room"/> to at most <paramref name="left"/> ticks, as when its Boss Intro is skipped.</summary>
    public void Hasten(World world, Content content, int room, int left)
    {
        if (room < 0 || room >= _bossRoom.Length || !_bossRoom[room])
        {
            return;
        }

        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            for (var i = 0; i < chunk.Count; i++)
            {
                ref var enemy = ref enemies[i];
                if (enemy.Room == room && !enemy.Active && content.Enemies[enemy.Kind].IsBoss)
                {
                    enemy.Timer = Math.Min(enemy.Timer, left);
                }
            }
        }
    }

    /// <summary>Counts the enemies of every Room, and the Bosses among them.</summary>
    private void Count(World world, Content content)
    {
        _alive.Clear();
        _alive.AddRange(Enumerable.Repeat(0, _spawned.Length));
        _bosses.Clear();
        _bosses.AddRange(Enumerable.Repeat(0, _spawned.Length));
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (enemies[i].Room >= 0 && enemies[i].Room < _alive.Count)
                {
                    _alive[enemies[i].Room]++;
                    _bosses[enemies[i].Room] += content.Enemies[enemies[i].Kind].IsBoss ? 1 : 0;
                }
            }
        }
    }

    /// <summary>Slays the enemies left in a Room whose Boss is slain: its brood dies with it, those still rising too.</summary>
    private void Wither(World world)
    {
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var room = enemies[i].Room;
                if (room >= 0 && room < _spawned.Length && _spawned[room] && _bosses[room] == 0 && _bossRoom[room])
                {
                    _withering.Add(chunk.Entities[i]);
                }
            }
        }

        foreach (var entity in _withering)
        {
            // Past its spawn Telegraph and spent, so the Health System slays it on the next tick for good.
            world.Get<Health>(entity).Points = 0;
            ref var enemy = ref world.Get<Enemy>(entity);
            (enemy.Phase, enemy.Stage) = (Math.Max(enemy.Phase, EnemyBrain.Start), Enemy.Spent);
        }

        _withering.Clear();
    }

    /// <summary>
    /// Spawns the adds of <paramref name="summon"/> round a summoner standing at <paramref name="at"/> in
    /// Room <paramref name="room"/>, behind the spawn Telegraph, as many as keep the Room's enemies other
    /// than Bosses within the most it allows.
    /// </summary>
    private void Summon(World world, Content content, Position at, int room, Summoning summon)
    {
        if (room < 0 || room >= _spawned.Length)
        {
            return;
        }

        var others = 0;
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            for (var i = 0; i < chunk.Count; i++)
            {
                others += enemies[i].Room == room && !content.Enemies[enemies[i].Kind].IsBoss ? 1 : 0;
            }
        }

        var kinds = summon.Kinds.Take(Math.Max(0, summon.Most - others)).Select(content.Enemies.HandleOf).ToList();
        if (kinds.Count == 0)
        {
            return;
        }

        var wizardAt = world.Get<Position>(wizard);
        var open = Reachable(_floor.Plan.ShapeOf(room), kinds.Max(id => content.Enemies[id].Radius));
        var close = open.Where(p => Near(p, (at.CellX, at.CellY), AddReach) && !Near(p, (wizardAt.CellX, wizardAt.CellY), AddClearance)).ToList();
        Place(world, content, room, kinds, close.Count > 0 ? close : open, rostered: false);
    }

    /// <summary>
    /// Moves <paramref name="entity"/>, an enemy of Room <paramref name="room"/>, as <paramref name="move"/> asks:
    /// to an open Cell of the Room a walker can reach from its middle, within its distances of the Wizard (all
    /// of them if none is), on sand where one is if it asks for sand, the nearest the Wizard or one at random.
    /// </summary>
    private void Relocate(World world, Content content, Entity entity, int room, Relocation move)
    {
        if (room < 0 || room >= _spawned.Length || !world.IsAlive(entity))
        {
            return;
        }

        var wizardAt = world.Get<Position>(wizard);
        var target = (wizardAt.CellX, wizardAt.CellY);
        var radius = content.Enemies[world.Get<Enemy>(entity).Kind].Radius;
        var open = Reachable(_floor.Plan.ShapeOf(room), radius);
        if (move.Sand)
        {
            var sand = open.Where(p => layer.TryGetCell(p.X, p.Y, out var cell) && EnemyBrain.Burrowable(cell.Material)).ToList();
            open = sand.Count > 0 ? sand : open;
        }

        var within = open.Where(p => Near(p, target, move.Far) && !Near(p, target, move.Near)).ToList();
        var pool = within.Count > 0 ? within : open;
        if (pool.Count == 0)
        {
            return;
        }

        var (x, y) = move.Nearest
            ? pool.MinBy(p => ((long)(p.X - target.CellX) * (p.X - target.CellX)) + ((long)(p.Y - target.CellY) * (p.Y - target.CellY)))
            : pool[rng.NextInt(pool.Count)];
        world.Get<Position>(entity) = Position.FromCells(x, y);
    }

    /// <summary>
    /// The Calamity that strikes a Room of Floor <paramref name="depth"/>, if any: each that may strike there
    /// by its odds in a thousand. One roll a Room, so the rolls of the Rooms after it never shift.
    /// </summary>
    private CalamityId? Strike(Content content, int depth)
    {
        if (calamities is null)
        {
            return null;
        }

        var roll = calamities.NextInt(1000);
        foreach (var id in content.Calamities.Handles)
        {
            var calamity = content.Calamities[id];
            if (content.Calamities.IsExcluded(id) || !calamity.Strikes(content, depth))
            {
                continue;
            }

            roll -= calamity.Odds;
            if (roll < 0)
            {
                return id;
            }
        }

        return null;
    }

    private Calamity? Of(Content content, int room) => _calamities[room] is { } id ? content.Calamities[id] : null;

    /// <summary>
    /// The enemies of a Room of <paramref name="inside"/> on Floor <paramref name="depth"/>: three, one more
    /// for every 50 000 Cells of floor and every Floor down, at most <see cref="MostEnemies"/> (all of them in
    /// a Room its <paramref name="calamity"/> crowds), each kind of that Floor (or of the one the Calamity
    /// draws from) picked by its weight until it has its most per Room; never a Boss, even one left in the random pools.
    /// </summary>
    private EnemyKindId[] Roll(Content content, Box inside, int depth, Calamity? calamity)
    {
        var kinds = content.Enemies;
        var count = calamity?.Crowd == true ? MostEnemies : Math.Min(MostEnemies, 3 + (inside.Width * inside.Height / 50_000) + depth - 1);
        var from = content.FloorBelow(depth, calamity?.Deeper ?? 0);
        var roster = new List<EnemyKindId>();
        for (var n = 0; n < count; n++)
        {
            var open = kinds.Handles.Where(h => !kinds.IsExcluded(h) && !kinds[h].IsBoss && kinds[h].Floor == from && roster.Count(k => k == h) < kinds[h].MostPerRoom).ToArray();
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
        var wizardAt = world.Get<Position>(wizard);
        var open = Reachable(_floor.Plan.ShapeOf(room), _rosters[room].Max(id => content.Enemies[id].Radius));
        var far = open.Where(p => !Near(p, (wizardAt.CellX, wizardAt.CellY), Clearance)).ToList();
        var pool = far.Count > 0 ? far : open;
        if (_bossRoom[room] && pool.Count > 0)
        {
            // A Boss rises as near its spot, the middle of its Room unless it names another, as the Wizard leaves room for, to fight across all of it.
            var (cx, cy) = _floor.Plan.ShapeOf(room).Center;
            var rises = _rosters[room].Select(k => content.Enemies[k].RisesAt).FirstOrDefault();
            (cx, cy) = (cx + rises.X, cy + rises.Y);
            pool = [pool.MinBy(p => ((long)(p.X - cx) * (p.X - cx)) + ((long)(p.Y - cy) * (p.Y - cy)))];
        }

        Place(world, content, room, _rosters[room], pool, rostered: true);
    }

    /// <summary>
    /// Throws <paramref name="barrage"/> at the Wizard in Room <paramref name="room"/>: each Lob from the top
    /// of the Room, the first landing at the Wizard's feet, the rest round it.
    /// </summary>
    private void Throw(World world, int room, Lobbing barrage)
    {
        const int Sub = Position.SubCells;
        var target = world.Get<Position>(wizard);
        var top = _floor.Plan.Rooms[room].Inside.Top;
        for (var i = 0; i < barrage.Count; i++)
        {
            var (dx, dy) = i == 0 ? (0, 0) : IntMath.Around(0, 0, rng.NextInt(barrage.Spread / 2, barrage.Spread + 1), (rng.NextInt(Turns.Whole / barrage.Count) + (i * Turns.Whole / barrage.Count)) % Turns.Whole);
            var (x, y) = (target.X + (dx * Sub), target.Y + (dy * Sub));
            world.Create(new Position(x, top * Sub), new Lob(x, y, barrage.Flight, barrage.Material, barrage.Amount, barrage.Damage, barrage.AlightEvery));
        }
    }

    /// <summary>
    /// Spawns enemies of <paramref name="kinds"/> in Room <paramref name="room"/> behind the spawn Telegraph, each at a point of
    /// <paramref name="pool"/> apart from the others where it can, with the Health of their Floor (the one its Calamity draws from) and Calamity,
    /// worth their kind's Gold when <paramref name="rostered"/>.
    /// </summary>
    private void Place(World world, Content content, int room, IReadOnlyList<EnemyKindId> kinds, List<(int X, int Y)> pool, bool rostered)
    {
        var calamity = Of(content, room);
        var (depth, percent) = (content.FloorBelow(_floor.Depth, calamity?.Deeper ?? 0), calamity?.HealthPercent ?? 100);
        var taken = new List<(int X, int Y)>();
        foreach (var id in kinds)
        {
            var kind = content.Enemies[id];
            var (x, y) = _floor.Plan.ShapeOf(room).Center;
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
            var health = kind.Health * (100 + (25 * (depth - 1))) / 100 * percent / 100;
            world.Create(Position.FromCells(x, y), new Health(health, health), new Enemy(id, room) { Phase = Enemy.Spawning, Timer = kind.RiseTicks, Gold = rostered ? kind.Gold : 0 });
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
