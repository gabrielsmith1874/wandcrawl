using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core.Raster;

public class PrimitivesTests
{
    private static readonly Rgba32 Red = new(255, 0, 0);

    [Theory]
    [InlineData(1, 1, 8, 4)]
    [InlineData(8, 4, 1, 1)]
    [InlineData(3, 7, 3, 0)]
    [InlineData(0, 5, 9, 5)]
    [InlineData(2, 2, 2, 2)]
    public void Line_covers_both_ends_with_one_pixel_per_major_step(int x0, int y0, int x1, int y1)
    {
        var frame = new Framebuffer(10, 10);
        frame.Line(x0, y0, x1, y1, Red);

        var lit = Lit(frame);
        Assert.Equal(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) + 1, lit.Count);
        Assert.Contains((x0, y0), lit);
        Assert.Contains((x1, y1), lit);
    }

    [Fact]
    public void Line_clips_outside_the_frame()
    {
        var frame = new Framebuffer(4, 4);
        frame.Line(-5, 1, 10, 1, Red);

        Assert.Equal(4, Lit(frame).Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(6)]
    public void Disc_is_symmetric_bounded_and_matches_InDisc(int radius)
    {
        const int c = 8;
        var frame = new Framebuffer(17, 17);
        frame.Disc(c, c, radius, Red);

        for (var y = 0; y < 17; y++)
        {
            for (var x = 0; x < 17; x++)
            {
                var inside = frame[x, y] == Red;
                Assert.Equal(Primitives.InDisc(x - c, y - c, radius), inside);
                Assert.Equal(inside, frame[(2 * c) - x, y] == Red);
                Assert.Equal(inside, frame[x, (2 * c) - y] == Red);
                Assert.False(inside && (Math.Abs(x - c) > radius || Math.Abs(y - c) > radius));
            }
        }

        Assert.Equal(Red, frame[c, c]);
    }

    [Fact]
    public void Ramp_ends_are_solid_colors()
    {
        var ramp = new Ramp(Rgba32.Black, Red, Rgba32.White);

        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                Assert.Equal(Rgba32.Black, ramp.At(0, x, y));
                Assert.Equal(Rgba32.White, ramp.At(Ramp.Max, x, y));
                Assert.Equal(Rgba32.Black, ramp.At(-50, x, y));
                Assert.Equal(Rgba32.White, ramp.At(999, x, y));
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(32)]
    [InlineData(128)]
    [InlineData(200)]
    [InlineData(255)]
    public void Ramp_dithers_in_proportion_to_the_position(int position)
    {
        var ramp = new Ramp(Rgba32.Black, Rgba32.White);

        var white = 0;
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                var color = ramp.At(position, x, y);
                Assert.True(color == Rgba32.Black || color == Rgba32.White, "Dithering must only use ramp colors.");
                white += color == Rgba32.White ? 1 : 0;
            }
        }

        Assert.InRange(white, (position * 16 / 255) - 1, (position * 16 / 255) + 1);
    }

    [Theory]
    [InlineData(40, 0)]
    [InlineData(80, 0)]
    [InlineData(175, 16)]
    [InlineData(220, 16)]
    public void Banded_ramp_snaps_outside_the_seam(int position, int whites)
    {
        var ramp = new Ramp(Rgba32.Black, Rgba32.White);

        Assert.Equal(whites, Whites(ramp, position));
    }

    [Fact]
    public void Banded_ramp_dithers_across_the_seam_in_order()
    {
        var ramp = new Ramp(Rgba32.Black, Rgba32.White);

        Assert.InRange(Whites(ramp, 128), 6, 10);
        Assert.True(Whites(ramp, 110) < Whites(ramp, 128) && Whites(ramp, 128) < Whites(ramp, 150));
    }

    [Fact]
    public void Ramp_dither_pattern_repeats_every_four_pixels()
    {
        var ramp = new Ramp(Rgba32.Black, Rgba32.White);

        Assert.Equal(ramp.At(100, 1, 2), ramp.At(100, 5, 6));
        Assert.Equal(ramp.At(100, 1, 2), ramp.At(100, -3, -2));
    }

    [Fact]
    public void DitherFill_skips_negative_positions_and_clips()
    {
        var frame = new Framebuffer(4, 4);
        frame.DitherFill(-2, -2, 10, 10, new Ramp(Red), (x, _) => x < 2 ? 0 : -1);

        Assert.Equal(8, Lit(frame).Count);
        Assert.All(Lit(frame), p => Assert.True(p.X < 2));
    }

    [Fact]
    public void Blend_by_zero_keeps_and_by_256_replaces()
    {
        var frame = new Framebuffer(3, 1);
        frame.Clear(Rgba32.Black);

        frame.Blend(0, 0, Rgba32.White, 0);
        frame.Blend(1, 0, Rgba32.White, 256);
        frame.Blend(2, 0, Rgba32.White, 128);
        frame.Blend(9, 9, Rgba32.White, 256);

        Assert.Equal(Rgba32.Black, frame[0, 0]);
        Assert.Equal(Rgba32.White, frame[1, 0]);
        Assert.InRange(frame[2, 0].R, 126, 129);
    }

    [Fact]
    public void Add_saturates_and_keeps_alpha()
    {
        var frame = new Framebuffer(1, 1);
        frame[0, 0] = new Rgba32(200, 10, 0, 255);

        frame.Add(0, 0, new Rgba32(100, 100, 100));

        Assert.Equal(new Rgba32(255, 110, 100, 255), frame[0, 0]);
    }

    [Fact]
    public void Blit_skips_transparent_copies_opaque_and_blends_partial()
    {
        var sprite = new Framebuffer(3, 1);
        sprite[0, 0] = Rgba32.Transparent;
        sprite[1, 0] = Red;
        sprite[2, 0] = Rgba32.White with { A = 128 };
        var frame = new Framebuffer(3, 1);
        frame.Clear(Rgba32.Black);

        frame.Blit(sprite, 0, 0, 3, 1, 0, 0);

        Assert.Equal(Rgba32.Black, frame[0, 0]);
        Assert.Equal(Red, frame[1, 0]);
        Assert.InRange(frame[2, 0].R, 126, 130);
        Assert.Equal(255, frame[2, 0].A);
    }

    [Fact]
    public void Blit_mirrors_with_flipX_and_clips_at_every_edge()
    {
        var sprite = new Framebuffer(3, 2);
        sprite[0, 0] = Red;
        var frame = new Framebuffer(4, 4);

        frame.Blit(sprite, 0, 0, 3, 2, 1, 1, flipX: true);
        Assert.Equal(Red, frame[3, 1]);
        Assert.Single(Lit(frame));

        frame.Clear(default);
        frame.Blit(sprite, 0, 0, 3, 2, -2, -1);
        frame.Blit(sprite, 0, 0, 3, 2, 3, 3);
        frame.Blit(sprite, 0, 0, 3, 2, 10, 10);
        Assert.Equal(Red, frame[3, 3]);
        Assert.Single(Lit(frame));
    }

    [Fact]
    public void Blit_reads_only_the_named_rectangle_of_the_source()
    {
        var pixels = new Framebuffer(4, 1);
        pixels.Clear(Red);
        pixels[2, 0] = Rgba32.White;
        var frame = new Framebuffer(1, 1);

        frame.Blit(pixels, 2, 0, 1, 1, 0, 0);

        Assert.Equal(Rgba32.White, frame[0, 0]);
    }

    [Fact]
    public void GlowMask_is_brightest_at_the_center_and_empty_outside_its_ellipse()
    {
        var mask = new GlowMask(10, 6);

        Assert.Equal((21, 13), (mask.Width, mask.Height));
        Assert.Equal(GlowMask.Steps, mask[10, 6]);
        var steps = new HashSet<int>();
        for (var y = 0; y < mask.Height; y++)
        {
            for (var x = 0; x < mask.Width; x++)
            {
                var dx = (x - 10) / 10.0;
                var dy = (y - 6) / 6.0;
                if ((dx * dx) + (dy * dy) >= 1)
                {
                    Assert.Equal(0, mask[x, y]);
                }

                steps.Add(mask[x, y]);
            }
        }

        Assert.All(steps, l => Assert.InRange(l, 0, GlowMask.Steps));
    }

    [Fact]
    public void GlowMask_falls_off_with_distance()
    {
        var mask = new GlowMask(16, 16);

        // Average over a ring of pixels, so the dither does not decide the comparison.
        double Ring(int r) => Enumerable.Range(0, 64).Average(i =>
        {
            var angle = i * Math.PI / 32;
            return mask[16 + (int)Math.Round(r * Math.Cos(angle)), 16 + (int)Math.Round(r * Math.Sin(angle))];
        });

        Assert.True(Ring(2) > Ring(6));
        Assert.True(Ring(6) > Ring(11));
        Assert.True(Ring(11) > Ring(15) || Ring(15) == 0);
    }

    [Fact]
    public void AddGlow_lights_only_within_the_mask_and_clips()
    {
        var frame = new Framebuffer(20, 20);
        var mask = new GlowMask(4, 4);

        frame.AddGlow(mask, 2, 2, new Rgba32(120, 60, 0), 256);

        Assert.Equal(new Rgba32(120, 60, 0, 0), frame[2, 2]);
        Assert.All(Lit(frame), p => Assert.True(Math.Abs(p.X - 2) < 4 && Math.Abs(p.Y - 2) < 4));
    }

    [Fact]
    public void AddGlow_strength_scales_the_light()
    {
        var frame = new Framebuffer(9, 9);
        var mask = new GlowMask(4, 4);

        frame.AddGlow(mask, 4, 4, new Rgba32(200, 200, 200), 128);

        Assert.Equal(100, frame[4, 4].R);
    }

    private static List<(int X, int Y)> Lit(Framebuffer frame)
    {
        var lit = new List<(int, int)>();
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                var p = frame[x, y];
                if (p.R != 0 || p.G != 0 || p.B != 0)
                {
                    lit.Add((x, y));
                }
            }
        }

        return lit;
    }

    private static int Whites(Ramp ramp, int position)
    {
        var white = 0;
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                white += ramp.Banded(position, x, y) == Rgba32.White ? 1 : 0;
            }
        }

        return white;
    }
}
