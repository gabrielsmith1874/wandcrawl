using System.Globalization;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Materials;

/// <summary>The Persistence Tier a chunk is in.</summary>
public enum PersistenceTier
{
    /// <summary>One of the Active Chunks: simulated every tick it is awake.</summary>
    Active,

    /// <summary>Left behind recently and nearby: frozen in full, resumes exactly.</summary>
    Near,

    /// <summary>Left behind farther or longer ago: kept as a diff against its seeded generation.</summary>
    Far,

    /// <summary>Not kept: it regenerates fresh from the seed, and any changes are lost.</summary>
    Pruned,
}

/// <summary>
/// The endless Material Layer: chunks of Cells generated from the seed, simulated only in the
/// Active Chunks around the focus, and kept by Persistence Tier once left behind.
/// Each tick updates awake chunks in four checkerboard phases; chunks in one phase never touch
/// the same Cells, and each gets its own Rng derived from the seed, tick and chunk, so the result
/// is identical for any worker count (ADR 0002).
/// </summary>
public sealed class MaterialLayer : IDisposable
{
    /// <summary>Most Cells one deposit writes.</summary>
    public const int MaxDepositCells = 24;

    /// <summary>How often, in ticks, left-behind chunks are checked for a lower tier.</summary>
    public const int AgingInterval = SimulationHost.TicksPerSecond;

    private const int DepositRadius = 3;

    private static readonly (int Dx, int Dy)[] DepositOrder = BuildDepositOrder();

    private readonly IChunkSource _source;
    private readonly FixedOrderScheduler _scheduler;
    private readonly SortedDictionary<ChunkCoord, Chunk> _active = [];

    // _active's chunks in its order, so per-tick loops do not allocate an enumerator.
    private readonly List<Chunk> _activeInOrder = [];
    private readonly SortedDictionary<ChunkCoord, (Chunk Chunk, long LeftAt)> _near = [];
    private readonly SortedDictionary<ChunkCoord, (ChunkDiff Diff, long LeftAt)> _far = [];
    private readonly List<Chunk>[] _phases = [[], [], [], []];
    private readonly List<Reaction> _found = [];
    private readonly List<Reaction> _reactions = [];
    private readonly List<int> _picks = [];
    private readonly List<ChunkCoord> _scratch = [];
    private readonly Cell[] _generated = new Cell[ChunkCoord.CellCount];
    private readonly Rng _reactionRng = new(0);
    private readonly Action<int> _simulatePhaseItem;
    private readonly ulong _chunkSalt;
    private readonly ulong _reactionSalt;
    private List<Chunk> _phase = [];
    private (int MinX, int MinY, int MaxX, int MaxY) _bounds;

    public MaterialLayer(ulong seed, MaterialLayerOptions? options = null, IChunkSource? source = null)
    {
        Options = options ?? new MaterialLayerOptions();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Options.ActiveWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Options.ActiveHeight);
        ArgumentOutOfRangeException.ThrowIfNegative(Options.NearDistance);
        ArgumentOutOfRangeException.ThrowIfLessThan(Options.FarDistance, Options.NearDistance);
        ArgumentOutOfRangeException.ThrowIfNegative(Options.ReactionCap);
        Seed = seed;
        _source = source ?? new NoiseChunks();
        _scheduler = new FixedOrderScheduler(Options.Workers);
        _chunkSalt = Salt(seed, "material.chunk");
        _reactionSalt = Salt(seed, "material.reactions");
        _simulatePhaseItem = i => SimulateChunk(_phase[i]);
        _bounds = BoundsAround(0, 0);
        LoadActive();
    }

    public ulong Seed { get; }

    public MaterialLayerOptions Options { get; }

    /// <summary>Ticks run so far.</summary>
    public long Tick { get; private set; }

    /// <summary>The world Cell the Active Chunks are centered on, usually the Wizard.</summary>
    public (int X, int Y) Focus { get; private set; }

    /// <summary>The Reactions of the last tick, at most <see cref="MaterialLayerOptions.ReactionCap"/>, in a fixed order.</summary>
    public IReadOnlyList<Reaction> Reactions => _reactions;

    /// <summary>How many Reactions of the last tick were left out by the cap.</summary>
    public int DroppedReactions { get; private set; }

    /// <summary>How many chunks are Active Chunks now.</summary>
    public int ActiveChunkCount => _active.Count;

    /// <summary>How many Active Chunks the last tick updated.</summary>
    public int AwakeChunkCount { get; private set; }

    /// <summary>Counts every change to the Cells or the Active Chunks, so a view can tell when what it drew is still current. Not state.</summary>
    public long Version { get; private set; }

    /// <summary>The chunk workers. Idle between ticks, so the world render borrows them.</summary>
    internal FixedOrderScheduler Scheduler => _scheduler;

    /// <summary>Moves the Active Chunks. Chunks left behind are frozen, chunks reached are restored or generated.</summary>
    public void SetFocus(int x, int y)
    {
        Focus = (x, y);
        var bounds = BoundsAround(x, y);
        if (bounds == _bounds)
        {
            return;
        }

        Version++;
        _bounds = bounds;
        _scratch.Clear();
        foreach (var coord in _active.Keys)
        {
            if (DistanceFromActive(coord) > 0)
            {
                _scratch.Add(coord);
            }
        }

        foreach (var coord in _scratch)
        {
            _near.Add(coord, (_active[coord], Tick));
            _active.Remove(coord);
        }

        LoadActive();
        AgeLeftBehind();
    }

    public void Step()
    {
        Version++;
        if (Tick % AgingInterval == 0)
        {
            AgeLeftBehind();
        }

        foreach (var phase in _phases)
        {
            phase.Clear();
        }

        foreach (var chunk in _activeInOrder)
        {
            chunk.BeginTick();
            chunk.Reactions.Clear();
            if (chunk.Awake)
            {
                Array.Clear(chunk.Moved);
                _phases[(chunk.Coord.X & 1) | ((chunk.Coord.Y & 1) << 1)].Add(chunk);
            }
        }

        _found.Clear();
        AwakeChunkCount = 0;
        foreach (var phase in _phases)
        {
            AwakeChunkCount += phase.Count;
            _phase = phase;
            _scheduler.Run(phase.Count, _simulatePhaseItem);
        }

        foreach (var phase in _phases)
        {
            foreach (var chunk in phase)
            {
                _found.AddRange(chunk.Reactions);
            }
        }

        CapReactions();
        Tick++;
    }

    public PersistenceTier TierOf(ChunkCoord coord) =>
        _active.ContainsKey(coord) ? PersistenceTier.Active
        : _near.ContainsKey(coord) ? PersistenceTier.Near
        : _far.ContainsKey(coord) ? PersistenceTier.Far
        : PersistenceTier.Pruned;

    /// <summary>Reads a Cell of the Active Chunks. False outside them.</summary>
    public bool TryGetCell(int x, int y, out Cell cell)
    {
        if (_active.TryGetValue(ChunkCoord.Of(x, y), out var chunk))
        {
            cell = chunk.Cells[ChunkCoord.IndexOf(x, y)];
            return true;
        }

        cell = default;
        return false;
    }

    /// <summary>The Active Chunk at <paramref name="coord"/>, for the renderer to read between ticks; null outside them.</summary>
    internal Chunk? ChunkAt(ChunkCoord coord) => _active.GetValueOrDefault(coord);

    /// <summary>
    /// Copies the world Cells of a <paramref name="width"/> x <paramref name="height"/> rectangle into
    /// <paramref name="destination"/>, row-major. Cells outside the Active Chunks read as default,
    /// whose Material is <see cref="MaterialId.None"/>.
    /// </summary>
    public void CopyCells(int left, int top, int width, int height, Span<Cell> destination) => CopyCells(left, top, width, height, destination, width);

    /// <summary>As <see cref="CopyCells(int, int, int, int, Span{Cell})"/>, into rows <paramref name="stride"/> Cells apart. Safe to call from several threads between ticks.</summary>
    public void CopyCells(int left, int top, int width, int height, Span<Cell> destination, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, width);
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, ((height - 1) * stride) + width, nameof(destination));
        for (var row = 0; row < height; row++)
        {
            var y = top + row;
            var line = destination.Slice(row * stride, width);

            // One chunk lookup per row segment, not per Cell.
            for (var column = 0; column < width;)
            {
                var x = left + column;
                var run = Math.Min(ChunkCoord.Size - (x & ChunkCoord.Mask), width - column);
                var target = line.Slice(column, run);
                if (_active.TryGetValue(ChunkCoord.Of(x, y), out var chunk))
                {
                    chunk.Cells.AsSpan(ChunkCoord.IndexOf(x, y), run).CopyTo(target);
                }
                else
                {
                    target.Clear();
                }

                column += run;
            }
        }
    }

    /// <summary>Puts <paramref name="material"/> into a Cell of the Active Chunks, as a Spell would. <see cref="MaterialId.None"/> clears it to Ground. False outside the Active Chunks.</summary>
    public bool Place(int x, int y, MaterialId material)
    {
        if (!_active.TryGetValue(ChunkCoord.Of(x, y), out var chunk))
        {
            return false;
        }

        Version++;
        ChunkSimulator.Transform(chunk, x & ChunkCoord.Mask, y & ChunkCoord.Mask, material);
        return true;
    }

    /// <summary>
    /// Puts the Cells of the Active Chunks from (<paramref name="left"/>, <paramref name="top"/>) to
    /// (<paramref name="right"/>, <paramref name="bottom"/>), all inclusive, back to how their source
    /// generates them, as a yard is reset. The chunks touched, and those around them, update next tick.
    /// </summary>
    public void Regenerate(int left, int top, int right, int bottom) => Rewrite(left, top, right, bottom, null);

    /// <summary>
    /// Writes <paramref name="cell"/> into every Cell of the Active Chunks from (<paramref name="left"/>,
    /// <paramref name="top"/>) to (<paramref name="right"/>, <paramref name="bottom"/>), all inclusive,
    /// Height and Ground included, as a slab shuts a Door. The chunks touched, and those around them, update next tick.
    /// </summary>
    public void Fill(int left, int top, int right, int bottom, Cell cell) => Rewrite(left, top, right, bottom, cell);

    /// <summary>
    /// Deposits <paramref name="material"/> around (<paramref name="x"/>, <paramref name="y"/>), as a
    /// splash or a fallen body leaves it: writes it into up to <paramref name="amount"/> bare Cells, nearest
    /// first, capped at <see cref="MaxDepositCells"/>. A deposit lies over the Ground rather than
    /// becoming it, so what burns or melts away leaves the Ground below.
    /// Cells already holding the same Material are passed over, so repeated deposits merge into one
    /// pile no wider than a few Cells. With <paramref name="alightEvery"/> above 0, every that many Cells
    /// written the next is set alight on its deposit. With <paramref name="onto"/>, only the bare Cells it
    /// accepts are written, such as open floor and never a wall. Returns the number of Cells written.
    /// </summary>
    public int Deposit(int x, int y, MaterialId material, int amount, int alightEvery = 0, Predicate<Cell>? onto = null)
    {
        if (material == MaterialId.None)
        {
            return 0;
        }

        Version++;
        var target = Math.Clamp(amount, 0, MaxDepositCells);
        var written = 0;
        foreach (var (dx, dy) in DepositOrder)
        {
            if (written == target)
            {
                break;
            }

            var cx = x + dx;
            var cy = y + dy;
            if (_active.TryGetValue(ChunkCoord.Of(cx, cy), out var chunk)
                && chunk.Cells[ChunkCoord.IndexOf(cx, cy)] is { IsBare: true } cell && cell.Material != material && (onto is null || onto(cell)))
            {
                ChunkSimulator.Transform(chunk, cx & ChunkCoord.Mask, cy & ChunkCoord.Mask, material, keepGround: true);
                if (alightEvery > 0 && written % alightEvery == alightEvery - 1)
                {
                    ChunkSimulator.Transform(chunk, cx & ChunkCoord.Mask, cy & ChunkCoord.Mask, MaterialId.Fire);
                }

                written++;
            }
        }

        return written;
    }

    /// <summary>How many Cells of the Active Chunks hold <paramref name="material"/>.</summary>
    public int CountActive(MaterialId material)
    {
        var count = 0;
        foreach (var chunk in _activeInOrder)
        {
            foreach (var cell in chunk.Cells)
            {
                count += cell.Material == material ? 1 : 0;
            }
        }

        return count;
    }

    public void HashState(StateHasher hasher)
    {
        hasher.Add(Seed);
        hasher.Add(Tick);
        hasher.Add(Focus.X);
        hasher.Add(Focus.Y);
        hasher.Add(_active.Count);
        foreach (var chunk in _activeInOrder)
        {
            AddCoord(hasher, chunk.Coord);
            hasher.Add(chunk.ContentHash());
            hasher.Add(chunk.Pending);
        }

        hasher.Add(_near.Count);
        foreach (var (coord, (chunk, leftAt)) in _near)
        {
            AddCoord(hasher, coord);
            hasher.Add(leftAt);
            hasher.Add(chunk.ContentHash());
        }

        hasher.Add(_far.Count);
        foreach (var (coord, (diff, leftAt)) in _far)
        {
            AddCoord(hasher, coord);
            hasher.Add(leftAt);
            diff.AddTo(hasher);
        }

        hasher.Add(_reactions.Count);
        foreach (var reaction in _reactions)
        {
            reaction.AddTo(hasher);
        }

        hasher.Add(DroppedReactions);
    }

    public void DumpState(TextWriter writer)
    {
        writer.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"material layer: focus=({Focus.X}, {Focus.Y}) active={_active.Count} near={_near.Count} far={_far.Count}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"reactions: {_reactions.Count} dropped={DroppedReactions}"));
        foreach (var material in MaterialCatalog.All)
        {
            writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"material {material}: {CountActive(material.Id)}"));
        }
    }

    public void Dispose() => _scheduler.Dispose();

    private static void AddCoord(StateHasher hasher, ChunkCoord coord)
    {
        hasher.Add(coord.X);
        hasher.Add(coord.Y);
    }

    private static ulong Salt(ulong seed, string name)
    {
        var hasher = new StateHasher();
        hasher.Add(seed);
        hasher.Add(name);
        return hasher.Value;
    }

    private static (int Dx, int Dy)[] BuildDepositOrder()
    {
        var offsets = new List<(int Dx, int Dy)>();
        for (var dy = -DepositRadius; dy <= DepositRadius; dy++)
        {
            for (var dx = -DepositRadius; dx <= DepositRadius; dx++)
            {
                offsets.Add((dx, dy));
            }
        }

        // Nearest first; ties row by row so the order is fixed.
        return [.. offsets.OrderBy(o => (o.Dx * o.Dx) + (o.Dy * o.Dy)).ThenBy(o => o.Dy).ThenBy(o => o.Dx)];
    }

    /// <summary>Writes <paramref name="fill"/>, or the Cells the source generates when null, into a rectangle of the Active Chunks.</summary>
    private void Rewrite(int left, int top, int right, int bottom, Cell? fill)
    {
        Version++;
        foreach (var chunk in _activeInOrder)
        {
            var (ox, oy) = (chunk.Coord.OriginX, chunk.Coord.OriginY);
            if (ox > right || oy > bottom || ox + ChunkCoord.Size <= left || oy + ChunkCoord.Size <= top)
            {
                continue;
            }

            if (fill is null)
            {
                _source.Generate(Seed, chunk.Coord, _generated);
            }

            for (var y = Math.Max(top, oy); y <= Math.Min(bottom, oy + ChunkCoord.Mask); y++)
            {
                for (var x = Math.Max(left, ox); x <= Math.Min(right, ox + ChunkCoord.Mask); x++)
                {
                    var i = ChunkCoord.IndexOf(x, y);
                    chunk.Cells[i] = fill ?? _generated[i];
                }
            }

            foreach (var around in chunk.Neighbors)
            {
                around?.Invalidate();
            }
        }
    }

    private void SimulateChunk(Chunk chunk)
    {
        chunk.Rng.Reseed(StateHasher.Mix(_chunkSalt, Tick, chunk.Coord.X, chunk.Coord.Y));
        ChunkSimulator.Simulate(chunk, Tick);
    }

    private void CapReactions()
    {
        _reactions.Clear();
        var cap = Options.ReactionCap;
        DroppedReactions = Math.Max(0, _found.Count - cap);
        if (DroppedReactions == 0)
        {
            _reactions.AddRange(_found);
            return;
        }

        // Partial Fisher-Yates picks a uniform sample; reporting it in found order keeps the order fixed.
        var rng = _reactionRng;
        rng.Reseed(StateHasher.Mix(_reactionSalt, Tick, 0, 0));
        _picks.Clear();
        for (var i = 0; i < _found.Count; i++)
        {
            _picks.Add(i);
        }

        for (var i = 0; i < cap; i++)
        {
            var j = rng.NextInt(i, _picks.Count);
            (_picks[i], _picks[j]) = (_picks[j], _picks[i]);
        }

        _picks.RemoveRange(cap, _picks.Count - cap);
        _picks.Sort();
        foreach (var pick in _picks)
        {
            _reactions.Add(_found[pick]);
        }
    }

    private (int MinX, int MinY, int MaxX, int MaxY) BoundsAround(int x, int y)
    {
        var left = x - (Options.ActiveWidth / 2);
        var top = y - (Options.ActiveHeight / 2);
        return (left >> ChunkCoord.SizeShift, top >> ChunkCoord.SizeShift,
            (left + Options.ActiveWidth - 1) >> ChunkCoord.SizeShift, (top + Options.ActiveHeight - 1) >> ChunkCoord.SizeShift);
    }

    /// <summary>Chebyshev distance in chunks from <paramref name="coord"/> to the Active Chunks; 0 for one of them.</summary>
    private int DistanceFromActive(ChunkCoord coord)
    {
        var dx = Math.Max(Math.Max(_bounds.MinX - coord.X, coord.X - _bounds.MaxX), 0);
        var dy = Math.Max(Math.Max(_bounds.MinY - coord.Y, coord.Y - _bounds.MaxY), 0);
        return Math.Max(dx, dy);
    }

    private void LoadActive()
    {
        for (var y = _bounds.MinY; y <= _bounds.MaxY; y++)
        {
            for (var x = _bounds.MinX; x <= _bounds.MaxX; x++)
            {
                var coord = new ChunkCoord(x, y);
                if (!_active.ContainsKey(coord))
                {
                    _active.Add(coord, Restore(coord));
                }
            }
        }

        _activeInOrder.Clear();
        _activeInOrder.AddRange(_active.Values);
        foreach (var chunk in _activeInOrder)
        {
            for (var i = 0; i < chunk.Neighbors.Length; i++)
            {
                var neighbor = new ChunkCoord(chunk.Coord.X + (i % 3) - 1, chunk.Coord.Y + (i / 3) - 1);
                chunk.Neighbors[i] = _active.GetValueOrDefault(neighbor);
            }
        }
    }

    private Chunk Restore(ChunkCoord coord)
    {
        Chunk chunk;
        if (_near.Remove(coord, out var frozen))
        {
            chunk = frozen.Chunk;
        }
        else
        {
            chunk = new Chunk(coord);
            _source.Generate(Seed, coord, chunk.Cells);
            if (_far.Remove(coord, out var far))
            {
                far.Diff.ApplyTo(chunk.Cells);
            }
        }

        chunk.Invalidate();
        return chunk;
    }

    private void AgeLeftBehind()
    {
        _scratch.Clear();
        foreach (var (coord, (_, leftAt)) in _near)
        {
            if (!Keeps(coord, leftAt, Options.NearDistance, Options.NearTicks))
            {
                _scratch.Add(coord);
            }
        }

        foreach (var coord in _scratch)
        {
            var (chunk, leftAt) = _near[coord];
            _near.Remove(coord);
            if (Keeps(coord, leftAt, Options.FarDistance, Options.FarTicks))
            {
                _source.Generate(Seed, coord, _generated);
                _far.Add(coord, (ChunkDiff.Create(_generated, chunk.Cells), leftAt));
            }
        }

        _scratch.Clear();
        foreach (var (coord, (_, leftAt)) in _far)
        {
            if (!Keeps(coord, leftAt, Options.FarDistance, Options.FarTicks))
            {
                _scratch.Add(coord);
            }
        }

        foreach (var coord in _scratch)
        {
            _far.Remove(coord);
        }
    }

    private bool Keeps(ChunkCoord coord, long leftAt, int distance, int ticks) =>
        DistanceFromActive(coord) <= distance && Tick - leftAt <= ticks;
}
