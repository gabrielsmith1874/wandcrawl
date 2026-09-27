using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Harness;

/// <summary>Decks of base Spells for tests that need more than the two Spark Bolts the Wizard starts with.</summary>
public static class TestDecks
{
    /// <summary>Every base Spell but Fire Trail: a Spark Bolt fired twice with Damage Plus, and a second carrying a Trigger's Bouncing Burst.</summary>
    public static IReadOnlyList<string> Fighting { get; } =
    [
        $"{BaseSpells.SparkBolt}+{BaseSpells.DoubleSpell}+{BaseSpells.DamagePlus}",
        $"{BaseSpells.SparkBolt}+{BaseSpells.Trigger}/{BaseSpells.BouncingBurst}",
    ];
}
