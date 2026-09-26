using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// Where an Art Script draws one Sprite. Surfaces are shaded along a <see cref="Ramp"/> by a tone
/// from 0 (darkest) to 1 (lightest), lit from the top left and toward the viewer. Tones fall into
/// clean bands of ramp colors with a narrow ordered-dither seam between bands, so the result is
/// palette pixels only. Finish with <see cref="Outline"/>.
/// </summary>
public sealed class Canvas
{
    // Light from the top left and toward the viewer, normalized.
    private const double LightX = -0.5;
    private const double LightY = -0.62;
    private const double LightToward = 0.6;

    /// <summary>Share of a step between two ramp colors that is dithered; the rest is solid.</summary>
    private const double Seam = 0.34;

    // The ramp and tone each shaded pixel was put with, so a rim light can lift it later.
    private readonly Ramp?[] _ramps;
    private readonly double[] _tones;

    public Canvas(int width, int height)
    {
        Pixels = new Framebuffer(width, height);
        Pixels.Clear(Rgba32.Transparent);
        _ramps = new Ramp?[width * height];
        _tones = new double[width * height];
    }

    public Framebuffer Pixels { get; }

    public int Width => Pixels.Width;

    public int Height => Pixels.Height;

    public bool Filled(int x, int y) => Pixels.Contains(x, y) && Pixels[x, y].A > 0;

    public Rgba32 Get(int x, int y) => Pixels.Contains(x, y) ? Pixels[x, y] : Rgba32.Transparent;

    public void Set(int x, int y, Rgba32 color) => Mark(x, y, color, null, 0);

    public void Erase(int x, int y) => Mark(x, y, Rgba32.Transparent, null, 0);

    /// <summary>The ramp color for <paramref name="tone"/> at pixel (x, y): solid bands with a dithered seam between them.</summary>
    public static Rgba32 Tone(Ramp ramp, double tone, int x, int y)
    {
        var scaled = Math.Clamp(tone, 0, 1) * (ramp.Count - 1);
        var index = (int)scaled;
        var fraction = scaled - index;
        var low = 0.5 - (Seam / 2);
        if (fraction <= low)
        {
            return ramp[index];
        }

        if (fraction >= 1 - low)
        {
            return ramp[index + 1];
        }

        var within = (fraction - low) / Seam;
        return ramp[within * Bayer.Thresholds > Bayer.Threshold(x, y) + 0.5 ? index + 1 : index];
    }

    public void Put(int x, int y, Ramp ramp, double tone) => Mark(x, y, Tone(ramp, tone, x, y), ramp, tone);

    /// <summary>
    /// A rim light: every shaded pixel on the silhouette's top or left edge is lifted by
    /// <paramref name="lift"/> along its ramp, so overlapping figures stay apart. Call before <see cref="Outline"/>.
    /// </summary>
    public void Rim(double lift = 0.3)
    {
        var edge = new List<(int X, int Y)>();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (_ramps[(y * Width) + x] is not null && (!Filled(x - 1, y) || !Filled(x, y - 1)))
                {
                    edge.Add((x, y));
                }
            }
        }

        foreach (var (x, y) in edge)
        {
            var i = (y * Width) + x;
            Put(x, y, _ramps[i]!, _tones[i] + lift);
        }
    }

    private void Mark(int x, int y, Rgba32 color, Ramp? ramp, double tone)
    {
        if (!Pixels.Contains(x, y))
        {
            return;
        }

        Pixels[x, y] = color;
        _ramps[(y * Width) + x] = ramp;
        _tones[(y * Width) + x] = tone;
    }

    /// <summary>How brightly a surface with normal (nx, ny, nz) is lit, 0 to 1.</summary>
    public static double Lambert(double nx, double ny, double nz)
    {
        var length = Math.Sqrt((nx * nx) + (ny * ny) + (nz * nz));
        return length == 0 ? 0 : Math.Max(0, ((nx * LightX) + (ny * LightY) + (nz * LightToward)) / length);
    }

    /// <summary>
    /// A lit ellipsoid centered on (cx, cy): a ball, head, fist or blob. <paramref name="ambient"/> is
    /// the tone in full shadow; <paramref name="bias"/> is added everywhere.
    /// </summary>
    public void Ball(double cx, double cy, double rx, double ry, Ramp ramp, double ambient = 0.18, double bias = 0)
    {
        for (var y = (int)Math.Floor(cy - ry); y <= (int)Math.Ceiling(cy + ry); y++)
        {
            for (var x = (int)Math.Floor(cx - rx); x <= (int)Math.Ceiling(cx + rx); x++)
            {
                var nx = (x + 0.5 - cx) / rx;
                var ny = (y + 0.5 - cy) / ry;
                var d = (nx * nx) + (ny * ny);
                if (d > 1)
                {
                    continue;
                }

                var light = Lambert(nx, ny, Math.Sqrt(1 - d));
                Put(x, y, ramp, ambient + ((1 - ambient) * light) + bias);
            }
        }
    }

    /// <summary>
    /// A lit upright body between rows <paramref name="top"/> and <paramref name="bottom"/> whose half
    /// width runs from <paramref name="topHalf"/> to <paramref name="bottomHalf"/> around column
    /// <paramref name="cx"/>: a robe, a column, a torso. Shaded as a cone, round across and leaning back.
    /// </summary>
    public void Cone(double cx, int top, int bottom, double topHalf, double bottomHalf, Ramp ramp, double ambient = 0.18, double bias = 0)
    {
        for (var y = top; y <= bottom; y++)
        {
            var t = bottom == top ? 0 : (double)(y - top) / (bottom - top);
            var half = topHalf + ((bottomHalf - topHalf) * t);
            for (var x = (int)Math.Floor(cx - half); x <= (int)Math.Ceiling(cx + half); x++)
            {
                var nx = (x + 0.5 - cx) / Math.Max(half, 0.5);
                if (Math.Abs(nx) > 1)
                {
                    continue;
                }

                var light = Lambert(nx, -0.25, Math.Sqrt(1 - (nx * nx)));
                Put(x, y, ramp, ambient + ((1 - ambient) * light) + bias - (0.12 * t));
            }
        }
    }

    /// <summary>Fills every pixel where <paramref name="inside"/> holds, with the tone <paramref name="tone"/> gives it.</summary>
    public void Fill(Func<int, int, bool> inside, Ramp ramp, Func<int, int, double> tone)
    {
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (inside(x, y))
                {
                    Put(x, y, ramp, tone(x, y));
                }
            }
        }
    }

    /// <summary>A filled polygon (even-odd, sampled at pixel centers), shaded by <paramref name="tone"/>.</summary>
    public void Polygon(ReadOnlySpan<(double X, double Y)> points, Ramp ramp, Func<int, int, double> tone)
    {
        var copy = points.ToArray();
        Fill((x, y) => Inside(copy, x + 0.5, y + 0.5), ramp, tone);
    }

    public static bool Inside((double X, double Y)[] points, double x, double y)
    {
        var inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            var (xi, yi) = points[i];
            var (xj, yj) = points[j];
            if ((yi > y) != (yj > y) && x < ((xj - xi) * (y - yi) / (yj - yi)) + xi)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    public void Rect(int x, int y, int width, int height, Rgba32 color)
    {
        for (var row = y; row < y + height; row++)
        {
            for (var column = x; column < x + width; column++)
            {
                Set(column, row, color);
            }
        }
    }

    /// <summary>A one-pixel line, both ends included (Bresenham, as <see cref="Primitives.Line"/>).</summary>
    public void Line(int x0, int y0, int x1, int y1, Rgba32 color)
    {
        var (dx, dy) = (Math.Abs(x1 - x0), -Math.Abs(y1 - y0));
        var (sx, sy) = (x0 < x1 ? 1 : -1, y0 < y1 ? 1 : -1);
        var error = dx + dy;
        while (true)
        {
            Set(x0, y0, color);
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

    /// <summary>Draws a small bitmap: each character maps to a color through <paramref name="colors"/>; '.' is left alone.</summary>
    public void Stamp(int x, int y, string[] rows, Func<char, Rgba32?> colors)
    {
        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                if (rows[row][column] != '.' && colors(rows[row][column]) is { } color)
                {
                    Set(x + column, y + row, color);
                }
            }
        }
    }

    /// <summary>
    /// Rings the silhouette with <paramref name="color"/>: every empty pixel beside a filled one (and,
    /// when <paramref name="corners"/>, diagonal to one) is set.
    /// </summary>
    public void Outline(Rgba32 color, bool corners = false)
    {
        var marks = new List<(int X, int Y)>();
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (Filled(x, y))
                {
                    continue;
                }

                var near = Filled(x - 1, y) || Filled(x + 1, y) || Filled(x, y - 1) || Filled(x, y + 1)
                    || (corners && (Filled(x - 1, y - 1) || Filled(x + 1, y - 1) || Filled(x - 1, y + 1) || Filled(x + 1, y + 1)));
                if (near)
                {
                    marks.Add((x, y));
                }
            }
        }

        foreach (var (x, y) in marks)
        {
            Set(x, y, color);
        }
    }

    /// <summary>
    /// A copy the same size with what is drawn here (its filled bounds) turned <paramref name="quarters"/>
    /// quarter turns clockwise and stretched into the box at (<paramref name="left"/>, <paramref name="top"/>),
    /// nearest pixel. Shading keeps its ramps, so a rim light still lifts it.
    /// </summary>
    public Canvas Fitted(int left, int top, int width, int height, int quarters = 0)
    {
        var (x0, y0, x1, y1) = (Width, Height, -1, -1);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (Filled(x, y))
                {
                    (x0, y0, x1, y1) = (Math.Min(x0, x), Math.Min(y0, y), Math.Max(x1, x), Math.Max(y1, y));
                }
            }
        }

        var fit = new Canvas(Width, Height);
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var (u, v) = ((x + 0.5) / width, (y + 0.5) / height);
                (u, v) = (quarters & 3) switch { 1 => (v, 1 - u), 2 => (1 - u, 1 - v), 3 => (1 - v, u), _ => (u, v) };
                var sx = x0 + (int)(u * (x1 - x0 + 1));
                var sy = y0 + (int)(v * (y1 - y0 + 1));
                var i = (sy * Width) + sx;
                if (_ramps[i] is { } ramp)
                {
                    fit.Put(left + x, top + y, ramp, _tones[i]);
                }
                else if (Filled(sx, sy))
                {
                    fit.Set(left + x, top + y, Pixels[sx, sy]);
                }
            }
        }

        return fit;
    }

    /// <summary>A copy for the tick an enemy is hit: the outline kept, everything inside it pale.</summary>
    public Canvas Flash(Rgba32 outline)
    {
        var flash = new Canvas(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var c = Get(x, y);
                if (c.A == 0)
                {
                    continue;
                }

                var luma = (c.R * 3) + (c.G * 6) + c.B;
                flash.Set(x, y, c == outline ? outline : Palette.Flash[luma > 900 ? 1 : 0]);
            }
        }

        return flash;
    }
}
