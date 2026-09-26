using Wandcrawl.Art.Bake;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Tests.Harness;

/// <summary>The atlas baked from the Art Scripts, built once per test run, so Golden Snapshots show the real art.</summary>
public static class TestArt
{
    private static readonly Lazy<SpriteAtlas> Baked = new(() => ArtBake.Atlas());

    public static SpriteAtlas Atlas => Baked.Value;
}
