using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Tests.Core.Mods;

public class ContentTests
{
    [Fact]
    public void Wandcrawl_registers_first()
    {
        Assert.Equal([NamespacedId.Base], Content.Base.Mods);
        Assert.All(Content.Base.Registries.SelectMany(r => r.Ids), id => Assert.Equal(NamespacedId.Base, id.Mod));
        Assert.Same(Content.Base, Content.Base);
    }

    [Fact]
    public void Base_and_modded_content_live_side_by_side()
    {
        var modded = new ContentBuilder().Add("test-scenes", new SceneMod()).Build();

        Assert.NotSame(Content.Base, modded);
        Assert.Equal([NamespacedId.Base, "test-scenes"], modded.Mods);
        Assert.Equal(Content.Base.Scenes.Count + 1, modded.Scenes.Count);
        Assert.Null(Content.Base.Scenes.Find("test-scenes:blank"));
        Assert.NotNull(modded.Scenes.Find("test-scenes:blank"));
        Assert.Equal(Content.Base.Scenes.Ids.Take(Content.Base.Scenes.Count), modded.Scenes.Ids.Take(Content.Base.Scenes.Count));
    }

    [Fact]
    public void Freeze_order_is_a_function_of_the_registrations_alone()
    {
        static IEnumerable<string> Order(Content content) => content.Registries.SelectMany(r => r.Ids.Select(id => $"{r.Kind} {id}"));

        var first = new ContentBuilder().Add("test-scenes", new SceneMod()).Build();
        var second = new ContentBuilder().Add("test-scenes", new SceneMod()).Build();

        Assert.Equal(Order(first), Order(second));
        Assert.Equal(Order(new ContentBuilder().Build()), Order(Content.Base));
    }

    [Fact]
    public void Built_content_takes_no_more_registrations()
    {
        var content = new ContentBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => content.Scenes.Register(new SceneDef(NamespacedId.Of("late"), a => new TestPatternScene(a.Seed))));
        Assert.Throws<InvalidOperationException>(() => content.Scenes.Exclude(NamespacedId.Of(TestPatternScene.Name)));
    }

    [Fact]
    public void A_mod_registers_only_in_its_own_namespace_but_may_replace_anything()
    {
        Assert.Throws<InvalidOperationException>(() => new ContentBuilder().Add("thief", new DelegateMod(b => b.Content.Scenes.Register(new SceneDef(NamespacedId.Of("stolen"), a => new TestPatternScene(a.Seed))))));

        var replaced = new ContentBuilder().Add("remix", new DelegateMod(b => b.Content.Scenes.Replace(new SceneDef(NamespacedId.Of(TestPatternScene.Name), a => new TestPatternScene(a.Seed + 1))))).Build();

        Assert.Equal(Content.Base.Scenes.HandleOf(NamespacedId.Of(TestPatternScene.Name)), replaced.Scenes.HandleOf(NamespacedId.Of(TestPatternScene.Name)));
        Assert.NotSame(Content.Base.Scenes.Find(TestPatternScene.Name), replaced.Scenes.Find(TestPatternScene.Name));
    }

    [Theory]
    [InlineData(NamespacedId.Base)]
    [InlineData("Not A Mod")]
    [InlineData("")]
    public void A_mod_needs_a_valid_id_of_its_own(string mod)
    {
        Assert.Throws<ArgumentException>(() => new ContentBuilder().Add(mod, new SceneMod()));
    }

    [Fact]
    public void A_mod_loads_once()
    {
        Assert.Throws<ArgumentException>(() => new ContentBuilder().Add("test-scenes", new SceneMod()).Add("test-scenes", new SceneMod()));
    }

    private sealed class SceneMod : IMod
    {
        public void Register(ModBuilder builder) => builder.Content.Scenes.Register(new SceneDef(builder.Id("blank"), a => new TestPatternScene(a.Seed)));
    }

    private sealed class DelegateMod(Action<ModBuilder> register) : IMod
    {
        public void Register(ModBuilder builder) => register(builder);
    }
}
