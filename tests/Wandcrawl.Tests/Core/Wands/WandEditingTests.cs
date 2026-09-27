using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Wands;
using static Wandcrawl.Tests.Core.Wands.ExampleSpells;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>Changing a Wand's Spells: a Spell found goes into its free Capacity, places swap, a Spell is dropped.</summary>
public class WandEditingTests
{
    private static string?[] Places(Wand wand) => [.. wand.Places.Select(p => p is { } id ? Name(id) : null)];

    private static string[] DeckNames(Wand wand) => [.. wand.Deck.Select(p => Name(wand.Places[p]!.Value))];

    private static SpellId Spell(string name) => Loaded.Spells.HandleOf(new(Id, name));

    private static ulong Hash(Wand wand)
    {
        var hasher = new StateHasher();
        wand.AddTo(hasher);
        return hasher.Value;
    }

    /// <summary>Every filled place is in exactly one of the Deck, Hand and Discard, and they hold nothing else.</summary>
    private static void AssertWhole(Wand wand)
    {
        var piles = wand.Deck.Concat(wand.Hand).Concat(wand.Discard).Order().ToArray();
        var filled = Enumerable.Range(0, wand.Places.Count).Where(i => wand.Places[i] is not null).ToArray();
        Assert.Equal(filled, piles);
    }

    [Fact]
    public void A_spell_found_goes_into_the_first_free_place()
    {
        var wand = Seeded(Stats with { Capacity = 4 }, 1, "spark-bolt", "damage-plus");
        wand.Swap(1, 3);

        var place = wand.Put(Spell("trigger"));

        Assert.Equal(1, place);
        Assert.Equal(["spark-bolt", "trigger", null, "damage-plus"], Places(wand));
        Assert.Equal(["spark-bolt", "trigger", "damage-plus"], DeckNames(wand));
        AssertWhole(wand);
    }

    [Fact]
    public void A_full_wand_takes_no_spell_and_is_unchanged()
    {
        var wand = Seeded(Stats with { Capacity = 2 }, 1, "spark-bolt", "damage-plus");
        wand.Step(held: true);
        var before = Hash(wand);

        Assert.True(wand.IsFull);
        Assert.Equal(-1, wand.Put(Spell("trigger")));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void Swapping_places_changes_the_wand_order_the_next_cast_draws_in()
    {
        var wand = Wand(Stats, "spark-bolt", "bouncing-burst", "trigger");

        wand.Swap(0, 2);

        Assert.Equal(["trigger", "bouncing-burst", "spark-bolt"], Places(wand)[..3]);
        var cast = wand.Step(held: true)!;
        Assert.Equal("bouncing-burst 3 [spark-bolt 3]", Describe(Assert.Single(cast.Projectiles)));
    }

    [Fact]
    public void A_spell_swapped_into_an_empty_place_leaves_its_own_empty()
    {
        var wand = Wand(Stats with { Capacity = 4 }, "spark-bolt", "trigger");

        wand.Swap(0, 3);

        Assert.Equal([null, "trigger", null, "spark-bolt"], Places(wand));
        Assert.Equal(["trigger", "spark-bolt"], DeckNames(wand));
        AssertWhole(wand);
    }

    [Fact]
    public void A_dropped_spell_leaves_the_wand_and_its_deck()
    {
        var wand = Wand(Stats, "spark-bolt", "damage-plus", "trigger");

        var taken = wand.Take(1);

        Assert.Equal("damage-plus", Name(taken!.Value));
        Assert.Equal(["spark-bolt", null, "trigger"], Places(wand)[..3]);
        Assert.Equal(["spark-bolt", "trigger"], DeckNames(wand));
        Assert.Null(wand.Take(1));
        AssertWhole(wand);
    }

    [Fact]
    public void An_edit_in_the_middle_of_a_round_fills_the_deck_again_and_keeps_mana_and_the_wait()
    {
        var wand = Wand(Stats, "spark-bolt", "bouncing-burst", "spark-bolt", "trigger");
        wand.Step(held: true);
        wand.Step(held: false);
        var (mana, wait) = (wand.Mana, wand.Wait);
        Assert.Equal(3, wand.Deck.Count);

        wand.Swap(1, 3);

        Assert.Equal(["spark-bolt", "trigger", "spark-bolt", "bouncing-burst"], DeckNames(wand));
        Assert.Empty(wand.Discard);
        Assert.Equal((mana, wait), (wand.Mana, wand.Wait));
        AssertWhole(wand);
    }

    [Fact]
    public void Swapping_a_place_with_itself_or_two_empty_places_changes_nothing()
    {
        var wand = Wand(Stats, "spark-bolt", "bouncing-burst");
        wand.Step(held: true);
        var before = Hash(wand);

        wand.Swap(1, 1);
        wand.Swap(5, 6);

        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void A_shuffle_wand_edited_orders_its_deck_from_its_own_stream_alike_every_run()
    {
        string[] Edited()
        {
            var wand = Seeded(Stats with { Shuffle = true }, 3, "spark-bolt", "bouncing-burst", "trigger", "damage-plus", "free-bolt");
            wand.Swap(0, 4);
            return DeckNames(wand);
        }

        Assert.Equal(Edited(), Edited());
    }
}
