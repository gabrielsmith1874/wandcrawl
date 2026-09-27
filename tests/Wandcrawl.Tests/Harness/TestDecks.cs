using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Harness;

/// <summary>Decks of base Spells for tests that need more than the two Spark Bolts the Wizard starts with.</summary>
public static class TestDecks
{
    /// <summary>Every base Spell kind in five places: a Double Spell driving Damage Plus on a Spark Bolt and a Trigger on a second, the Trigger's Payload draw finding nothing left.</summary>
    public static IReadOnlyList<string> Fighting { get; } = [BaseSpells.DoubleSpell, BaseSpells.DamagePlus, BaseSpells.SparkBolt, BaseSpells.Trigger, BaseSpells.SparkBolt];
}
