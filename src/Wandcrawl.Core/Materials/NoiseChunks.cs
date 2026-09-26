using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Materials;

/// <summary>
/// The default generation when a scene gives none: rolling grass hills from layered value noise, stone on
/// the heights and in rocky outcrops, sand shores and water pooled in the lowest hollows.
/// </summary>
public sealed class NoiseChunks : IChunkSource
{
    public const int WaterBelow = 48;
    public const int SandBelow = 56;
    public const int StoneAbove = 112;

    public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells)
    {
        var broad = Salt(seed, "height.broad");
        var rolling = Salt(seed, "height.rolling");
        var rock = Salt(seed, "rock");
        for (var ly = 0; ly < ChunkCoord.Size; ly++)
        {
            var y = coord.OriginY + ly;
            for (var lx = 0; lx < ChunkCoord.Size; lx++)
            {
                var x = coord.OriginX + lx;
                // Smooth noise only: fine bumps would trap every poured liquid in tiny hollows.
                // Heights span about 16..136 so slopes step often enough for liquids to run.
                var height = 16
                    + (Noise.Value(broad, x, y, 7) * 88 / 255)
                    + (Noise.Value(rolling, x, y, 5) * 32 / 255);
                var outcrop = Noise.Value(rock, x, y, 4) > 226;
                var cell = height < WaterBelow ? new Cell(MaterialId.Water, MaterialId.Sand, (byte)height, 0)
                    : height < SandBelow ? Cell.Bare(MaterialId.Sand, (byte)height)
                    : height > StoneAbove || outcrop ? Cell.Bare(MaterialId.Stone, (byte)height)
                    : Cell.Bare(MaterialId.Grass, (byte)height);
                cells[(ly << ChunkCoord.SizeShift) | lx] = cell;
            }
        }
    }

    private static ulong Salt(ulong seed, string name)
    {
        var hasher = new StateHasher();
        hasher.Add(seed);
        hasher.Add("material.generation." + name);
        return hasher.Value;
    }
}
