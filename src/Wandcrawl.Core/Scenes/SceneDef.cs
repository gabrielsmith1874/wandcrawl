using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Scenes;

/// <summary>A scene in <see cref="Content.Scenes"/>.</summary>
public readonly record struct SceneId(int Index) : IHandle<SceneId>
{
    public static SceneId At(int index) => new(index);
}

/// <summary>What a scene is made from: the Content, the seed and the atlas its Sprites come from (placeholders when null).</summary>
public readonly record struct SceneArgs(Content Content, ulong Seed, SpriteAtlas? Atlas = null);

/// <summary>A scene the render tool, Replays and tests run by name: its <see cref="NamespacedId.Key"/>.</summary>
public sealed record SceneDef(NamespacedId Id, Func<SceneArgs, IScene> Create) : IDefinition
{
    public string Name => Id.Key;
}

/// <summary>Makes scenes by name from a <see cref="Content"/>.</summary>
public static class SceneFactory
{
    /// <summary>Every scene name, in registration order.</summary>
    public static IReadOnlyList<string> SceneNames(this Content content) => [.. content.Scenes.All.Select(s => s.Name)];

    /// <summary>Whether <paramref name="name"/> names a registered scene.</summary>
    public static bool IsScene(this Content content, string name) => content.Scenes.Find(name) is not null;

    /// <summary>Builds scene <paramref name="name"/> at <paramref name="seed"/>, drawing its Sprites from <paramref name="atlas"/> (placeholders when null).</summary>
    public static IScene CreateScene(this Content content, string name, ulong seed, SpriteAtlas? atlas = null) =>
        content.Scenes.Find(name) is { } scene
            ? scene.Create(new SceneArgs(content, seed, atlas))
            : throw new ArgumentException($"Unknown scene '{name}'. Known scenes: {string.Join(", ", content.SceneNames())}.", nameof(name));

    /// <summary>The base game's scenes.</summary>
    internal static void Register(ModBuilder builder)
    {
        var scenes = builder.Content.Scenes;
        void Add(string name, Func<SceneArgs, IScene> create) => scenes.Register(new SceneDef(NamespacedId.Of(name), create));
        Add(TestPatternScene.Name, a => new TestPatternScene(a.Seed));
        Add(MaterialScene.Name, a => new MaterialScene(a.Seed, a.Atlas));
        Add(RoomScene.Name, a => new RoomScene(a.Seed, a.Content, a.Atlas));
        Add(CryptScene.Name, a => new CryptScene(a.Seed, a.Atlas));
        Add(FloorScene.Name, a => new FloorScene(a.Seed, a.Content, a.Atlas));
        Add(EffectsScene.Name, a => new EffectsScene(a.Seed, a.Content, a.Atlas));
        Add(HubScene.Name, a => new HubScene(a.Seed, a.Content, a.Atlas));
        Add(HubScene.PrologueName, a => new HubScene(a.Seed, a.Content, a.Atlas, prologue: true));
    }
}
