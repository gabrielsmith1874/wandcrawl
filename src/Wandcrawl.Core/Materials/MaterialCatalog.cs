using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Materials;

/// <summary>Every Material and every Reaction rule. Content lives here as typed data; the simulation only interprets it.</summary>
public static class MaterialCatalog
{
    private static readonly Material NoMaterial = new(MaterialId.None, MaterialPhase.Solid, new Ramp(Rgba32.Black));

    public static IReadOnlyList<Material> All { get; } =
    [
        new(MaterialId.Stone, MaterialPhase.Solid, Ramp.Of(0x262632, 0x363744, 0x494b58, 0x60636f, 0x7d808a, 0xa2a4aa)) { CanBeGround = true, Raised = true },
        new(MaterialId.Grass, MaterialPhase.Solid, Ramp.Of(0x17302f, 0x1e3e3d, 0x2c4e43, 0x3d6a4a, 0x4a8656, 0x5c9e66, 0x80b878)) { CanBeGround = true, BurnTicks = 30, BurnsTo = MaterialId.Ash, Face = MaterialId.Sand, Tufted = true },
        new(MaterialId.Sand, MaterialPhase.Solid, Ramp.Of(0x2e2434, 0x3e3038, 0x4a3a3a, 0x6e5646, 0x957654, 0xb8966a, 0xd2b482, 0xe8d4a4)) { CanBeGround = true, BurnsTo = MaterialId.Glass },
        new(MaterialId.Water, MaterialPhase.Liquid, Ramp.Of(0x081c30, 0x0b2a42, 0x0f3752, 0x154663, 0x1f5a74, 0x2e7188, 0x7fd0e0, 0xc8f8ff)) { MovePercent = 90, Conducts = true },
        new(MaterialId.Oil, MaterialPhase.Liquid, Ramp.Of(0x1a1322, 0x221a2d, 0x2c2239, 0x3a2d4a, 0x4a3a5c, 0x7a5a9a, 0x5ea89e)) { MovePercent = 35, BurnTicks = 150, Sheen = true },
        new(MaterialId.Fire, MaterialPhase.Energy, Ramp.Of(0x4a1418, 0x8a2a2a, 0xc8442a, 0xf07a34, 0xffb24a, 0xffe07a, 0xfff6c8)) { Lifetime = 24, FedByFuel = true, BurnsGround = true, Light = new(150, 78, 22) },
        new(MaterialId.Ice, MaterialPhase.Solid, Ramp.Of(0x4c7896, 0x6c9cbc, 0x94c4dc, 0xbce2f0, 0xe0f4fa, 0xffffff)) { Glossy = true, Conducts = true },
        new(MaterialId.Ash, MaterialPhase.Solid, Ramp.Of(0x1b1719, 0x28221f, 0x383030, 0x4a4040, 0x5e5452, 0x7a6e68)) { CanBeGround = true, BurnTicks = 40, Embers = true },
        new(MaterialId.Steam, MaterialPhase.Gas, Ramp.Of(0x8a90a8, 0xb4b8cc, 0xdadeea, 0xf4f6fc)) { Lifetime = 90, MovePercent = 60 },
        new(MaterialId.Gas, MaterialPhase.Gas, Ramp.Of(0x34522a, 0x4e7a34, 0x76a448, 0xa4cc68)) { Lifetime = 240, MovePercent = 25, BurnTicks = 12 },
        new(MaterialId.Glass, MaterialPhase.Solid, Ramp.Of(0x163e52, 0x1f5f7a, 0x2a86a8, 0x3fb0d4, 0x8adcf0, 0xeaffff)) { CanBeGround = true, Glossy = true, Conducts = true },
        new(MaterialId.Spark, MaterialPhase.Energy, Ramp.Of(0xa0a8ff, 0xd8dcff, 0xf8f8ff, 0xffffff)) { Lifetime = 4, BurnsGround = true, Light = new(110, 120, 200) },
        new(MaterialId.Masonry, MaterialPhase.Solid, Ramp.Of(0x241e2a, 0x342c38, 0x463c48, 0x5c5058, 0x76686c, 0x958482)) { CanBeGround = true, Raised = true, Laid = Courses.Bricks },
        new(MaterialId.Flagstone, MaterialPhase.Solid, Ramp.Of(0x2a2428, 0x3a3234, 0x4c4242, 0x625650, 0x7c6e62, 0x978774, 0xae9e88)) { CanBeGround = true, Laid = Courses.Slabs, Polished = true },
        new(MaterialId.Rubble, MaterialPhase.Solid, Ramp.Of(0x221e26, 0x322c34, 0x463e44, 0x5c5256, 0x766a6a, 0x928480)) { CanBeGround = true, Raised = true },
        new(MaterialId.Moss, MaterialPhase.Solid, Ramp.Of(0x14221a, 0x1c3022, 0x263f28, 0x33522e, 0x436838, 0x587e44)) { CanBeGround = true, BurnTicks = 20, BurnsTo = MaterialId.Ash, Face = MaterialId.Flagstone, Tufted = true },
        new(MaterialId.ChargedWater, MaterialPhase.Liquid, Ramp.Of(0x0c2244, 0x123260, 0x1a4278, 0x245690, 0x3068a8, 0x4a86c8, 0xa8c8ff, 0xf0f4ff)) { Lifetime = 40, DecaysTo = MaterialId.Water, MovePercent = 90, Glossy = true, Conducts = true, Light = new(120, 140, 230) },
        new(MaterialId.ManaPool, MaterialPhase.Liquid, Ramp.Of(0x1a0e30, 0x24123e, 0x341a5a, 0x3e2070, 0x52308c, 0x6236a8, 0xbc92f4, 0xe6d6ff)) { MovePercent = 15, Glossy = true, Light = new(90, 60, 150) },
    ];

    public static IReadOnlyList<ReactionRule> Reactions { get; } =
    [
        new(MaterialId.Fire, MaterialId.Water, MaterialId.None, MaterialId.Steam, 100),
        new(MaterialId.Fire, MaterialId.Ice, MaterialId.Fire, MaterialId.Water, 15),
        new(MaterialId.Fire, MaterialId.Oil, MaterialId.Fire, MaterialId.Fire, 30),
        new(MaterialId.Fire, MaterialId.Grass, MaterialId.Fire, MaterialId.Fire, 2),
        new(MaterialId.Fire, MaterialId.Gas, MaterialId.Fire, MaterialId.Fire, 70),
        new(MaterialId.Fire, MaterialId.Ash, MaterialId.Fire, MaterialId.Fire, 25) { OnlyOverGround = true },
        new(MaterialId.Spark, MaterialId.Sand, MaterialId.Spark, MaterialId.Glass, 100),
        new(MaterialId.Spark, MaterialId.Grass, MaterialId.Spark, MaterialId.Fire, 50),
        new(MaterialId.Spark, MaterialId.Oil, MaterialId.Spark, MaterialId.Fire, 100),
        new(MaterialId.Spark, MaterialId.Gas, MaterialId.Spark, MaterialId.Fire, 100),
        new(MaterialId.Fire, MaterialId.Moss, MaterialId.Fire, MaterialId.Fire, 4),
        new(MaterialId.Spark, MaterialId.Masonry, MaterialId.Spark, MaterialId.Rubble, 5),
        new(MaterialId.Fire, MaterialId.ChargedWater, MaterialId.None, MaterialId.Steam, 100),
        new(MaterialId.Spark, MaterialId.Water, MaterialId.Spark, MaterialId.ChargedWater, 100),
    ];

    private static readonly int Count = Enum.GetValues<MaterialId>().Length;
    private static readonly Material[] ById = BuildById();
    private static readonly ReactionRule?[] Rules = BuildRules();
    private static readonly bool[] Acting = BuildActing();
    private static readonly bool[] Reacting = BuildReacting();

    public static Material Get(MaterialId id) => ById[(int)id];

    /// <summary>The rule for a Cell of <paramref name="active"/> touching one of <paramref name="other"/>, if any.</summary>
    public static ReactionRule? RuleFor(MaterialId active, MaterialId other) => Rules[((int)active * Count) + (int)other];

    /// <summary>Whether a Cell of this Material ever changes on its own. Other Cells only change when something acts on them.</summary>
    public static bool Acts(MaterialId id) => Acting[(int)id];

    /// <summary>Whether this Material is the active side of any Reaction rule.</summary>
    public static bool Reacts(MaterialId id) => Reacting[(int)id];

    private static Material[] BuildById()
    {
        var byId = new Material[Count];
        Array.Fill(byId, NoMaterial);
        foreach (var material in All)
        {
            byId[(int)material.Id] = material;
        }

        return byId;
    }

    private static ReactionRule?[] BuildRules()
    {
        var rules = new ReactionRule?[Count * Count];
        foreach (var rule in Reactions)
        {
            rules[((int)rule.Active * Count) + (int)rule.Other] = rule;
        }

        return rules;
    }

    private static bool[] BuildActing()
    {
        var acting = new bool[Count];
        foreach (var material in All)
        {
            acting[(int)material.Id] = material.Lifetime > 0 || material.Phase is MaterialPhase.Liquid or MaterialPhase.Gas;
        }

        foreach (var rule in Reactions)
        {
            acting[(int)rule.Active] = true;
        }

        return acting;
    }

    private static bool[] BuildReacting()
    {
        var reacting = new bool[Count];
        foreach (var rule in Reactions)
        {
            reacting[(int)rule.Active] = true;
        }

        return reacting;
    }
}
