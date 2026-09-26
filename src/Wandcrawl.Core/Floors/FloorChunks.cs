using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// The Material Layer's source for a whole run of Floors: Floor n is laid out from its own seed, drawn
/// from the run seed and n, and lies <see cref="Stride"/> Cells east of Floor n - 1, in solid rock. A
/// pure function of the run seed and the chunk, however far the run has gone, so a chunk regenerated
/// later comes out the same. Plans are made on first use and kept.
/// </summary>
public sealed class FloorChunks(ulong runSeed, Content content) : IChunkSource
{
    /// <summary>Cells from the west edge of one Floor to the next: far enough that a Floor left behind is pruned.</summary>
    public const int Stride = 64 * ChunkCoord.Size;

    private readonly RockChunks _rock = new();
    private readonly List<(FloorPlan Plan, StructureLayout Layout)> _floors = [];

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
    public FloorPlan Plan(int depth) => Floor(depth).Plan;

    /// <summary>The Structures of Floor <paramref name="depth"/>: its Rooms and Passages.</summary>
    public IReadOnlyList<StructureScript> Structures(int depth) => Floor(depth).Layout.Structures;

    public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells)
    {
        var depth = (coord.OriginX / Stride) + 1;
        if (coord.OriginX < 0 || coord.OriginY < 0 || coord.OriginY >= FloorPlan.Rows * FloorPlan.BayHeight || coord.OriginX % Stride >= FloorPlan.Columns * FloorPlan.BayWidth)
        {
            _rock.Generate(seed, coord, cells);
            return;
        }

        Floor(depth).Layout.Generate(seed, coord, cells);
    }

    private (FloorPlan Plan, StructureLayout Layout) Floor(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);
        while (_floors.Count < depth)
        {
            var plan = FloorPlan.Generate(SeedOf(runSeed, _floors.Count + 1), content, _floors.Count * Stride);
            _floors.Add((plan, plan.Build(content)));
        }

        return _floors[depth - 1];
    }
}
