using Wandcrawl.Art.Bake;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Art;

/// <summary>Every Spell's icon, and a Wand Upgrade's, sits in the middle of what holds it: its own canvas, and each gem of the interface.</summary>
public class IconCenteringTests
{
    private static readonly SpriteAtlas Baked = ArtBake.Atlas();

    public static TheoryData<string> Icons()
    {
        var icons = new TheoryData<string>();
        foreach (var spell in Content.Base.Spells.All)
        {
            icons.Add(spell.Icon);
        }

        icons.Add(SpriteNames.WandUpgrade);
        return icons;
    }

    /// <summary>The margins round the pixels drawn in the box (left, top, width, height) of <paramref name="pixels"/>: left, right, top, bottom.</summary>
    private static (int Left, int Right, int Top, int Bottom) Margins(Framebuffer pixels, int left, int top, int width, int height)
    {
        var (minX, minY, maxX, maxY) = (int.MaxValue, int.MaxValue, -1, -1);
        for (var y = top; y < top + height; y++)
        {
            for (var x = left; x < left + width; x++)
            {
                if (pixels[x, y].A >= 128)
                {
                    (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
                }
            }
        }

        Assert.True(maxX >= 0, "nothing was drawn");
        return (minX - left, left + width - 1 - maxX, minY - top, top + height - 1 - maxY);
    }

    [Theory]
    [MemberData(nameof(Icons))]
    public void An_icon_s_drawn_pixels_are_centered_in_its_canvas(string icon)
    {
        var r = Baked[Baked.IndexOf(icon)];

        var (left, right, top, bottom) = Margins(Baked.Pixels, r.X, r.Y, r.Width, r.Height);

        Assert.InRange(right - left, 0, 1);
        Assert.InRange(bottom - top, 0, 1);
        Assert.Equal((4, 4), (r.PivotX, r.PivotY));
    }

    [Theory]
    [MemberData(nameof(Icons))]
    public void An_icon_is_drawn_in_the_middle_of_every_gem_that_holds_it(string icon)
    {
        var art = new UiArt(Baked);
        foreach (var (gem, scale) in ((string, int)[])[(SpriteNames.ProjectileGem, 2), (SpriteNames.ModifierGem, 1), (SpriteNames.PayloadGem, 1)])
        {
            var box = Baked[Baked.IndexOf(gem)];
            var target = Framebuffer.CreateWorld();

            art.DrawCentered(target, Baked.IndexOf(icon), 40, 30, box.Width, box.Height, scale);

            var (left, right, top, bottom) = Margins(target, 40, 30, box.Width, box.Height);
            Assert.InRange(right - left, 0, 1);
            Assert.InRange(bottom - top, 0, 1);
        }
    }
}
