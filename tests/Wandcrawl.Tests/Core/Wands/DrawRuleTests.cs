using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Wands;
using static Wandcrawl.Tests.Core.Wands.ExampleSpells;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>The draw rule of docs/design/vision.md: its worked examples cast by cast, then each step and decided case.</summary>
public class DrawRuleTests
{
    private const int Unit = global::Wandcrawl.Core.Wands.Wand.ManaUnit;

    private sealed record Cast(long Tick, CastResult Result, int ManaAfter, string[] Deck)
    {
        public string[] Fired => [.. Result.Projectiles.Select(Describe)];
    }

    /// <summary>Holds the cast input for <paramref name="ticks"/> ticks and gives every cast.</summary>
    private static List<Cast> Hold(Wand wand, int ticks)
    {
        var casts = new List<Cast>();
        for (var tick = 0; tick < ticks; tick++)
        {
            if (wand.Step(held: true) is { } result)
            {
                casts.Add(new Cast(tick, result, wand.Mana, [.. wand.Deck.Select(p => Name(wand.Places[p]!.Value))]));
            }
        }

        return casts;
    }

    [Fact]
    public void Example_1_a_multicast_a_modifier_and_a_trigger()
    {
        var wand = Wand(Stats, "double-spell", "damage-plus", "spark-bolt", "trigger", "spark-bolt", "bouncing-burst", "spark-bolt");

        var casts = Hold(wand, 103);

        var first = casts[0];
        Assert.Equal(0, first.Tick);
        Assert.Equal(["spark-bolt 13 [bouncing-burst 3]", "spark-bolt 13 [bouncing-burst 3]"], first.Fired);
        Assert.All(first.Result.Projectiles, p => Assert.Equal(0, p.Offset));
        Assert.Equal(70 * Unit, first.ManaAfter);
        Assert.Equal(21, first.Result.CastDelay);
        Assert.False(first.Result.Recharged);
        Assert.Equal(["spark-bolt"], first.Deck);

        var second = casts[1];
        Assert.Equal(21, second.Tick);
        Assert.Equal(["spark-bolt 3"], second.Fired);
        Assert.Equal(86 * Unit, second.ManaAfter);
        Assert.Equal(13, second.Result.CastDelay);
        Assert.True(second.Result.Recharged);
        Assert.Equal(30, second.Result.Wait);
        Assert.Equal(7, second.Deck.Length);

        var third = casts[2];
        Assert.Equal(51, third.Tick);
        Assert.Equal(first.Fired, third.Fired);
        Assert.Equal(70 * Unit, third.ManaAfter);

        // Twice every 51 ticks.
        Assert.Equal([0L, 21, 51, 72, 102], casts.Select(c => c.Tick));
    }

    [Fact]
    public void Example_2_a_wrap()
    {
        var wand = Wand(Stats, "spark-bolt", "spark-bolt", "double-spell");

        var casts = Hold(wand, 57);

        Assert.Equal([0L, 13, 26, 56], casts.Select(c => c.Tick));
        Assert.Equal(["spark-bolt 3"], casts[0].Fired);
        Assert.Equal(["spark-bolt", "double-spell"], casts[0].Deck);
        Assert.Equal(["spark-bolt 3"], casts[1].Fired);
        Assert.Equal(["spark-bolt 3", "spark-bolt 3"], casts[2].Fired);
        Assert.Equal(16, casts[2].Result.CastDelay);
        Assert.True(casts[2].Result.Recharged);
        Assert.Equal(30, casts[2].Result.Wait);

        // The Deck is whole again from the top.
        Assert.Equal(["spark-bolt 3"], casts[3].Fired);
        Assert.Equal(["spark-bolt", "double-spell"], casts[3].Deck);
    }

    [Fact]
    public void Example_3_not_enough_mana()
    {
        var stats = Stats with { Mana = 15, ManaChargeSpeed = 12 };
        var wand = Wand(stats, "trigger", "spark-bolt", "bouncing-burst");

        var casts = Hold(wand, 74);

        Assert.Equal([0L, 30, 43, 73], casts.Select(c => c.Tick));
        Assert.Equal(["spark-bolt 3 []"], casts[0].Fired);
        Assert.Equal(0, casts[0].ManaAfter);
        Assert.Equal(13, casts[0].Result.CastDelay);
        Assert.True(casts[0].Result.Recharged);
        Assert.Equal(30, casts[0].Result.Wait);

        Assert.Equal(["spark-bolt 3"], casts[1].Fired);
        Assert.Equal(1 * Unit, casts[1].ManaAfter);
        Assert.Equal(13, casts[1].Result.CastDelay);
        Assert.False(casts[1].Result.Recharged);
        Assert.Equal(["bouncing-burst"], casts[1].Deck);

        // 3.6 Mana: the Bouncing Burst is skipped, the last of the Deck, so nothing fires and the Wand recharges.
        Assert.Empty(casts[2].Fired);
        Assert.Equal(216, casts[2].ManaAfter);
        Assert.True(casts[2].Result.Recharged);
        Assert.Equal(30, casts[2].Result.Wait);
        Assert.Equal(["trigger", "spark-bolt", "bouncing-burst"], casts[2].Deck);
    }

    [Fact]
    public void A_cast_starts_only_while_held_and_waits_charge_either_way()
    {
        var wand = Wand(Stats with { ManaChargeSpeed = 6 }, "spark-bolt", "spark-bolt", "spark-bolt");
        wand.Cast();
        var spent = wand.Mana;

        for (var i = 0; i < 12; i++)
        {
            Assert.Null(wand.Step(held: false));
        }

        Assert.Equal(spent + (12 * 6), wand.Mana);
        Assert.Equal(1, wand.Wait);
        Assert.Null(wand.Step(held: false));
        Assert.Equal(0, wand.Wait);
        Assert.NotNull(wand.Step(held: true));
    }

    [Fact]
    public void Modifiers_reach_every_projectile_of_their_group_drawn_before_or_after_them()
    {
        var wand = Wand(Stats, "double-spell", "spark-bolt", "damage-plus", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 13", "spark-bolt 13"], cast.Projectiles.Select(Describe));
    }

    [Fact]
    public void A_trigger_gives_every_projectile_of_its_group_the_one_payload_it_draws()
    {
        var wand = Wand(Stats, "double-spell", "spark-bolt", "trigger", "bouncing-burst", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3 [spark-bolt 3]", "bouncing-burst 3 [spark-bolt 3]"], cast.Projectiles.Select(Describe));
        Assert.Equal(75 * Unit, wand.Mana);
    }

    [Fact]
    public void A_second_trigger_in_a_group_draws_into_the_same_payload()
    {
        var wand = Wand(Stats, "double-spell", "trigger", "spark-bolt", "bouncing-burst", "trigger", "spark-bolt", "bouncing-burst");

        var cast = wand.Cast();

        Assert.Equal(Enumerable.Repeat("spark-bolt 3 [bouncing-burst 3, bouncing-burst 3]", 2), cast.Projectiles.Select(Describe));
    }

    [Fact]
    public void A_trigger_whose_group_fires_nothing_is_still_paid_for()
    {
        var wand = Wand(Stats with { Mana = 12 }, "trigger", "spark-bolt");

        var cast = wand.Cast();

        Assert.Empty(cast.Projectiles);
        Assert.Equal(2 * Unit, wand.Mana);
        Assert.True(cast.Recharged);
    }

    [Fact]
    public void A_payload_keeps_its_own_modifiers_and_nests_to_any_depth()
    {
        var wand = Wand(Stats, "trigger", "spark-bolt", "damage-plus", "trigger", "spark-bolt", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3 [spark-bolt 13 [spark-bolt 3]]"], cast.Projectiles.Select(Describe));

        // Only the main group counts toward the Cast Delay.
        Assert.Equal(10 + 3, cast.CastDelay);
    }

    [Fact]
    public void A_wrap_leaves_the_hand_where_it_is_and_a_draw_with_nothing_left_fails()
    {
        var wand = Wand(Stats, "double-spell", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.True(cast.Recharged);
        Assert.Equal(2, wand.Deck.Count);
    }

    [Fact]
    public void Skipping_draws_on_in_place_of_the_skipped_spell()
    {
        var wand = Wand(Stats with { Mana = 40 }, "dear-bolt", "spark-bolt", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.Equal(35 * Unit, wand.Mana);
        Assert.Equal([0, 1], wand.Discard);
        Assert.Equal([2], wand.Deck);
    }

    [Fact]
    public void A_cast_may_wrap_more_than_once_and_always_ends()
    {
        var wand = Wand(Stats with { Mana = 1, SpellsPerCast = 5 }, "dear-bolt", "spark-bolt");

        var cast = wand.Cast();

        Assert.Empty(cast.Projectiles);
        Assert.True(cast.Recharged);
        Assert.Equal(10, cast.CastDelay);
        Assert.Equal(1 * Unit, wand.Mana);
    }

    [Fact]
    public void Each_of_spells_per_cast_draws_leaves_together()
    {
        var wand = Wand(Stats with { SpellsPerCast = 3 }, "spark-bolt", "damage-plus", "bouncing-burst", "spark-bolt", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 13", "bouncing-burst 13", "spark-bolt 13"], cast.Projectiles.Select(Describe));
        Assert.False(cast.Recharged);
        Assert.Equal([4], wand.Deck);
    }

    [Fact]
    public void A_negative_cost_adds_mana_at_once_never_past_the_wand_s_mana()
    {
        var wand = Wand(Stats with { Mana = 60, ManaChargeSpeed = 0 }, "dear-bolt", "battery", "dear-bolt");
        wand.Cast();
        Assert.Equal(10 * Unit, wand.Mana);

        // The Battery lifts 10 Mana to 60 at once, so the Dear Bolt it draws is paid.
        var cast = wand.Cast();

        Assert.Equal(["dear-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.Equal(10 * Unit, wand.Mana);

        var full = Wand(Stats with { Mana = 60, ManaChargeSpeed = 0 }, "battery", "free-bolt");
        full.Cast();
        Assert.Equal(60 * Unit, full.Mana);
    }

    [Fact]
    public void Recharge_time_modifiers_add_up_until_the_next_recharge_and_count_from_payloads()
    {
        var wand = Wand(Stats, "slow-recharge", "spark-bolt", "trigger", "spark-bolt", "slow-recharge", "spark-bolt");

        var first = wand.Cast();
        Assert.Equal(20, wand.PendingRechargeTime);
        var second = wand.Cast();
        Assert.Equal(0, wand.PendingRechargeTime);
        var third = wand.Cast();

        Assert.False(first.Recharged);
        Assert.True(second.Recharged);
        Assert.Equal(30 + 20 + 20, second.Wait);
        Assert.Equal(first.Projectiles.Select(Describe), third.Projectiles.Select(Describe));
    }

    [Fact]
    public void Cast_delay_is_at_least_one_tick_and_recharge_time_at_least_none()
    {
        var wand = Wand(Stats, "fast-recharge", "spark-bolt");

        var cast = wand.Cast();

        Assert.True(cast.Recharged);
        Assert.Equal(1, cast.CastDelay);
        Assert.Equal(1, cast.Wait);
    }

    [Fact]
    public void A_cast_that_fires_nothing_still_waits_its_cast_delay()
    {
        var wand = Wand(Stats with { Mana = 1 }, "spark-bolt", "spark-bolt");

        var cast = wand.Cast();

        Assert.Empty(cast.Projectiles);
        Assert.Equal(10, cast.CastDelay);
        Assert.True(cast.Recharged);
        Assert.Equal(30, cast.Wait);
        Assert.Equal([0, 1], wand.Deck);
    }

    [Fact]
    public void Empty_places_are_not_in_the_deck()
    {
        var content = Loaded;
        var bolt = content.Spells.HandleOf(new("examples", "spark-bolt"));
        var wand = new Wand(content.Spells, Stats, [null, bolt, null, bolt], new Rng(1));

        Assert.Equal([1, 3], wand.Deck);
        Assert.Equal(10, wand.Places.Count);
    }

    [Fact]
    public void A_wand_holds_at_most_its_capacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Wand(Stats with { Capacity = 1 }, "spark-bolt", "spark-bolt"));
    }
}
