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
    [InlineData("projectiles")]
    public void Spells_that_do_not_combine_are_left_as_they_were(string pair)
    {
        var wand = Wand(Stats, "spark-bolt+projectile-plus+damage-plus", "free-bolt+projectile-plus-plus", "spark-bolt+projectile-plus-plus");
        var before = Hash(wand);

        var (from, to) = pair switch
        {
            "different" => (wand.SocketSlot(0, 0), wand.SocketSlot(0, 1)),
            "stronger" => (wand.SocketSlot(1, 0), wand.SocketSlot(2, 0)),
            "itself" => (wand.SocketSlot(0, 0), wand.SocketSlot(0, 0)),
            _ => (0, 1),
        };

        Assert.False(wand.Combine(from, to));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void Two_of_a_projectile_combine_growing_the_place_put_on_by_a_socket()
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus", "free-bolt", "spark-bolt+scatter+projectile-plus");

        Assert.True(wand.Combine(0, 2));

        Assert.Equal(["-+damage-plus", "free-bolt", "spark-bolt*1+scatter+projectile-plus"], Spelled(wand));
        Assert.Equal(3, wand.SocketsOf(2));
        Assert.Equal(2, wand.SocketsOf(0));
        Assert.True(wand.IsOpen(wand.SocketSlot(2, 2)));
        Assert.Equal(["free-bolt", "spark-bolt"], DeckNames(wand));
        AssertWhole(wand);
    }

    [Fact]
    public void A_place_grows_by_at_most_two_sockets_then_two_of_its_projectile_swap()
    {
        var wand = Wand(Stats, "spark-bolt", "spark-bolt", "spark-bolt*2+damage-plus", "spark-bolt+scatter");

        Assert.True(wand.Combine(0, 1));
        var before = Hash(wand);

        Assert.False(wand.Combine(3, 2));
        Assert.Equal(before, Hash(wand));
        Assert.True(wand.Swap(3, 2));
        Assert.Equal(["-", "spark-bolt*1", "spark-bolt+scatter", "spark-bolt*2+damage-plus"], Spelled(wand));
    }

    [Fact]
    public void The_place_a_projectile_combines_from_keeps_what_it_grew_by()
    {
        var wand = Wand(Stats, "spark-bolt*2+scatter+damage-plus+projectile-plus", "spark-bolt");

        Assert.True(wand.Combine(0, 1));

        Assert.Equal(["-*2+scatter+damage-plus+projectile-plus", "spark-bolt*1"], Spelled(wand));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void A_wand_is_refused_a_place_grown_by_other_than_0_to_2_sockets(int grown)
    {
        Assert.ThrowsAny<ArgumentException>(() => new Wandcrawl.Core.Wands.Wand(Loaded.Spells, Stats, [Spell("spark-bolt")], new Rng(1), [grown]));
    }

    [Fact]
    public void A_projectile_in_a_payload_socket_combines_into_a_place()
    {
        var wand = Wand(Stats, "spark-bolt", "free-bolt+trigger/spark-bolt");

        Assert.True(wand.Combine(wand.PayloadSlot(1, 0), 0));

        Assert.Equal(["spark-bolt*1", "free-bolt+trigger"], Spelled(wand));
    }

    [Fact]
    public void A_projectile_never_combines_into_a_payload_socket()
    {
        var wand = Wand(Stats, "spark-bolt", "free-bolt+trigger/spark-bolt");
        var before = Hash(wand);

        Assert.False(wand.Combine(0, wand.PayloadSlot(1, 0)));
        Assert.Equal(before, Hash(wand));
    }

    [Fact]
    public void A_grown_socket_supports_its_projectile_and_its_payload_like_any_other()
    {
        var wand = Wand(Stats, "spark-bolt*2+scatter+projectile-plus+trigger/free-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3 [free-bolt 3, free-bolt 3]", "spark-bolt 3 [free-bolt 3, free-bolt 3]"], cast.Projectiles.Select(Describe));
        Assert.Equal(5 * Wandcrawl.Core.Wands.Wand.ManaUnit * 200 / 100 * 120 / 100, wand.Cost(0));
    }

    [Fact]
    public void Grown_sockets_move_with_their_place_and_stay_when_its_projectile_is_taken()
    {
        var wand = Wand(Stats with { Capacity = 3 }, "spark-bolt*1+scatter+damage-plus+projectile-plus", "free-bolt");

        Assert.True(wand.Swap(0, 1));
        Assert.Equal(["free-bolt", "spark-bolt*1+scatter+damage-plus+projectile-plus"], Spelled(wand));

        Assert.Equal(["spark-bolt"], wand.Take(1).Select(Name));
        Assert.Equal(["free-bolt", "-*1+scatter+damage-plus+projectile-plus"], Spelled(wand));
        Assert.Equal(3, wand.SocketsOf(1));
    }

    [Fact]
    public void A_socket_not_grown_holds_nothing()
    {
        var wand = Wand(Stats with { Capacity = 3 }, "spark-bolt+scatter+damage-plus", "free-bolt*1+projectile-plus");
        var before = Hash(wand);

        Assert.False(wand.IsOpen(wand.SocketSlot(0, 2)));
        Assert.False(wand.Fits(wand.SocketSlot(0, 2), Spell("projectile-plus")));
        Assert.False(wand.Swap(wand.SocketSlot(1, 0), wand.SocketSlot(0, 2)));
        Assert.Equal(before, Hash(wand));
        Assert.Equal(wand.SocketSlot(1, 1), wand.Put(Spell("heavy")));
        Assert.Equal(wand.SocketSlot(1, 2), wand.Put(Spell("costly")));
    }

    [Fact]
    public void How_far_each_place_has_grown_is_part_of_the_wand_s_state()
    {
        Assert.NotEqual(Hash(Wand(Stats, "spark-bolt")), Hash(Wand(Stats, "spark-bolt*1")));
    }
}
