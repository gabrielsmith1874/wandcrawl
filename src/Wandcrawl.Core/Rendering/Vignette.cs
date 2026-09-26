using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Darkens the frame toward its edges in a few ordered-dithered steps, which frames the view
/// without a smooth gradient's new colors. The mask is built once per frame size.
/// </summary>
public sealed class Vignette
{
    private const int Steps = 6;

    private readonly Rgba32 _shade;
    private readonly int _maxAlpha;
    private byte[] _mask = [];
    private int _width;
    private int _height;

    /// <param name="shade">The color the edges darken toward.</param>
    /// <param name="maxAlpha">How far the corners go toward <paramref name="shade"/>, out of 256.</param>
    public Vignette(Rgba32 shade, int maxAlpha = 110)
    {
        _shade = shade;
        _maxAlpha = maxAlpha;
    }

    /// <summary>Darkens the frame, at <paramref name="strength"/> out of 256 of the full vignette.</summary>
    public void Apply(Framebuffer target, int strength = 256)
    {
        Prepare(target);
        ApplyRows(target, 0, target.Height, strength);
    }

    /// <summary>Builds the mask for the frame size, for <see cref="ApplyRows"/>.</summary>
    internal void Prepare(Framebuffer target)
    {
        if (target.Width != _width || target.Height != _height)
        {
            Build(target.Width, target.Height);
        }
    }

    /// <summary>Darkens frame rows [<paramref name="top"/>, <paramref name="bottom"/>) after <see cref="Prepare"/>.</summary>
    internal void ApplyRows(Framebuffer target, int top, int bottom, int strength = 256)
    {
        var pixels = target.Pixels;
        var alpha = _maxAlpha * Math.Clamp(strength, 0, 256) / 256;
        for (var i = top * target.Width; i < bottom * target.Width; i++)
        {
            var step = _mask[i];
            if (step > 0)
            {
                pixels[i] = Rgba32.Lerp(pixels[i], _shade, step * alpha / Steps);
            }
        }
    }

    private void Build(int width, int height)
    {
        _width = width;
        _height = height;
        _mask = new byte[width * height];
        var rx = (long)width * width * 36 / 100;
        var ry = (long)height * height * 44 / 100;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                // Squared elliptical distance from the center in 1/256 steps; darkening starts at 60% of it.
                var dx = (long)((2 * x) - width + 1) * ((2 * x) - width + 1) / 4;
                var dy = (long)((2 * y) - height + 1) * ((2 * y) - height + 1) / 4;
                var d = (int)((dx * 256 / rx) + (dy * 256 / ry));
                var t = Math.Max(0, d - 154) * Steps * 16 / 164;
                var step = (t + Bayer.Threshold(x, y)) / Bayer.Thresholds;
                _mask[(y * width) + x] = (byte)Math.Min(step, Steps);
            }
        }
    }
}
