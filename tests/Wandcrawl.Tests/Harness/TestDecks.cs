using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Harness;

/// <summary>Decks of base Spells for tests that need more than the two Spark Bolts the Wizard starts with.</summary>
public static class TestDecks
{
    /// <summary>Every base Spell kind in five places: a Double Spell driving Damage Plus on a Trigger that carries a Bouncing Burst, then a Spark Bolt.</summary>
    public static IReadOnlyList<string> Fighting { get; } = [BaseSpells.DoubleSpell, BaseSpells.DamagePlus, BaseSpells.SparkBoltWithTrigger, BaseSpells.BouncingBurst, BaseSpells.SparkBolt];
}
