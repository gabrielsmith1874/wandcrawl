using System.Runtime.InteropServices;

namespace Wandcrawl.Core.Raster;

/// <summary>One 8-bit-per-channel color. Memory layout is R, G, B, A so a span of these is RGBA32 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
public readonly record struct Rgba32(byte R, byte G, byte B, byte A = 255)
{
    public static readonly Rgba32 Transparent = new(0, 0, 0, 0);
    public static readonly Rgba32 Black = new(0, 0, 0);
    public static readonly Rgba32 White = new(255, 255, 255);

    /// <summary>An opaque color from 0xRRGGBB, so palettes read like hex codes.</summary>
    public static Rgba32 FromRgb(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    /// <summary>Mixes the color channels toward <paramref name="to"/> by <paramref name="amount"/>/256; alpha stays <paramref name="from"/>'s.</summary>
    public static Rgba32 Lerp(Rgba32 from, Rgba32 to, int amount) =>
        new(Mix(from.R, to.R, amount), Mix(from.G, to.G, amount), Mix(from.B, to.B, amount), from.A);

    private static byte Mix(byte from, byte to, int amount) => (byte)(from + (((to - from) * amount) >> 8));
}
