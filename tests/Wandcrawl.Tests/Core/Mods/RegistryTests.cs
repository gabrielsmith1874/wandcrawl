using Wandcrawl.Core.Mods;

namespace Wandcrawl.Tests.Core.Mods;

public class RegistryTests
{
    [Theory]
    [InlineData("wandcrawl:ember", "wandcrawl", "ember")]
    [InlineData("frost-works:rime-lance-2", "frost-works", "rime-lance-2")]
    public void A_namespaced_id_reads_its_mod_and_name(string text, string mod, string name)
    {
        Assert.True(NamespacedId.TryParse(text, out var id));
        Assert.Equal((mod, name), (id.Mod, id.Name));
        Assert.Equal(text, id.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("ember")]
    [InlineData("Wandcrawl:ember")]
    [InlineData("wandcrawl:")]
    [InlineData(":ember")]
    [InlineData("wandcrawl:ember:two")]
    [InlineData("wandcrawl:rime lance")]
    public void A_namespaced_id_refuses_any_other_spelling(string text)
    {
        Assert.False(NamespacedId.TryParse(text, out _));
    }

    [Fact]
    public void A_key_is_the_bare_name_for_base_content_and_the_whole_id_for_a_mod()
    {
        Assert.Equal("swollen-horde", NamespacedId.Of("swollen-horde").Key);
        Assert.Equal("frostworks:rime", new NamespacedId("frostworks", "rime").Key);
        Assert.True(NamespacedId.TryParseKey("swollen-horde", out var bare) && bare == NamespacedId.Of("swollen-horde"));
        Assert.True(NamespacedId.TryParseKey("frostworks:rime", out var modded) && modded == new NamespacedId("frostworks", "rime"));
        Assert.False(NamespacedId.TryParseKey("Swollen Horde", out _));
    }

    [Fact]
    public void Entries_are_indexed_densely_in_registration_order()
    {
        var things = Things("a", "b", "c");

        Assert.Equal([0, 1, 2], things.Handles.Select(h => h.Index));
        Assert.Equal(["a", "b", "c"], things.All.Select(t => t.Id.Name));
        Assert.Equal(1, things.HandleOf(NamespacedId.Of("b")).Index);
        Assert.Same(things.All[2], things[new ThingId(2)]);
        Assert.Same(things.All[0], things.Find("a"));
    }

    [Fact]
    public void A_replaced_entry_keeps_its_index()
    {
        var things = Things("a", "b");
        var replacement = new Thing(NamespacedId.Of("a")) { Weight = 9 };

        Assert.Equal(0, things.Replace(replacement).Index);
        Assert.Same(replacement, things.All[0]);
        Assert.Equal(2, things.Count);
    }

    [Fact]
    public void An_excluded_entry_stays_registered_but_leaves_random_pools()
    {
        var things = Things("a", "b", "c");
        things.Exclude(NamespacedId.Of("b"));

        Assert.Equal(3, things.Count);
        Assert.True(things.IsExcluded(new ThingId(1)));
        Assert.Equal(["a", "c"], things.Included.Select(t => t.Id.Name));
    }

    [Fact]
    public void Registering_an_id_twice_or_replacing_a_missing_one_throws()
    {
        var things = Things("a");

        Assert.Throws<InvalidOperationException>(() => things.Register(new Thing(NamespacedId.Of("a"))));
        Assert.Throws<KeyNotFoundException>(() => things.Replace(new Thing(NamespacedId.Of("z"))));
        Assert.Throws<KeyNotFoundException>(() => things.Exclude(NamespacedId.Of("z")));
        Assert.False(things.TryFind("z", out _));
        Assert.Null(things.Find(null));
    }

    private static Registry<ThingId, Thing> Things(params string[] names)
    {
        var things = new Registry<ThingId, Thing>("Thing");
        foreach (var name in names)
        {
            things.Register(new Thing(NamespacedId.Of(name)));
        }

        return things;
    }

    private sealed record Thing(NamespacedId Id) : IDefinition
    {
        public int Weight { get; init; }
    }

    private readonly record struct ThingId(int Index) : IHandle<ThingId>
    {
        public static ThingId At(int index) => new(index);
    }
}
