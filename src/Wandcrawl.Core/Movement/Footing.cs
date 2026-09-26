using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Movement;

/// <summary>How a Cell of one Material treats a walker on it.</summary>
public sealed record Footing(MaterialId Material)
{
    /// <summary>Nothing can walk into it. A walker already standing on it can still walk off.</summary>
    public bool Impassable { get; init; }

    /// <summary>Percent of normal walking speed while standing on it.</summary>
    public int SpeedPercent { get; init; } = 100;
}

/// <summary>The Footing of every Material as typed data, plus the rule that high ground is impassable.</summary>
public static class FootingCatalog
{
    /// <summary>Cells at this Height or above are cliffs, whatever their Material.</summary>
    public const int HighGround = 120;

    public static IReadOnlyList<Footing> All { get; } =
    [
        new(MaterialId.Stone) { Impassable = true },
        new(MaterialId.Water) { SpeedPercent = 50 },
        new(MaterialId.Oil) { SpeedPercent = 70 },
        new(MaterialId.Ice) { SpeedPercent = 50 },
        new(MaterialId.Glass) { SpeedPercent = 80 },
        new(MaterialId.Masonry) { Impassable = true },
        new(MaterialId.Rubble) { SpeedPercent = 70 },
        new(MaterialId.ChargedWater) { SpeedPercent = 50 },
    ];

    /// <summary>Footing of high ground, and of Cells outside the Active Chunks.</summary>
    public static Footing Cliff { get; } = new(MaterialId.None) { Impassable = true };

    private static readonly Footing[] ByMaterial = BuildByMaterial();

    public static Footing Of(MaterialId material) => ByMaterial[(int)material];

    public static Footing Of(Cell cell) => cell.Height >= HighGround ? Cliff : ByMaterial[(int)cell.Material];

    /// <summary>The Footing at a world Cell; <see cref="Cliff"/> outside the Active Chunks.</summary>
    public static Footing At(MaterialLayer layer, int x, int y) => layer.TryGetCell(x, y, out var cell) ? Of(cell) : Cliff;

    private static Footing[] BuildByMaterial()
    {
        var byMaterial = new Footing[Enum.GetValues<MaterialId>().Length];
        for (var i = 0; i < byMaterial.Length; i++)
        {
            byMaterial[i] = new Footing((MaterialId)i);
        }

        byMaterial[(int)MaterialId.None] = Cliff;
        foreach (var footing in All)
        {
            byMaterial[(int)footing.Material] = footing;
        }

        return byMaterial;
    }
}
