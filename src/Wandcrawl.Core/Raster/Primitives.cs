using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Raster;

/// <summary>
/// Drawing primitives shared by the world renderer and Art Scripts. Everything clips to the
/// framebuffer and is exactly reproducible on every machine.
/// </summary>
public static class Primitives
{
    /// <summary>A one-pixel Bresenham line, both ends included.</summary>
    public static void Line(this Framebuffer target, int x0, int y0, int x1, int y1, Rgba32 color)
    {
        var dx = Math.Abs(x1 - x0);
        var dy = -Math.Abs(y1 - y0);
        var sx = x0 < x1 ? 1 : -1;
        var sy = y0 < y1 ? 1 : -1;
        var error = dx + dy;
        while (true)
        {
            target.Plot(x0, y0, color);
            if (x0 == x1 && y0 == y1)
            {
                return;
            }

            var twice = 2 * error;
            if (twice >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (twice <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    /// <summary>A filled disc. Rows are widened slightly (r^2 + 0.8r), which rounds small discs the way pixel art does.</summary>
    public static void Disc(this Framebuffer target, int cx, int cy, int radius, Rgba32 color)
    {
        for (var dy = -radius; dy <= radius; dy++)
        {
            var half = HalfWidth(radius, dy);
            target.FillRect(cx - half, cy + dy, (2 * half) + 1, 1, color);
        }
    }

    /// <summary>Whether offset (<paramref name="dx"/>, <paramref name="dy"/>) from the center lies inside a <see cref="Disc"/> of <paramref name="radius"/>.</summary>
    public static bool InDisc(int dx, int dy, int radius) => Math.Abs(dy) <= radius && Math.Abs(dx) <= HalfWidth(radius, dy);

    /// <summary>
    /// Ordered-dither fill: <paramref name="position"/> gives each pixel of the rectangle a place on
    /// <paramref name="ramp"/> (0..<see cref="Ramp.Max"/>), or a negative value to leave it untouched.
    /// </summary>
    public static void DitherFill(this Framebuffer target, int x, int y, int width, int height, Ramp ramp, Func<int, int, int> position)
    {
        var x0 = Math.Max(x, 0);
        var y0 = Math.Max(y, 0);
        var x1 = Math.Min(x + width, target.Width);
        var y1 = Math.Min(y + height, target.Height);
        for (var py = y0; py < y1; py++)
        {
            var row = target.Row(py);
            for (var px = x0; px < x1; px++)
            {
                var t = position(px, py);
                if (t >= 0)
                {
                    row[px] = ramp.At(t, px, py);
                }
            }
        }
    }

    /// <summary>Mixes <paramref name="color"/> over a pixel with <paramref name="alpha"/> from 0 (none) to 256 (replace).</summary>
    public static void Blend(this Framebuffer target, int x, int y, Rgba32 color, int alpha)
    {
        if (target.Contains(x, y))
        {
            ref var pixel = ref target[x, y];
            pixel = Rgba32.Lerp(pixel, color, Math.Clamp(alpha, 0, 256));
        }
    }

    /// <summary>Adds <paramref name="color"/> scaled by <paramref name="amount"/>/256 to a pixel, saturating each channel.</summary>
    public static void Add(this Framebuffer target, int x, int y, Rgba32 color, int amount = 256)
    {
        if (target.Contains(x, y))
        {
            ref var pixel = ref target[x, y];
            pixel = AddScaled(pixel, color, amount);
        }
    }

    /// <summary>
    /// Copies a <paramref name="width"/> x <paramref name="height"/> region of <paramref name="source"/>
    /// at (<paramref name="sx"/>, <paramref name="sy"/>) to (<paramref name="x"/>, <paramref name="y"/>).
    /// Transparent source pixels are skipped, opaque ones copied and the rest blended by their alpha.
    /// <paramref name="flipX"/> mirrors the region left to right.
    /// </summary>
    public static void Blit(this Framebuffer target, Framebuffer source, int sx, int sy, int width, int height, int x, int y, bool flipX = false)
    {
        var x0 = Math.Max(0, -x);
        var y0 = Math.Max(0, -y);
        var x1 = Math.Min(width, target.Width - x);
        var y1 = Math.Min(height, target.Height - y);
        for (var row = y0; row < y1; row++)
        {
            var from = source.Row(sy + row).Slice(sx, width);
            var to = target.Row(y + row);
            for (var column = x0; column < x1; column++)
            {
                var pixel = from[flipX ? width - 1 - column : column];
                if (pixel.A == 255)
                {
                    to[x + column] = pixel;
                }
                else if (pixel.A > 0)
                {
                    to[x + column] = Rgba32.Lerp(to[x + column], pixel, pixel.A + (pixel.A >> 7));
                }
            }
        }
    }

    // The floor of sqrt(r^2 - dy^2 + 0.8r): the root's floor ignores the fraction of 0.8r.
    private static int HalfWidth(int radius, int dy) => (int)IntMath.Sqrt((radius * radius) - (dy * dy) + (radius * 4 / 5));

    private static Rgba32 AddScaled(Rgba32 pixel, Rgba32 color, int amount) => new(
        (byte)Math.Min(255, pixel.R + ((color.R * amount) >> 8)),
        (byte)Math.Min(255, pixel.G + ((color.G * amount) >> 8)),
        (byte)Math.Min(255, pixel.B + ((color.B * amount) >> 8)),
        pixel.A);
}
