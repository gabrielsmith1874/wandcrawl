using System.Runtime.CompilerServices;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core;

public class FramebufferTests
{
    private static readonly Rgba32 Red = new(255, 0, 0);

    [Fact]
    public void World_framebuffer_is_480_by_270()
    {
        var frame = Framebuffer.CreateWorld();

        Assert.Equal((480, 270), (frame.Width, frame.Height));
        Assert.Equal(480 * 270, frame.Pixels.Length);
    }

    [Fact]
    public void Pixels_are_rgba32_bytes_in_row_major_order()
    {
        var frame = new Framebuffer(2, 2);
        frame[1, 0] = new Rgba32(1, 2, 3, 4);

        Assert.Equal(4, Unsafe.SizeOf<Rgba32>());
        Assert.Equal([1, 2, 3, 4], frame.AsBytes()[4..8].ToArray());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 4)]
    public void Constructor_rejects_empty_sizes(int width, int height)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Framebuffer(width, height));
    }

    [Fact]
    public void Indexer_throws_outside_bounds_but_plot_ignores()
    {
        var frame = new Framebuffer(4, 4);

        Assert.Throws<ArgumentOutOfRangeException>(() => frame[4, 0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => frame[0, -1]);
        frame.Plot(-1, 0, Red);
        frame.Plot(0, 4, Red);
        Assert.DoesNotContain(Red, frame.Pixels.ToArray());
    }

    [Fact]
    public void FillRect_clips_to_buffer()
    {
        var frame = new Framebuffer(4, 3);
        frame.FillRect(2, -5, 10, 7, Red);

        for (var y = 0; y < 3; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                Assert.Equal(x >= 2 && y <= 1 ? Red : default, frame[x, y]);
            }
        }
    }

    [Theory]
    [InlineData(100, 0, 5, 5)]
    [InlineData(0, 100, 5, 5)]
    [InlineData(-10, 0, 5, 5)]
    [InlineData(1, 1, 0, 3)]
    [InlineData(1, 1, -2, -2)]
    public void FillRect_fully_outside_or_empty_draws_nothing(int x, int y, int width, int height)
    {
        var frame = new Framebuffer(4, 3);
        frame.FillRect(x, y, width, height, Red);

        Assert.DoesNotContain(Red, frame.Pixels.ToArray());
    }

    [Fact]
    public void Scaled_repeats_each_pixel_factor_times_per_axis()
    {
        var frame = new Framebuffer(2, 1);
        frame[1, 0] = Red;

        var scaled = frame.Scaled(3);

        Assert.Equal((6, 3), (scaled.Width, scaled.Height));
        for (var y = 0; y < 3; y++)
        {
            for (var x = 0; x < 6; x++)
            {
                Assert.Equal(x >= 3 ? Red : default, scaled[x, y]);
            }
        }
    }

    [Fact]
    public void PixelsEqual_compares_size_and_content()
    {
        var a = new Framebuffer(2, 2);
        var b = new Framebuffer(2, 2);
        Assert.True(a.PixelsEqual(b));

        b[0, 1] = Red;
        Assert.False(a.PixelsEqual(b));
        Assert.False(a.PixelsEqual(new Framebuffer(4, 1)));
    }
}
