using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Ui;

public class UiArtTests
{
    [Fact]
    public void A_frame_keeps_its_corners_and_repeats_its_edges_and_middle()
    {
        // A 5x5 frame Sprite with inset 2: each pixel's red channel is its own column, green its row.
        var pixels = new Framebuffer(5, 5);
        for (var y = 0; y < 5; y++)
        {
            for (var x = 0; x < 5; x++)
            {
                pixels[x, y] = new Rgba32((byte)x, (byte)y, 0);
            }
        }

        var art = new UiArt(WithEveryName(pixels));
        var frame = new Framebuffer(9, 7);
        art.Frame(frame, 0, 2, 0, 0, 9, 7);

        byte[] columns = [0, 1, 2, 2, 2, 2, 2, 3, 4];
        byte[] rows = [0, 1, 2, 2, 2, 3, 4];
        for (var y = 0; y < 7; y++)
        {
            for (var x = 0; x < 9; x++)
            {
                Assert.Equal(new Rgba32(columns[x], rows[y], 0), frame[x, y]);
            }
        }
    }

    [Fact]
    public void Bars_fill_in_proportion_and_clamp()
    {
        var art = new UiArt(PlaceholderAtlas.Create());
        var half = new Framebuffer(20, 8);
        var over = new Framebuffer(20, 8);
        art.Bar(half, 2, 2, 10, 4, 5, 10, UiDraw.Health);
        art.Bar(over, 2, 2, 10, 4, 50, 10, UiDraw.Health);

        Assert.Equal(UiDraw.Health, half[4, 3]);
        Assert.NotEqual(UiDraw.Health, half[9, 3]);
        Assert.Equal(UiDraw.Health, over[11, 3]);
    }

    // Every name the interface looks up, all pointing at the one test Sprite.
    private static SpriteAtlas WithEveryName(Framebuffer pixels) =>
        new(pixels, [.. SpriteNames.All.Select(n => new SpriteRect(n, 0, 0, pixels.Width, pixels.Height, 0, 0)).Prepend(new SpriteRect("frame", 0, 0, 5, 5, 0, 0))]);
}
