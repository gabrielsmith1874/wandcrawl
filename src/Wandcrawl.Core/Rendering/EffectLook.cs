using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The colors of a family of VFX, darkest first as every Ramp is: a mote starts at the bright end and
/// cools toward the dark one as it ages. <see cref="Light"/> is the color its flashes cast.
/// </summary>
public sealed record EffectLook(Ramp Colors, Rgba32 Light)
{
    /// <summary>The violet of arcane Spells, burning to a white core.</summary>
    public static EffectLook Arcane { get; } = new(Ramp.Of(0x24123e, 0x3e2070, 0x6236a8, 0x8e5ad6, 0xbc92f4, 0xe6d6ff, 0xfff4f8), new(170, 120, 255));

    /// <summary>Fire: ember red through orange to a yellow-white core.</summary>
    public static EffectLook Fire { get; } = new(Ramp.Of(0x4a1418, 0x8a2a2a, 0xc8442a, 0xf07a34, 0xffb24a, 0xffe07a, 0xfff6c8), LightColors.Fire);

    /// <summary>Gold sparks, as metal struck.</summary>
    public static EffectLook Gold { get; } = new(Ramp.Of(0x4a2a18, 0x8a5a24, 0xc8903a, 0xf0c860, 0xfff0b0, 0xfffcf0), LightColors.Kelvin(3000));

    /// <summary>The icy cyan of a crystal, for a Payload released.</summary>
    public static EffectLook Crystal { get; } = new(Ramp.Of(0x16203e, 0x223e72, 0x2e6aa4, 0x4c9cc8, 0x94d4ec, 0xe6fbff), LightColors.Crystal);

    /// <summary>The electric blue of lightning, crackling to white.</summary>
    public static EffectLook Storm { get; } = new(Ramp.Of(0x10183a, 0x1e3070, 0x3656b8, 0x6a8cf0, 0xa8c4ff, 0xe0ecff, 0xffffff), new(150, 180, 255));

    /// <summary>The spitter's bile.</summary>
    public static EffectLook Bile { get; } = new(Ramp.Of(0x16200e, 0x2a3a14, 0x46601c, 0x6c8a26, 0x9cb838, 0xd2e070), new(160, 210, 80));

    /// <summary>Soot and smoke, cool grey-violet; it gives no light.</summary>
    public static EffectLook Smoke { get; } = new(Ramp.Of(0x16141e, 0x221f2c, 0x2e2a3a, 0x3e3a4c, 0x524e62, 0x6a6680), Rgba32.Black);

    /// <summary>Steam, pale and cool.</summary>
    public static EffectLook Steam { get; } = new(Ramp.Of(0x5e5c6c, 0x7e7c8c, 0xa6a4b2, 0xd0cfd8, 0xeceaf2), new(200, 210, 230));

    /// <summary>Shards of fired clay: the Palette's Rust without its highlight, which would read as a spark or fire.</summary>
    public static EffectLook Clay { get; } = new(Ramp.Of(0x24120e, 0x4a2216, 0x76381e, 0xa6582a, 0xd08a44), Rgba32.Black);

    /// <summary>Splinters of wood, the Palette's Wood.</summary>
    public static EffectLook Wood { get; } = new(Ramp.Of(0x1e1218, 0x3a2220, 0x5e3a28, 0x8a5a36, 0xb4804c), Rgba32.Black);

    /// <summary>Stone chips and dust.</summary>
    public static EffectLook Dust { get; } = new(Ramp.Of(0x16141e, 0x2a2836, 0x42404e, 0x5e5c6c, 0x7e7c8c, 0xa6a4b2), Rgba32.Black);

    /// <summary>Sand spraying up and drifting.</summary>
    public static EffectLook Sand { get; } = new(Ramp.Of(0x4a3a3a, 0x6e5646, 0x957654, 0xb8966a, 0xd2b482, 0xe8d4a4), Rgba32.Black);

    /// <summary>A look made from one color: from its shadow through it to a white-hot core, for content that names only a color, such as an Enemy Kind's Telegraph.</summary>
    public static EffectLook Of(Rgba32 color) => new(
        new Ramp(
            Rgba32.Lerp(color, Rgba32.Black, 200),
            Rgba32.Lerp(color, Rgba32.Black, 130),
            Rgba32.Lerp(color, Rgba32.Black, 60),
            color,
            Rgba32.Lerp(color, Rgba32.White, 110),
            Rgba32.Lerp(color, Rgba32.White, 210)),
        color);
}
