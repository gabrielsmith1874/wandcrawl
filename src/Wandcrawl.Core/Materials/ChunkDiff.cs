using System.Runtime.InteropServices;
using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Materials;

/// <summary>The Cells of a chunk that differ from its seeded generation, in index order. Applying it to a fresh generation restores the chunk.</summary>
public sealed class ChunkDiff : IStateHashed
{
    private readonly ushort[] _indices;
    private readonly Cell[] _cells;

    private ChunkDiff(ushort[] indices, Cell[] cells)
    {
        _indices = indices;
        _cells = cells;
    }

    public int Count => _indices.Length;

    public static ChunkDiff Create(ReadOnlySpan<Cell> generated, ReadOnlySpan<Cell> current)
    {
        if (generated.Length != ChunkCoord.CellCount || current.Length != ChunkCoord.CellCount)
        {
            throw new ArgumentException($"Both spans must hold one chunk of {ChunkCoord.CellCount} Cells.");
        }

        var indices = new List<ushort>();
        var cells = new List<Cell>();
        for (var i = 0; i < current.Length; i++)
        {
            if (current[i] != generated[i])
            {
                indices.Add((ushort)i);
                cells.Add(current[i]);
            }
        }

        return new ChunkDiff([.. indices], [.. cells]);
    }

    /// <summary>Writes the differing Cells over <paramref name="cells"/>, which should hold the chunk's fresh generation.</summary>
    public void ApplyTo(Span<Cell> cells)
    {
        for (var i = 0; i < _indices.Length; i++)
        {
            cells[_indices[i]] = _cells[i];
        }
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(_indices.Length);
        foreach (var index in _indices)
        {
            hasher.Add((int)index);
        }

        hasher.Add(MemoryMarshal.AsBytes(_cells.AsSpan()));
    }
}
