using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core;

public class RngTests
{
    [Fact]
    public void NextUInt64_matches_xoshiro256starstar_reference_output()
    {
        var rng = Rng.FromState(1, 2, 3, 4);

        Assert.Equal(11520UL, rng.NextUInt64());
        Assert.Equal(0UL, rng.NextUInt64());
        Assert.Equal(1509978240UL, rng.NextUInt64());
    }

    [Fact]
    public void FromState_rejects_all_zero_state()
    {
        Assert.Throws<ArgumentException>(() => Rng.FromState(0, 0, 0, 0));
    }

    [Fact]
    public void Stream_with_same_seed_and_name_repeats_exactly()
    {
        Assert.Equal(Draw(Rng.Stream(42, "spawn")), Draw(Rng.Stream(42, "spawn")));
    }

    [Fact]
    public void Reseed_restarts_the_sequence_as_a_new_rng_with_that_seed()
    {
        var reused = new Rng(1);
        reused.NextUInt64();
        reused.Reseed(99);

        Assert.Equal(Draw(new Rng(99)), Draw(reused));
    }

    [Fact]
    public void Streams_differ_by_name_and_by_seed()
    {
        var baseline = Draw(Rng.Stream(42, "spawn"));

        Assert.NotEqual(baseline, Draw(Rng.Stream(42, "loot")));
        Assert.NotEqual(baseline, Draw(Rng.Stream(43, "spawn")));
    }

    [Fact]
    public void NextInt_stays_in_range_and_covers_every_value()
    {
        var rng = new Rng(7);
        var seen = new bool[7];
        for (var i = 0; i < 10_000; i++)
        {
            var value = rng.NextInt(7);
            Assert.InRange(value, 0, 6);
            seen[value] = true;
        }

        Assert.All(seen, Assert.True);
    }

    [Theory]
    [InlineData(-5, 5)]
    [InlineData(int.MinValue, int.MaxValue)]
    [InlineData(10, 11)]
    public void NextInt_with_bounds_stays_in_half_open_range(int min, int max)
    {
        var rng = new Rng(99);
        for (var i = 0; i < 1_000; i++)
        {
            var value = rng.NextInt(min, max);
            Assert.True(value >= min && value < max, $"{value} outside [{min}, {max})");
        }
    }

    [Fact]
    public void NextInt_rejects_empty_ranges()
    {
        var rng = new Rng(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(-3));
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(5, 5));
    }

    [Fact]
    public void NextFloat_is_at_least_zero_and_below_one()
    {
        var rng = new Rng(3);
        for (var i = 0; i < 10_000; i++)
        {
            var value = rng.NextFloat();
            Assert.True(value is >= 0f and < 1f, $"{value} outside [0, 1)");
        }
    }

    [Fact]
    public void AddTo_reflects_current_rng_state()
    {
        var rng = new Rng(5);
        var before = Hash(rng);
        rng.NextUInt64();

        Assert.NotEqual(before, Hash(rng));
        Assert.Equal(Hash(new Rng(5)), before);
    }

    private static ulong[] Draw(Rng rng) => [.. Enumerable.Range(0, 16).Select(_ => rng.NextUInt64())];

    private static ulong Hash(Rng rng)
    {
        var hasher = new StateHasher();
        rng.AddTo(hasher);
        return hasher.Value;
    }
}
