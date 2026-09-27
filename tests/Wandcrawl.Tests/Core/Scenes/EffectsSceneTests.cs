using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Tests.Core.Scenes;

public class EffectsSceneTests
{
    [Fact]
    public void Every_pen_lies_whole_inside_the_view_and_none_overlap()
    {
        using var scene = new EffectsScene(1, Content.Base);
        var pens = scene.Pens.ToList();

        Assert.All(pens, p => Assert.True(p.Left >= 0 && p.Top >= 0 && p.Right < Framebuffer.WorldWidth && p.Bottom < Framebuffer.WorldHeight, $"A pen at {p} lies outside the view."));
        Assert.All(pens.SelectMany((a, i) => pens.Skip(i + 1).Select(b => (a, b))), pair =>
            Assert.False(pair.a.Left <= pair.b.Right && pair.b.Left <= pair.a.Right && pair.a.Top <= pair.b.Bottom && pair.b.Top <= pair.a.Bottom, $"Pens at {pair.a} and {pair.b} overlap."));
    }
}
