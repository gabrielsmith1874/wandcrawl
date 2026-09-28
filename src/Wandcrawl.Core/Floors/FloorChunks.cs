using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Material Layer's source for a whole run of Floors: Floor n is laid out from its own seed, drawn
/// from the run seed and n, and lies <see cref="Stride"/> Cells east of Floor n - 1, in solid rock. A
/// pure function of the run seed and the chunk, however far the run has gone, so a chunk regenerated
/// later comes out the same. Plans are made on first use and kept. The chunks a Room or Passage
/// touches are kept once generated, so walking into them, leaving them behind and opening Doors never
/// builds them twice; <see cref="Prepare"/> builds them ahead of need. The stretch of a Floor with no Room kinds is solid rock.
/// </summary>
public sealed class FloorChunks(ulong runSeed, Content content) : IChunkSource
{
    /// <summary>Cells from the west edge of one Floor to the next: far enough that a Floor left behind is pruned.</summary>
    public const int Stride = 64 * ChunkCoord.Size;

    private readonly RockChunks _rock = new();
    // Null for a Floor with no Room kinds, whose stretch of the world is solid rock.
    private readonly List<Built?> _floors = [];

    /// <summary>The seed Floor <paramref name="depth"/> of the run is laid out from.</summary>
    public static ulong SeedOf(ulong seed, int depth)
    {
        var hasher = new StateHasher();
        hasher.Add(seed);
        hasher.Add("floor");
        hasher.Add(depth);
        return hasher.Value;
    }

    /// <summary>The plan of Floor <paramref name="depth"/>, from 1.</summary>
    public FloorPlan Plan(int depth) => Laid(depth).Plan;

    /// <summary>The Structures of Floor <paramref name="depth"/>: its Rooms and Passages.</summary>
    public IReadOnlyList<StructureScript> Structures(int depth) => Laid(depth).Layout.Structures;

    // Called only from the Material Layer's main thread (restores, aging and rewrites), so the cache needs no lock.
    public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells)
    {
        var depth = (coord.OriginX / Stride) + 1;
        if (coord.OriginX < 0 || coord.OriginY < 0 || coord.OriginY >= FloorPlan.Rows * FloorPlan.BayHeight || coord.OriginX % Stride >= FloorPlan.Columns * FloorPlan.BayWidth)
        {
            _rock.Generate(seed, coord, cells);
            return;
        }

        if (Floor(depth) is not { } floor)
        {
            _rock.Generate(seed, coord, cells);
            return;
        }

        if (floor.Kept.TryGetValue(coord, out var kept))
        {
            kept.CopyTo(cells);
            return;
        }

        floor.Layout.Generate(seed, coord, cells);
        if (floor.Touched.Contains(coord))
        {
            floor.Kept.Add(coord, cells.ToArray());
        }
    }

    /// <summary>
    /// Builds up to <paramref name="count"/> more of the chunks Floor <paramref name="depth"/>'s Rooms and
    /// Passages touch, in a fixed order, so no tick that reaches them has to. True once all are built.
    /// </summary>
    public bool Prepare(int depth, int count)
    {
        var floor = Laid(depth);
        for (; count > 0 && floor.Next < floor.Order.Length; floor.Next++)
        {
            var coord = floor.Order[floor.Next];
            if (!floor.Kept.ContainsKey(coord))
            {
                Generate(runSeed, coord, new Cell[ChunkCoord.CellCount]);
                count--;
            }
        }

        return floor.Next == floor.Order.Length;
    }

    /// <summary>Lets go of the chunks kept for Floor <paramref name="depth"/>, once the run has left it; they would be built again if asked for.</summary>
    public void Release(int depth)
    {
        if (depth >= 1 && depth <= _floors.Count && _floors[depth - 1] is { } floor)
        {
            floor.Kept.Clear();
            floor.Next = 0;
        }
    }

    private Built Laid(int depth) => Floor(depth) ?? throw new InvalidOperationException($"Floor {depth} has no Room kinds to build it from.");

    private Built? Floor(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);
        while (_floors.Count < depth)
        {
            var next = _floors.Count + 1;
            if (!content.HasFloor(next))
            {
                _floors.Add(null);
                continue;
            }

            var plan = FloorPlan.Generate(SeedOf(runSeed, next), content, next, _floors.Count * Stride);
            _floors.Add(new Built(plan, plan.Build(content)));
        }

        return _floors[depth - 1];
    }

    private sealed class Built
    {
        public Built(FloorPlan plan, StructureLayout layout)
        {
            Plan = plan;
            Layout = layout;
            var touched = new SortedSet<ChunkCoord>();
            foreach (var site in layout.Structures.Select(s => s.Site))
            {
                for (var y = site.Top >> ChunkCoord.SizeShift; y <= site.Bottom >> ChunkCoord.SizeShift; y++)
                {
                    for (var x = site.Left >> ChunkCoord.SizeShift; x <= site.Right >> ChunkCoord.SizeShift; x++)
                    {
                        touched.Add(new ChunkCoord(x, y));
                    }
                }
            }

            Order = [.. touched];
            Touched = [.. touched];
        }

        public FloorPlan Plan { get; }

        public StructureLayout Layout { get; }

        /// <summary>The chunks a Structure touches, in the order they are prepared.</summary>
        public ChunkCoord[] Order { get; }

        public HashSet<ChunkCoord> Touched { get; }

        public Dictionary<ChunkCoord, Cell[]> Kept { get; } = [];

        /// <summary>How far through <see cref="Order"/> preparing has got.</summary>
        public int Next { get; set; }
    }
}
