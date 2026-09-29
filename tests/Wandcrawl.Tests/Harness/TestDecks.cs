using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Harness;

/// <summary>Decks of base Spells for tests that need more than the two Spark Bolts the Wizard starts with.</summary>
public static class TestDecks
{
    /// <summary>A Spark Bolt of Rank 2 fired twice with Damage+, and a second carrying a Trigger's Bouncing Burst.</summary>
    public static IReadOnlyList<string> Fighting { get; } =
    [
        $"{BaseSpells.SparkBolt}*2+{BaseSpells.ProjectilePlus}+{BaseSpells.DamagePlus}",
        $"{BaseSpells.SparkBolt}+{BaseSpells.Trigger}/{BaseSpells.BouncingBurst}",
    ];
}
