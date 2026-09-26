using System.Text;
using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Tests.Core;

public class StateHasherTests
{
    [Theory]
    [InlineData("", 0xcbf29ce484222325)]
    [InlineData("a", 0xaf63dc4c8601ec8c)]
    [InlineData("foobar", 0x85944171f73967e8)]
    public void Raw_bytes_match_fnv1a_64_reference_vectors(string text, ulong expected)
    {
        var hasher = new StateHasher();
        hasher.Add(Encoding.ASCII.GetBytes(text));

        Assert.Equal(expected, hasher.Value);
    }

    [Fact]
    public void Strings_are_length_prefixed_so_boundaries_matter()
    {
        var left = new StateHasher();
        left.Add("ab");
        left.Add("c");
        var right = new StateHasher();
        right.Add("a");
        right.Add("bc");

        Assert.NotEqual(left.Value, right.Value);
    }

    [Fact]
    public void Hash_is_stable_and_order_sensitive()
    {
        Assert.Equal(StateHasher.Hash("spawn"), StateHasher.Hash("spawn"));

        var ab = new StateHasher();
        ab.Add(1);
        ab.Add(2);
        var ba = new StateHasher();
        ba.Add(2);
        ba.Add(1);
        Assert.NotEqual(ab.Value, ba.Value);
    }

    [Theory]
    [InlineData(0UL, 0L, 0, 0)]
    [InlineData(0xDEADBEEFCAFEF00DUL, -7L, int.MinValue, -1)]
    [InlineData(ulong.MaxValue, long.MaxValue, 63, int.MaxValue)]
    public void Mix_equals_adding_the_same_values_in_order(ulong salt, long tick, int a, int b)
    {
        var hasher = new StateHasher();
        hasher.Add(salt);
        hasher.Add(tick);
        hasher.Add(a);
        hasher.Add(b);

        Assert.Equal(hasher.Value, StateHasher.Mix(salt, tick, a, b));
    }
}
