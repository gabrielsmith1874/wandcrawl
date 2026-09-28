using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Sprite palette: every color an Art Script may use, as Ramps from dark to light. Warm light
/// sources (gold, fire, the staff) stand against cool violet shadows; each ramp's darkest color
/// leans toward violet so shadows share one hue.
/// </summary>
public static class Palette
{
    public static readonly Rgba32 Outline = Rgba32.FromRgb(0x0e0a16);

    public static readonly Ramp Night = Ramp.Of(0x120e1e, 0x1e1830, 0x2c2444, 0x3e345c, 0x544a78);
    public static readonly Ramp Robe = Ramp.Of(0x16142e, 0x221f4a, 0x302d6a, 0x44428e, 0x5e62b4, 0x8a94d8);
    public static readonly Ramp Hat = Ramp.Of(0x140c26, 0x22143e, 0x34205c, 0x4a307e, 0x6446a2, 0x8a6ec8);

    public static readonly Ramp Gold = Ramp.Of(0x4a2a18, 0x8a5a24, 0xc8903a, 0xf0c860, 0xfff0b0);
    public static readonly Ramp Skin = Ramp.Of(0x4a2a34, 0x8a5456, 0xc8886e, 0xecbc94);
    public static readonly Ramp Bone = Ramp.Of(0x3a3650, 0x6e6c86, 0xa8a6b8, 0xdcdae2, 0xfaf8f2);
    public static readonly Ramp Wood = Ramp.Of(0x1e1218, 0x3a2220, 0x5e3a28, 0x8a5a36, 0xb4804c);
    public static readonly Ramp Fire = Ramp.Of(0x4a1418, 0x8a2a2a, 0xc8442a, 0xf07a34, 0xffb24a, 0xffe07a, 0xfff6c8);
    public static readonly Ramp Frost = Ramp.Of(0x16203e, 0x223e72, 0x2e6aa4, 0x4c9cc8, 0x94d4ec, 0xe6fbff);
    public static readonly Ramp Stone = Ramp.Of(0x16141e, 0x2a2836, 0x42404e, 0x5e5c6c, 0x7e7c8c, 0xa6a4b2, 0xd0cfd8);
    public static readonly Ramp Moss = Ramp.Of(0x142018, 0x1e3624, 0x2e5030, 0x46703a, 0x6a944a);
    public static readonly Ramp Blood = Ramp.Of(0x1c0a14, 0x3a0f20, 0x62182c, 0x8e2636, 0xbe4444, 0xe07a5e);
    public static readonly Ramp Rust = Ramp.Of(0x24120e, 0x4a2216, 0x76381e, 0xa6582a, 0xd08a44, 0xf0c078);
    /// <summary>Spell light: the violet of a Spark Bolt, burning to a white core.</summary>
    public static readonly Ramp Arcane = Ramp.Of(0x24123e, 0x3e2070, 0x6236a8, 0x8e5ad6, 0xbc92f4, 0xe6d6ff);

    /// <summary>Bile: the sickly green of the spitter's hide and the glob it fires.</summary>
    public static readonly Ramp Bile = Ramp.Of(0x16200e, 0x2a3a14, 0x46601c, 0x6c8a26, 0x9cb838, 0xd2e070);

    /// <summary>The hot pink rim of everything an enemy fires, a hue no Spell uses, so enemy fire never reads as the Wizard's.</summary>
    public static readonly Ramp Threat = Ramp.Of(0x3a0a24, 0x7a1440, 0xc41e5a, 0xff3c78, 0xff8cb0);

    /// <summary>Sodden grave cloth and rotted hide: a cold, sickly grey-green for the crypt's dead.</summary>
    public static readonly Ramp Grave = Ramp.Of(0x14121c, 0x20222c, 0x2e3638, 0x44504a, 0x62705e, 0x8a9882);

    /// <summary>Cinder and ash: the warm charcoal of the Ember Depths' dead, from burnt black to pale ash.</summary>
    public static readonly Ramp Cinder = Ramp.Of(0x140e10, 0x261a1a, 0x3a2a28, 0x544038, 0x76604e, 0x9e8a76, 0xc8b8a4);

    /// <summary>Lightning: the electric blue of the Storm Foundry, from a deep night blue to a blue-white arc.</summary>
    public static readonly Ramp Storm = Ramp.Of(0x10183a, 0x1e3070, 0x3656b8, 0x6a8cf0, 0xa8c4ff, 0xe0ecff);

    public static readonly Ramp Panel = Ramp.Of(0x0c0a14, 0x14101e, 0x1c1628, 0x282036, 0x3a3048, 0x564866);

    /// <summary>The two colors of a hit flash, shade then light: tinted near-whites, so pure white stays for tiny sparks.</summary>
    public static readonly Ramp Flash = Ramp.Of(0xe8d0e0, 0xfff4f8);

    /// <summary>Every color of every Ramp above, plus <see cref="Outline"/>.</summary>
    public static IReadOnlyList<Rgba32> Colors { get; } =
    [
        Outline,
        .. new[] { Night, Robe, Hat, Gold, Skin, Bone, Wood, Fire, Frost, Stone, Moss, Blood, Rust, Grave, Cinder, Storm, Arcane, Panel, Flash, Bile, Threat }
            .SelectMany(r => Enumerable.Range(0, r.Count).Select(i => r[i])),
    ];
}
