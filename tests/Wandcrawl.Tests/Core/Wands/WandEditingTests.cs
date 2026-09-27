using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Wands;
using static Wandcrawl.Tests.Core.Wands.ExampleSpells;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>Changing a Wand's Spells: a Spell found goes where it fits, places and Sockets swap, two of a Modifier combine, a Spell is dropped.</summary>
public class WandEditingTests
{
    private static string[] Spelled(Wand wand) => [.. BaseSpells.Spell(Loaded.Spells, wand).Select(p => p.Replace(Id + ":", "", StringComparison.Ordinal))];

    private static string[] DeckNames(Wand wand) => [.. wand.Deck.Select(p => Name(wand.Places[p]!.Value))];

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
    public void A_projectile_found_goes_into_the_first_free_place()
    {
        var wand = Wand(Stats with { Capacity = 4 }, "spark-bolt", "-", "-", "bouncing-burst");

        var slot = wand.Put(Spell("free-bolt"));

        Assert.Equal(1, slot);
        Assert.Equal(["spark-bolt", "free-bolt", "-", "bouncing-burst"], Spelled(wand));
        Assert.Equal(["spark-bolt", "free-bolt", "bouncing-burst"], DeckNames(wand));
        AssertWhole(wand);
    }

    [Fact]
    public void A_modifier_found_goes_into_the_first_free_socket_of_a_projectile_then_of_any_place()
    {
        var wand = Wand(Stats with { Capacity = 3, Sockets = 1 }, "-", "spark-bolt+damage-plus", "spark-bolt");

        Assert.Equal(wand.SocketSlot(2, 0), wand.Put(Spell("trigger")));
        Assert.Equal(wand.SocketSlot(0, 0), wand.Put(Spell("scatter")));
        Assert.Equal(["-+scatter", "spark-bolt+damage-plus", "spark-bolt+trigger"], Spelled(wand));
        Assert.False(wand.HasRoomFor(Spell("damage-plus")));
        Assert.True(wand.HasRoomFor(Spell("free-bolt")));
    }

    [Fact]
    public void A_wand_with_no_room_takes_no_spell_and_is_unchanged()
    {
        var wand = Wand(Stats with { Capacity = 1, Sockets = 1 }, "spark-bolt+damage-plus");
        wand.Step(held: true);
        var before = Hash(wand);

        Assert.Equal(-1, wand.Put(Spell("free-bolt")));
        Assert.Equal(-1, wand.Put(Spell("trigger")));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void Swapping_places_carries_each_projectile_s_modifiers_and_payloads_with_it()
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus", "bouncing-burst+trigger/spark-bolt");

        Assert.True(wand.Swap(0, 1));

        Assert.Equal(["bouncing-burst+trigger/spark-bolt", "spark-bolt+damage-plus"], Spelled(wand));
        Assert.Equal("bouncing-burst 3 [spark-bolt 3]", Describe(Assert.Single(wand.Cast().Projectiles)));
    }

    [Fact]
    public void A_projectile_moved_to_an_empty_place_swaps_modifiers_with_it()
    {
        var wand = Wand(Stats with { Capacity = 4 }, "spark-bolt+damage-plus", "-", "-", "-+scatter");

        wand.Swap(0, 3);

        Assert.Equal(["-+scatter", "-", "-", "spark-bolt+damage-plus"], Spelled(wand));
        Assert.Equal(["spark-bolt"], DeckNames(wand));
        AssertWhole(wand);
    }

    [Fact]
    public void Sockets_swap_with_their_payloads_and_a_projectile_moves_into_a_payload()
    {
        var wand = Wand(Stats, "spark-bolt+trigger/bouncing-burst", "free-bolt+damage-plus");

        Assert.True(wand.Swap(wand.SocketSlot(0, 0), wand.SocketSlot(1, 1)));
        Assert.Equal(["spark-bolt", "free-bolt+damage-plus+trigger/bouncing-burst"], Spelled(wand));

        Assert.True(wand.Swap(0, wand.PayloadSlot(1, 1)));
        Assert.Equal(["bouncing-burst", "free-bolt+damage-plus+trigger/spark-bolt"], Spelled(wand));
    }

    [Theory]
    [InlineData("place-to-socket")]
    [InlineData("socket-to-place")]
    [InlineData("closed-payload")]
    [InlineData("modifier-to-payload")]
    public void A_swap_where_a_spell_would_not_fit_changes_nothing(string swap)
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus", "free-bolt+trigger");
        var before = Hash(wand);

        var (a, b) = swap switch
        {
            "place-to-socket" => (0, wand.SocketSlot(1, 1)),
            "socket-to-place" => (wand.SocketSlot(0, 0), 2),
            "closed-payload" => (0, wand.PayloadSlot(0, 0)),
            _ => (wand.SocketSlot(0, 0), wand.PayloadSlot(1, 0)),
        };

        Assert.False(wand.Swap(a, b));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void Taking_a_projectile_leaves_its_modifiers_and_taking_a_trigger_takes_its_payload()
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus", "free-bolt+trigger/bouncing-burst");

        Assert.Equal(["spark-bolt"], wand.Take(0).Select(Name));
        Assert.Equal(["trigger", "bouncing-burst"], wand.Take(wand.SocketSlot(1, 0)).Select(Name));

        Assert.Equal(["-+damage-plus", "free-bolt"], Spelled(wand));
        Assert.Equal(["free-bolt"], DeckNames(wand));
        Assert.Empty(wand.Take(0));
        AssertWhole(wand);
    }

    [Fact]
    public void An_edit_in_the_middle_of_a_round_fills_the_deck_again_and_keeps_mana_and_the_wait()
    {
        var wand = Wand(Stats, "spark-bolt", "bouncing-burst", "spark-bolt", "free-bolt");
        wand.Step(held: true);
        wand.Step(held: false);
        var (mana, wait) = (wand.Mana, wand.Wait);
        Assert.Equal(3, wand.Deck.Count);

        wand.Swap(1, 3);

        Assert.Equal(["spark-bolt", "free-bolt", "spark-bolt", "bouncing-burst"], DeckNames(wand));
        Assert.Empty(wand.Discard);
        Assert.Equal((mana, wait), (wand.Mana, wand.Wait));
        AssertWhole(wand);
    }

    [Fact]
    public void Swapping_a_slot_with_itself_or_two_empty_places_changes_nothing()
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
            var wand = Seeded(Stats with { Shuffle = true }, 3, "spark-bolt", "bouncing-burst", "free-bolt", "dear-bolt", "slow-bolt");
            wand.Swap(0, 4);
            return DeckNames(wand);
        }

        Assert.Equal(Edited(), Edited());
    }

    [Theory]
    [InlineData("spark-bolt+projectile-plus+projectile-plus")]
    [InlineData("spark-bolt+projectile-plus-plus+projectile-plus")]
    [InlineData("spark-bolt+trigger+trigger")]
    public void A_projectile_holds_no_two_modifiers_of_one_family(string place)
    {
        Assert.ThrowsAny<ArgumentException>(() => Wand(Stats, place));
    }

    [Fact]
    public void A_modifier_found_passes_over_a_projectile_that_holds_its_family()
    {
        var wand = Wand(Stats with { Capacity = 3 }, "spark-bolt+projectile-plus-plus", "free-bolt");

        Assert.Equal(wand.SocketSlot(1, 0), wand.Put(Spell("projectile-plus")));
        Assert.Equal(wand.SocketSlot(2, 0), wand.Put(Spell("projectile-plus")));
        Assert.False(wand.HasRoomFor(Spell("projectile-plus")));
        Assert.True(wand.HasRoomFor(Spell("damage-plus")));
    }

    [Fact]
    public void A_modifier_moves_between_the_sockets_of_its_own_projectile()
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus");

        Assert.True(wand.Swap(wand.SocketSlot(0, 0), wand.SocketSlot(0, 1)));

        Assert.Null(wand.Slots[wand.SocketSlot(0, 0)]);
        Assert.Equal(Spell("damage-plus"), wand.Slots[wand.SocketSlot(0, 1)]);
    }

    [Fact]
    public void A_swap_that_would_put_two_of_a_family_under_one_projectile_changes_nothing()
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus+scatter", "free-bolt+damage-plus");
        var before = Hash(wand);

        Assert.False(wand.Swap(wand.SocketSlot(0, 1), wand.SocketSlot(1, 0)));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void Two_of_a_modifier_combine_into_its_stronger_form_freeing_a_socket()
    {
        var wand = Wand(Stats, "spark-bolt+projectile-plus", "free-bolt+projectile-plus");

        Assert.True(wand.Combine(wand.SocketSlot(0, 0), wand.SocketSlot(1, 0)));

        Assert.Equal(["spark-bolt", "free-bolt+projectile-plus-plus"], Spelled(wand));
        AssertWhole(wand);
        wand.Cast();
        Assert.Equal(["free-bolt 3", "free-bolt 3", "free-bolt 3"], wand.Cast().Projectiles.Select(Describe));
    }

    [Theory]
    [InlineData("into-another-family")]
    [InlineData("into-a-projectile")]
    [InlineData("into-nothing")]
    public void A_modifier_never_combines_into_what_is_not_a_modifier_of_its_family(string name)
    {
        var wand = Wand(Stats, $"spark-bolt+{name}", $"free-bolt+{name}");
        var before = Hash(wand);

        Assert.False(wand.Combine(wand.SocketSlot(0, 0), wand.SocketSlot(1, 0)));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void A_trigger_never_combines_so_no_payload_is_left_behind()
    {
        var wand = Wand(Stats, "spark-bolt+twin-trigger/bouncing-burst", "free-bolt+twin-trigger");
        var before = Hash(wand);

        Assert.False(wand.Combine(wand.SocketSlot(0, 0), wand.SocketSlot(1, 0)));
        Assert.Equal(before, Hash(wand));
    }

    [Theory]
    [InlineData("different")]
    [InlineData("stronger")]
    [InlineData("itself")]
    [InlineData("places")]
    public void Spells_that_do_not_combine_are_left_as_they_were(string pair)
    {
        var wand = Wand(Stats, "spark-bolt+projectile-plus+damage-plus", "free-bolt+projectile-plus-plus", "spark-bolt+projectile-plus-plus");
        var before = Hash(wand);

        var (from, to) = pair switch
        {
            "different" => (wand.SocketSlot(0, 0), wand.SocketSlot(0, 1)),
            "stronger" => (wand.SocketSlot(1, 0), wand.SocketSlot(2, 0)),
            "itself" => (wand.SocketSlot(0, 0), wand.SocketSlot(0, 0)),
            _ => (0, 2),
        };

        Assert.False(wand.Combine(from, to));
        Assert.Equal(before, Hash(wand));
    }
}
