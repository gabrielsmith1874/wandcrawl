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
        var wand = Wand(Stats with { Capacity = 3 }, "spark-bolt+damage-plus+trigger/bouncing-burst", "spark-bolt+double-spell", "bouncing-burst");

        var casts = Hold(wand, 62);

        Assert.Equal([0L, 18, 31, 61], casts.Select(c => c.Tick));

        // (5 + the Payload's 5) x 150% x 120% = 18, and Damage Plus reaches the Payload too.
        Assert.Equal(["spark-bolt 13 [bouncing-burst 13]"], casts[0].Fired);
        Assert.Equal(82 * Unit, casts[0].ManaAfter);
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
        Assert.Equal(82 * Unit, casts[3].ManaAfter);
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

        var casts = Hold(wand, 74);

        Assert.Equal([0L, 13, 43, 73], casts.Select(c => c.Tick));
        Assert.Equal(["spark-bolt 3 [bouncing-burst 3]"], casts[0].Fired);
        Assert.Equal(180, casts[0].ManaAfter);
        Assert.Equal(13, casts[0].Result.CastDelay);
        Assert.False(casts[0].Result.Recharged);

        Assert.Equal(["spark-bolt 3"], casts[1].Fired);
        Assert.Equal(36, casts[1].ManaAfter);
        Assert.True(casts[1].Result.Recharged);
        Assert.Equal(30, casts[1].Result.Wait);

        // 6.6 Mana: the first place costs 12 with its Trigger and Payload, so it is skipped whole and the draw goes on.
        Assert.Equal(["spark-bolt 3"], casts[2].Fired);
        Assert.Equal(96, casts[2].ManaAfter);
        Assert.True(casts[2].Result.Recharged);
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
    public void Mana_multipliers_compound_in_socket_order_rounding_toward_zero()
    {
        var wand = Wand(Stats with { Sockets = 3 }, "spark-bolt+damage-plus+damage-plus+damage-plus", "spark-bolt+trigger");

        // 300 x 150% = 450, x 150% = 675, x 150% = 1012.5, kept as 1012.
        Assert.Equal(1012, wand.Cost(0));
        Assert.Equal(360, wand.Cost(1));
        var cast = wand.Cast();
        Assert.Equal(["spark-bolt 33"], cast.Projectiles.Select(Describe));
        Assert.Equal((100 * Unit) - 1012, wand.Mana);
    }

    [Fact]
    public void Double_spell_fires_another_copy_of_its_projectile_with_its_other_modifiers()
    {
        var wand = Wand(Stats, "bouncing-burst+double-spell+damage-plus");

        var cast = wand.Cast();

        Assert.Equal(["bouncing-burst 13", "bouncing-burst 13"], cast.Projectiles.Select(Describe));
        Assert.Equal((100 * Unit) - (300 * 2 * 3 / 2), wand.Mana);
    }

    [Fact]
    public void Double_spell_doubles_the_payload_too_and_every_copy_carries_all_of_it()
    {
        var wand = Wand(Stats, "spark-bolt+double-spell+trigger/bouncing-burst");

        var cast = wand.Cast();

        Assert.Equal(Enumerable.Repeat("spark-bolt 3 [bouncing-burst 3, bouncing-burst 3]", 2), cast.Projectiles.Select(Describe));
        Assert.Same(cast.Projectiles[0].Payload, cast.Projectiles[1].Payload);
    }

    [Fact]
    public void Every_modifier_of_its_place_reaches_the_payload_before_or_after_the_trigger()
    {
        var wand = Wand(Stats with { Sockets = 3 }, "spark-bolt+damage-plus+trigger/bouncing-burst+damage-plus");

        var cast = wand.Cast();

        Assert.Equal(["spark-bolt 23 [bouncing-burst 23]"], cast.Projectiles.Select(Describe));
        Assert.Equal(10 + 3 + 5 + 5, cast.CastDelay);
    }

    [Fact]
    public void Two_triggers_on_a_projectile_carry_both_payloads_and_an_empty_one_carries_nothing()
    {
        var both = Wand(Stats, "spark-bolt+trigger/bouncing-burst+trigger/spark-bolt").Cast();
        var empty = Wand(Stats, "spark-bolt+trigger").Cast();

        Assert.Equal(["spark-bolt 3 [bouncing-burst 3, spark-bolt 3]"], both.Projectiles.Select(Describe));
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
        var wand = Wand(Stats, "-+damage-plus+double-spell", "spark-bolt");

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
        Assert.Equal(10 * (1 + (2 * 2)), wand.Slots.Count);
    }

    [Fact]
    public void A_wand_holds_at_most_its_capacity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Wand(Stats with { Capacity = 1 }, "spark-bolt", "spark-bolt"));
    }
}
