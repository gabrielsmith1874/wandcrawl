namespace Wandcrawl.Core.Materials;

/// <summary>Identifies a Material in <see cref="MaterialCatalog"/>. Stored in every Cell, so it stays one byte.</summary>
public enum MaterialId : byte
{
    /// <summary>No Material. As a Reaction product it clears the Cell back to its Ground.</summary>
    None = 0,
    Stone,
    Grass,
    Sand,
    Water,
    Oil,
    Fire,
    Ice,
    Ash,
    Steam,
    Gas,
    Glass,
    Spark,
    Masonry,
    Flagstone,
    Rubble,
    Moss,
    ChargedWater,

    /// <summary>A still, glowing pool of raw Mana that charges the Wand of a Wizard standing in it.</summary>
    ManaPool,
}
