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
    public void Example_1_sockets_and_a_trigger()
    {
        var wand = Wand(Stats with { Capacity = 3 }, "spark-bolt+damage-plus+trigger/bouncing-burst", "spark-bolt+projectile-plus", "bouncing-burst");

        var casts = Hold(wand, 62);

        Assert.Equal([0L, 18, 31, 61], casts.Select(c => c.Tick));

        // (5 + the Payload's 5) x (100% + 50% + 20%) = 17, and Damage+ reaches the Payload too.
        Assert.Equal(["spark-bolt 13 [bouncing-burst 13]"], casts[0].Fired);
        Assert.Equal(83 * Unit, casts[0].ManaAfter);
        Assert.Equal(18, casts[0].Result.CastDelay);
        Assert.False(casts[0].Result.Recharged);
        Assert.Equal(["spark-bolt", "bouncing-burst"], casts[0].Deck);

        Assert.Equal(["spark-bolt 3", "spark-bolt 3"], casts[1].Fired);
        Assert.Equal(90 * Unit, casts[1].ManaAfter);
        Assert.Equal(13, casts[1].Result.CastDelay);

        Assert.Equal(["bouncing-burst 3"], casts[2].Fired);
        Assert.Equal(95 * Unit, casts[2].ManaAfter);
        Assert.Equal(8, casts[2].Result.CastDelay);
        Assert.True(casts[2].Result.Recharged);
        Assert.Equal(30, casts[2].Result.Wait);

        Assert.Equal(casts[0].Fired, casts[3].Fired);
        Assert.Equal(83 * Unit, casts[3].ManaAfter);
    }

    [Fact]
    public void Example_2_a_wrap()
    {
        var wand = Wand(Stats with { SpellsPerCast = 2 }, "spark-bolt", "spark-bolt", "bouncing-burst");

        var casts = Hold(wand, 47);

        Assert.Equal([0L, 16, 46], casts.Select(c => c.Tick));
        Assert.Equal(["spark-bolt 3", "spark-bolt 3"], casts[0].Fired);
        Assert.Equal(16, casts[0].Result.CastDelay);
        Assert.Equal(["bouncing-burst"], casts[0].Deck);

        // The Bouncing Burst empties the Deck, so the second draw wraps and finds the first Spark Bolt.
        Assert.Equal(["bouncing-burst 3", "spark-bolt 3"], casts[1].Fired);
        Assert.Equal(11, casts[1].Result.CastDelay);
        Assert.True(casts[1].Result.Recharged);
        Assert.Equal(30, casts[1].Result.Wait);

        Assert.Equal(casts[0].Fired, casts[2].Fired);
    }

    [Fact]
    public void Example_3_not_enough_mana()
    {
        var stats = Stats with { Mana = 15, ManaChargeSpeed = 12 };
        var wand = Wand(stats, "spark-bolt+trigger/bouncing-burst", "spark-bolt");

        var casts = Hold(wand, 87);

        Assert.Equal([0L, 13, 43, 56, 86], casts.Select(c => c.Tick));
        Assert.Equal(["spark-bolt 3 [bouncing-burst 3]"], casts[0].Fired);
        Assert.Equal(180, casts[0].ManaAfter);
        Assert.Equal(13, casts[0].Result.CastDelay);
        Assert.False(casts[0].Result.Recharged);

        Assert.Equal(["spark-bolt 3"], casts[1].Fired);
        Assert.Equal(36, casts[1].ManaAfter);
        Assert.True(casts[1].Result.Recharged);
        Assert.Equal(30, casts[1].Result.Wait);

        // 6.6 Mana: the first place costs 12 with its Trigger and Payload, so it fires bare, its Spark Bolt alone for 5.
        Assert.Equal(["spark-bolt 3"], casts[2].Fired);
        Assert.Null(casts[2].Result.Projectiles[0].Payload);
        Assert.Equal(96, casts[2].ManaAfter);
        Assert.False(casts[2].Result.Recharged);

        // 4.2 Mana: the second Spark Bolt costs 5 even bare, so it is skipped, and it was the last of the Deck: the Wand recharges.
        Assert.Empty(casts[3].Fired);
        Assert.Equal(252, casts[3].ManaAfter);
        Assert.True(casts[3].Result.Recharged);
        Assert.Equal(["spark-bolt 3"], casts[4].Fired);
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
    public void A_modifier_changes_only_the_projectile_it_is_socketed_under()
    {
        var wand = Wand(Stats with { SpellsPerCast = 2 }, "spark-bolt+damage-plus", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 13", "spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.Equal(10 + 3 + 5 + 3, cast.CastDelay);
    }

    [Fact]
    public void Mana_multipliers_add_what_each_takes_above_a_hundred_percent()
    {
        var wand = Wand(Stats with { Sockets = 3 }, "spark-bolt+damage-plus+heavy+costly", "spark-bolt+trigger");

        // 300 x (100% + 50% + 50% + 50%) = 750.
        Assert.Equal(750, wand.Cost(0));
        Assert.Equal(360, wand.Cost(1));
        var cast = wand.Cast();
        Assert.Equal(["spark-bolt 23"], cast.Projectiles.Select(Describe));
        Assert.Equal((100 * Unit) - 750, wand.Mana);
    }

    [Fact]
    public void A_mana_multiplier_below_a_hundred_takes_off_down_to_a_tenth_rounding_toward_zero()
    {
        var wand = Wand(Stats with { Sockets = 3 }, "spark-bolt+thrifty", "spark-bolt+thrifty+costly", "spark-bolt*2+thrifty*3", "bouncing-burst+thrifty*2+scatter");

        // 300 x 40%; 300 x (100% - 60% + 50%); -60% x 4 / 2 = -120%, held at a tenth; -60% x 3 / 2 = -90%.
        Assert.Equal(120, wand.Cost(0));
        Assert.Equal(270, wand.Cost(1));
        Assert.Equal(30, wand.Cost(2));
        Assert.Equal(30, wand.Cost(3));
    }

    [Fact]
    public void A_modifier_of_a_higher_rank_adds_half_as_much_again_to_the_cost_for_each_rank()
    {
        var wand = Wand(Stats, "spark-bolt+damage-plus*2", "spark-bolt+projectile-plus*3");

        // 50% x 3 / 2 = 75%; 100% x 4 / 2 = 200%.
        Assert.Equal(300 * 175 / 100, wand.Cost(0));
        Assert.Equal(300 * 3, wand.Cost(1));
    }

    [Fact]
    public void Projectile_plus_fires_another_copy_of_its_projectile_with_its_other_modifiers()
    {
        var wand = Wand(Stats, "bouncing-burst+projectile-plus+damage-plus");

        var cast = wand.Cast();

        Assert.Equal(["bouncing-burst 13", "bouncing-burst 13"], cast.Projectiles.Select(Describe));
        Assert.Equal((100 * Unit) - (300 * 250 / 100), wand.Mana);
    }

    [Fact]
    public void Projectile_plus_doubles_the_payload_too_and_every_copy_carries_all_of_it()
    {
        var wand = Wand(Stats, "spark-bolt+projectile-plus+trigger/bouncing-burst");

        var cast = wand.Cast();

        Assert.Equal(Enumerable.Repeat("spark-bolt 3 [bouncing-burst 3, bouncing-burst 3]", 2), cast.Projectiles.Select(Describe));
        Assert.Same(cast.Projectiles[0].Payload, cast.Projectiles[1].Payload);
    }

    [Fact]
    public void Every_modifier_of_its_place_reaches_the_payload_before_or_after_the_trigger()
    {
        var wand = Wand(Stats with { Sockets = 3 }, "spark-bolt+damage-plus+trigger/bouncing-burst+heavy");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 23 [bouncing-burst 23]"], cast.Projectiles.Select(Describe));
        Assert.Equal(10 + 3 + 5, cast.CastDelay);
    }

    [Fact]
    public void A_trigger_with_an_empty_payload_socket_carries_nothing()
    {
        var empty = Wand(Stats, "spark-bolt+trigger").Cast();

        Assert.Equal(["spark-bolt 3 []"], empty.Projectiles.Select(Describe));
    }

    [Fact]
    public void A_payload_is_paid_with_its_projectile_under_every_multiplier_and_adds_its_recharge_time_but_not_its_cast_delay()
    {
        var wand = Wand(Stats, "spark-bolt+trigger/bouncing-burst", "free-bolt+trigger/slow-bolt");

        Assert.Equal((300 + 300) * 120 / 100, wand.Cost(0));
        var first = wand.Cast();
        Assert.Equal(10 + 3, first.CastDelay);

        var second = wand.Cast();
        Assert.True(second.Recharged);
        Assert.Equal(30 + 7, second.Wait);
    }

    [Fact]
    public void Modifiers_in_a_place_with_no_projectile_do_nothing_and_cost_nothing()
    {
        var wand = Wand(Stats, "-+damage-plus+projectile-plus", "spark-bolt");

        Assert.Equal([1], wand.Deck);
        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.Equal(95 * Unit, wand.Mana);
    }

    [Fact]
    public void A_wrap_leaves_the_hand_where_it_is_and_a_draw_with_nothing_left_fails()
    {
        var wand = Wand(Stats with { SpellsPerCast = 2 }, "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.True(cast.Recharged);
        Assert.Single(wand.Deck);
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
        var wand = Wand(Stats with { SpellsPerCast = 3 }, "spark-bolt+damage-plus", "bouncing-burst", "spark-bolt", "spark-bolt");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 13", "bouncing-burst 3", "spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.False(cast.Recharged);
        Assert.Equal([3], wand.Deck);
    }

    [Fact]
    public void A_negative_cost_adds_mana_at_once_never_past_the_wand_s_mana()
    {
        var wand = Wand(Stats with { Mana = 60, ManaChargeSpeed = 0 }, "dear-bolt", "battery", "dear-bolt");
        wand.Cast();
        Assert.Equal(10 * Unit, wand.Mana);

        wand.Cast();
        Assert.Equal(60 * Unit, wand.Mana);

        var cast = wand.Cast();
        Assert.Equal(["dear-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.Equal(10 * Unit, wand.Mana);
    }

    [Fact]
    public void Recharge_time_modifiers_add_up_until_the_next_recharge()
    {
        var wand = Wand(Stats, "spark-bolt+slow-recharge", "spark-bolt+slow-recharge");

        var first = wand.Cast();
        Assert.Equal(20, wand.PendingRechargeTime);
        var second = wand.Cast();

        Assert.False(first.Recharged);
        Assert.True(second.Recharged);
        Assert.Equal(30 + 20 + 20, second.Wait);
        Assert.Equal(0, wand.PendingRechargeTime);
    }

    [Fact]
    public void Cast_delay_is_at_least_one_tick_and_recharge_time_at_least_none()
    {
        var wand = Wand(Stats, "spark-bolt+fast-recharge");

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
        var bolt = Spell("spark-bolt");
        var wand = new Wand(content.Spells, Stats, [null, bolt, null, bolt], new Rng(1));

        Assert.Equal([1, 3], wand.Deck);
        Assert.Equal(10, wand.Places.Count);
        Assert.Equal(10 * (1 + (2 * global::Wandcrawl.Core.Wands.Wand.MaxSockets)), wand.Slots.Count);
    }

    [Fact]
    public void A_place_the_wand_cannot_pay_for_with_its_modifiers_fires_bare_for_its_projectile_alone()
    {
        var wand = Wand(Stats with { Mana = 8, SpellsPerCast = 2, Sockets = 3 }, "spark-bolt+damage-plus+projectile-plus+trigger/bouncing-burst", "spark-bolt");

        var cast = wand.Cast();

        // (5 + 5) x 270% = 27 is more than 8, so the first fires its Spark Bolt alone, at its own Cast Delay, for 5; the second is skipped.
        Assert.Equal(["spark-bolt 3"], cast.Projectiles.Select(Describe));
        Assert.Null(cast.Projectiles[0].Payload);
        Assert.Equal(3 * Unit, wand.Mana);
        Assert.Equal(10 + 3, cast.CastDelay);
    }

    [Fact]
    public void Multicast_draws_the_next_places_into_its_cast_one_for_each_rank()
    {
        var once = Wand(Stats, "spark-bolt+multicast", "bouncing-burst", "free-bolt", "slow-bolt");
        Assert.Equal(["spark-bolt 3", "bouncing-burst 3"], once.Cast().Projectiles.Select(Describe));
        Assert.Equal([2, 3], once.Deck);

        var twice = Wand(Stats, "spark-bolt+multicast*2", "bouncing-burst", "free-bolt", "slow-bolt");
        Assert.Equal(["spark-bolt 3", "bouncing-burst 3", "free-bolt 3"], twice.Cast().Projectiles.Select(Describe));
    }

    [Fact]
    public void Multicast_draws_a_place_at_most_once_a_cast_so_the_draws_end()
    {
        var wand = Wand(Stats, "spark-bolt+multicast*3", "bouncing-burst+multicast");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 3", "bouncing-burst 3"], cast.Projectiles.Select(Describe));
        Assert.True(cast.Recharged);
    }

    [Fact]
    public void A_projectile_of_a_higher_rank_deals_half_its_damage_more_for_each_rank()
    {
        var wand = Wand(Stats with { SpellsPerCast = 3 }, "spark-bolt*2", "spark-bolt*3+damage-plus", "bouncing-burst*5");

        // 3 x 3 / 2 = 4; 3 x 4 / 2 + 10 = 16; 3 x 6 / 2 = 9.
        Assert.Equal(["spark-bolt 4", "spark-bolt 16", "bouncing-burst 9"], wand.Cast().Projectiles.Select(Describe));
        Assert.Equal(300 * 3 / 2, wand.Cost(1));
    }

    [Fact]
    public void A_wand_holds_at_most_its_capacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Wand(Stats with { Capacity = 1 }, "spark-bolt", "spark-bolt"));
    }
}
