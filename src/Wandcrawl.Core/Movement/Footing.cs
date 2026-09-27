using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Movement;

/// <summary>How a Cell of one Material treats a walker on it.</summary>
public sealed record Footing(MaterialId Material)
{
    /// <summary>Nothing can walk into it. A walker already standing on it can still walk off.</summary>
    public bool Impassable { get; init; }

    /// <summary>An Impassable chasm: nothing walks into it, but what flies passes over it.</summary>
    public bool Chasm { get; init; }

    /// <summary>Whether it stops what flies (a Projectile, a Shot, a Blink): every Impassable Footing but a chasm.</summary>
    public bool StopsFlight => Impassable && !Chasm;

    /// <summary>Percent of normal walking speed while standing on it.</summary>
    public int SpeedPercent { get; init; } = 100;
}

/// <summary>The Footing of every Material as typed data, plus the rules that high ground is impassable and sunk impassable ground is a chasm.</summary>
public static class FootingCatalog
{
    /// <summary>Cells at this Height or above are cliffs, whatever their Material.</summary>
    public const int HighGround = 120;

    /// <summary>Impassable Cells below this Height are chasms, whatever their Material.</summary>
    public const int LowGround = 32;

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

    /// <summary>Footing of an impassable Cell below <see cref="LowGround"/>.</summary>
    public static Footing Chasm { get; } = new(MaterialId.None) { Impassable = true, Chasm = true };

    private static readonly Footing[] ByMaterial = BuildByMaterial();

    public static Footing Of(MaterialId material) => ByMaterial[(int)material];

    public static Footing Of(Cell cell)
    {
        var footing = cell.Height >= HighGround ? Cliff : ByMaterial[(int)cell.Material];
        return footing.Impassable && cell.Height < LowGround ? Chasm : footing;
    }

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
