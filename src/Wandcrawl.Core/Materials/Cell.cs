using System.Runtime.InteropServices;

namespace Wandcrawl.Core.Materials;

/// <summary>
/// One Cell of the Material Layer. <see cref="Material"/> is what occupies it; <see cref="Ground"/> is
/// what is left when that Material flows away or runs out. A bare Cell has both equal.
/// Four bytes and no padding, so a chunk's Cells can be hashed as raw bytes.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public record struct Cell(MaterialId Material, MaterialId Ground, byte Height, byte State)
{
    /// <summary>A bare Cell of <paramref name="ground"/> at <paramref name="height"/>.</summary>
    public static Cell Bare(MaterialId ground, byte height) => new(ground, ground, height, 0);

    public readonly bool IsBare => Material == Ground;
}
