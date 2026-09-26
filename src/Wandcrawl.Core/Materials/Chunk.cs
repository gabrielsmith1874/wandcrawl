using System.Runtime.InteropServices;
using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Materials;

/// <summary>
/// The Cells of one chunk plus the per-tick bookkeeping the simulation needs to update it. A tick
/// updates only the patches of <see cref="PatchSize"/> x <see cref="PatchSize"/> Cells holding a Cell
/// within <see cref="ChunkSimulator.ReadReach"/> of one changed since the last tick, or one whose
/// chance roll failed. Any other Cell would find what it found last time and do nothing, so
/// skipping it is only an optimization.
/// </summary>
internal sealed class Chunk
{
    public const int Self = 4;

    public const int PatchShift = 3;

    public const int PatchSize = 1 << PatchShift;

    /// <summary>Patches along one side of a chunk.</summary>
    public const int Patches = ChunkCoord.Size / PatchSize;

    // Patches to update next tick, one bit each (row-major), one mask per chunk of the 3x3 block that
    // marked them, indexed by where the marking chunk lies from this one. Chunks updating in
    // parallel sit at different places around any chunk, so they never write the same mask; the
    // masks lie a cache line apart, so neither do their threads write the same line.
    private const int MaskSpacing = 8;

    private readonly ulong[] _marked = new ulong[9 * MaskSpacing];
    private ulong _hash;
    private bool _hashValid;

    public Chunk(ChunkCoord coord)
    {
        Coord = coord;
        Invalidate();
    }

    public ChunkCoord Coord { get; }

    public Cell[] Cells { get; } = new Cell[ChunkCoord.CellCount];

    /// <summary>Cells already moved or changed this tick, so nothing acts twice. Transient, not state.</summary>
    public bool[] Moved { get; } = new bool[ChunkCoord.CellCount];

    /// <summary>The 3x3 block of active chunks around this one, row-major, this one at <see cref="Self"/>; null where not active.</summary>
    public Chunk?[] Neighbors { get; } = new Chunk?[9];

    /// <summary>Reactions found while this chunk updated this tick, in scan order.</summary>
    public List<Reaction> Reactions { get; } = [];

    /// <summary>This chunk's stream, reseeded before each update so it holds no state between ticks.</summary>
    public Rng Rng { get; } = new(0);

    /// <summary>The patches that update in the current tick, bit (patch row * <see cref="Patches"/> + patch column).</summary>
    public ulong Updating { get; private set; }

    /// <summary>Whether this chunk updates in the current tick.</summary>
    public bool Awake => Updating != 0;

    /// <summary>The patches marked so far to update in the next tick.</summary>
    public ulong Pending
    {
        get
        {
            var patches = 0UL;
            for (var from = 0; from < 9; from++)
            {
                patches |= _marked[from * MaskSpacing];
            }

            return patches;
        }
    }

    /// <summary>Starts a tick: the patches marked so far update in it, and marking starts over for the next.</summary>
    public void BeginTick()
    {
        Updating = Pending;
        Array.Clear(_marked);
    }

    /// <summary>
    /// Records a change to Cell (<paramref name="x"/>, <paramref name="y"/>), local to this chunk
    /// or at most one Cell outside it: every Cell within <see cref="ChunkSimulator.ReadReach"/> of
    /// it, here or in a neighbor, updates next tick.
    /// </summary>
    public void Changed(int x, int y)
    {
        // Written only when it changes, so neighbors updating in parallel do not keep taking the line from each other.
        var owner = Neighbors[Place(x, y)]!;
        if (owner._hashValid)
        {
            owner._hashValid = false;
        }

        const int Reach = ChunkSimulator.ReadReach;
        for (var row = Band(y - Reach); row <= Band(y + Reach); row++)
        {
            for (var column = Band(x - Reach); column <= Band(x + Reach); column++)
            {
                var place = (row * 3) + column;
                var left = x - ((column - 1) * ChunkCoord.Size);
                var top = y - ((row - 1) * ChunkCoord.Size);
                Neighbors[place]?.Mark(8 - place, left - Reach, top - Reach, left + Reach, top + Reach);
            }
        }
    }

    /// <summary>Marks local Cell (<paramref name="x"/>, <paramref name="y"/>) to update next tick, as when its chance roll failed.</summary>
    public void Retry(int x, int y) => Mark(Self, x, y, x, y);

    /// <summary>Replaces all Cells, as after a restore: every Cell updates next tick.</summary>
    public void Invalidate()
    {
        _hashValid = false;
        Array.Clear(_marked);
        _marked[Self * MaskSpacing] = ulong.MaxValue;
    }

    /// <summary>Hash of the Cells only, cached until the next change.</summary>
    public ulong ContentHash()
    {
        if (!_hashValid)
        {
            var hasher = new StateHasher();
            hasher.Add(MemoryMarshal.AsBytes(Cells.AsSpan()));
            _hash = hasher.Value;
            _hashValid = true;
        }

        return _hash;
    }

    /// <summary>Where the chunk holding local Cell (<paramref name="x"/>, <paramref name="y"/>) lies in <see cref="Neighbors"/>.</summary>
    public static int Place(int x, int y) => (Band(y) * 3) + Band(x);

    private static int Band(int local) => local < 0 ? 0 : local > ChunkCoord.Mask ? 2 : 1;

    /// <summary>Marks the patches overlapping local Cells (<paramref name="minX"/>, <paramref name="minY"/>) to (<paramref name="maxX"/>, <paramref name="maxY"/>), clipped to this chunk.</summary>
    private void Mark(int from, int minX, int minY, int maxX, int maxY)
    {
        var left = Math.Max(minX, 0) >> PatchShift;
        var right = Math.Min(maxX, ChunkCoord.Mask) >> PatchShift;
        var top = Math.Max(minY, 0) >> PatchShift;
        var bottom = Math.Min(maxY, ChunkCoord.Mask) >> PatchShift;
        var row = ((1UL << (right - left + 1)) - 1) << left;
        for (var patchRow = top; patchRow <= bottom; patchRow++)
        {
            _marked[from * MaskSpacing] |= row << (patchRow * Patches);
        }
    }
}
