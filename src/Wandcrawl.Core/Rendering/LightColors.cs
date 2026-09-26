using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The colors lights are given: each flame and glow by the temperature of what burns or shines (a
/// candle and fire warm, the moon and crystals cool).
/// </summary>
public static class LightColors
{
    // The color of a glowing body at a temperature, from a table of Kelvin and sRGB, blended between rows.
    private static readonly (int Kelvin, Rgba32 Color)[] Glow =
    [
        (1000, new(255, 56, 0)),
        (1500, new(255, 109, 0)),
        (1900, new(255, 131, 20)),
        (2400, new(255, 155, 60)),
        (3000, new(255, 180, 107)),
        (4000, new(255, 209, 163)),
        (5500, new(255, 236, 224)),
        (6600, new(255, 249, 253)),
        (8000, new(227, 233, 255)),
        (10000, new(204, 219, 255)),
        (15000, new(181, 205, 255)),
    ];

    /// <summary>A candle's flame.</summary>
    public static Rgba32 Candle { get; } = Kelvin(1900);

    /// <summary>An oil lantern, a little whiter than a bare flame.</summary>
    public static Rgba32 Lantern { get; } = Kelvin(2400);

    /// <summary>A wood fire or a brazier.</summary>
    public static Rgba32 Fire { get; } = Kelvin(1500);

    /// <summary>Moonlight, as the eye sees it at night: a cold blue.</summary>
    public static Rgba32 Moon { get; } = new(150, 180, 255);

    /// <summary>A glowing crystal or glass.</summary>
    public static Rgba32 Crystal { get; } = Kelvin(15000);

    /// <summary>The color of a body glowing at <paramref name="kelvin"/>, from deep red embers at 1000 to blue white.</summary>
    public static Rgba32 Kelvin(int kelvin)
    {
        if (kelvin <= Glow[0].Kelvin)
        {
            return Glow[0].Color;
        }

        for (var i = 1; i < Glow.Length; i++)
        {
            if (kelvin <= Glow[i].Kelvin)
            {
                var (from, to) = (Glow[i - 1], Glow[i]);
                return Rgba32.Lerp(from.Color, to.Color, (kelvin - from.Kelvin) * 256 / (to.Kelvin - from.Kelvin));
            }
        }

        return Glow[^1].Color;
    }

    /// <summary><paramref name="color"/> at <paramref name="brightness"/>/256.</summary>
    public static Rgba32 Dimmed(Rgba32 color, int brightness) =>
        new((byte)(color.R * brightness >> 8), (byte)(color.G * brightness >> 8), (byte)(color.B * brightness >> 8));
}
