using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Wands;
using static Wandcrawl.Tests.Core.Wands.ExampleSpells;

namespace Wandcrawl.Tests.Core.Wands;

public class ShuffleAndSpreadTests
{
    private static readonly string[] Spells = ["spark-bolt", "trigger", "bouncing-burst", "free-bolt", "dear-bolt", "damage-plus", "double-spell"];

    private static ulong Hash(Wand wand)
    {
        var hasher = new StateHasher();
        wand.AddTo(hasher);
        return hasher.Value;
    }

    [Fact]
    public void A_shuffle_wand_orders_its_deck_at_random_when_equipped_and_on_every_recharge()
    {
        var stats = Stats with { Shuffle = true, Mana = 1000, ManaChargeSpeed = 1000 };
        var orders = Enumerable.Range(0, 20).Select(seed => string.Join(",", Seeded(stats, (ulong)seed, Spells).Deck)).ToList();

        Assert.All(orders, o => Assert.Equal(Enumerable.Range(0, Spells.Length), o.Split(',').Select(int.Parse).Order()));
        Assert.True(orders.Distinct().Count() > 10);

        var wand = Seeded(stats, 3, Spells);
        var seen = new HashSet<string>();
        for (var i = 0; i < 30; i++)
        {
            if (wand.Cast().Recharged)
            {
                seen.Add(string.Join(",", wand.Deck));
            }
        }

        Assert.True(seen.Count > 1);
    }

    [Fact]
    public void Shuffle_comes_from_the_wand_s_own_stream_so_a_seed_repeats_it()
    {
        var stats = Stats with { Shuffle = true, Mana = 1000, ManaChargeSpeed = 1000 };
        var a = Seeded(stats, 9, Spells);
        var b = Seeded(stats, 9, Spells);

        for (var i = 0; i < 40; i++)
        {
            Assert.Equal(a.Step(true)?.Projectiles.Select(Describe), b.Step(true)?.Projectiles.Select(Describe));
            Assert.Equal(Hash(a), Hash(b));
        }
    }

    [Fact]
    public void Every_projectile_strays_within_its_spread_one_roll_each()
    {
        var stats = Stats with { Spread = 40, SpellsPerCast = 2, Mana = 1000 };
        var offsets = new List<int>();
        for (ulong seed = 0; seed < 50; seed++)
        {
            offsets.AddRange(Seeded(stats, seed, "free-bolt", "free-bolt").Cast().Projectiles.Select(p => p.Offset));
        }

        Assert.All(offsets, o => Assert.InRange(o, -40, 40));
        Assert.Contains(offsets, o => o < -20);
        Assert.Contains(offsets, o => o > 20);
    }

    [Fact]
    public void Negative_spread_only_cancels_spread_and_never_goes_past_none()
    {
        // Spark Bolt's -1 degree (-11) takes 11 off the Wand's 11.
        var cancelled = Seeded(Stats with { Spread = 11 }, 1, "spark-bolt").Cast();
        var past = Seeded(Stats with { Spread = 5 }, 1, "spark-bolt").Cast();

        Assert.Equal(0, cancelled.Projectiles[0].Offset);
        Assert.Equal(0, past.Projectiles[0].Offset);
    }

    [Fact]
    public void A_payload_rolls_before_its_group_and_every_carrier_releases_it_alike()
    {
        var stats = Stats with { Spread = 40, Mana = 1000 };
        for (ulong seed = 0; seed < 20; seed++)
        {
            var cast = Seeded(stats, seed, "double-spell", "trigger", "free-bolt", "free-bolt", "free-bolt").Cast();

            Assert.Equal(2, cast.Projectiles.Count);
            var payload = Assert.Single(cast.Projectiles[0].Payload!);
            Assert.Equal(payload, Assert.Single(cast.Projectiles[1].Payload!));
            Assert.Equal(new Rng(seed).NextInt(-40, 41), payload.Offset);
        }
    }

    [Fact]
    public void A_payload_takes_spread_from_the_wand_and_its_own_group_only()
    {
        // The Scatter in the main group widens only the bolt carrying the Payload; the Payload's bolt keeps the Wand's none.
        for (ulong seed = 0; seed < 20; seed++)
        {
            var cast = Seeded(Stats, seed, "scatter", "trigger", "free-bolt", "free-bolt").Cast();
            Assert.Equal(0, cast.Projectiles[0].Payload![0].Offset);
        }

        var inner = Enumerable.Range(0, 20)
            .Select(seed => Seeded(Stats, (ulong)seed, "trigger", "free-bolt", "scatter", "free-bolt").Cast())
            .ToList();
        Assert.All(inner, c => Assert.Equal(0, c.Projectiles[0].Offset));
        Assert.Contains(inner, c => c.Projectiles[0].Payload![0].Offset != 0);
    }
}
