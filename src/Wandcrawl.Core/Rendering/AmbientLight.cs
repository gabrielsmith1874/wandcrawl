using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The light a frame is dimmed to before any light brings its colors back, each channel out of 255:
/// on ground open to the sky (<paramref name="Open"/>), in the moon's shadow or under a roof
/// (<paramref name="Shaded"/>), and for Sprites, which stay brighter so Entities read over the ground.
/// </summary>
public readonly record struct AmbientLight(Rgba32 Open, Rgba32 Shaded, Rgba32 SpriteOpen, Rgba32 SpriteShaded)
{
    /// <summary>A Run's cool dim dusk, so lights read as warm pools, and deeper and bluer in the shadow of walls, cliffs and rocks.</summary>
    public static readonly AmbientLight Dusk = new(new(172, 166, 198), new(112, 108, 150), new(222, 214, 236), new(186, 180, 214));

    /// <summary>A moonlit night: darker and bluer than the dusk, so every flame and spell carries far, with Sprites kept readable.</summary>
    public static readonly AmbientLight Night = new(new(136, 146, 196), new(80, 86, 136), new(204, 208, 236), new(176, 180, 218));

    /// <summary>A clear day: warm sunlight on open ground, and the cool blue of the sky in the shadow of walls, cliffs and rocks.</summary>
    public static readonly AmbientLight Day = new(new(250, 244, 230), new(128, 140, 184), new(255, 252, 244), new(198, 204, 228));

    /// <summary>The same light everywhere, open or shaded.</summary>
    public static AmbientLight Even(Rgba32 ground, Rgba32 sprites) => new(ground, ground, sprites, sprites);

    /// <summary><paramref name="amount"/>/256 of the way from <paramref name="from"/> to <paramref name="to"/>.</summary>
    public static AmbientLight Lerp(AmbientLight from, AmbientLight to, int amount) => new(
        Rgba32.Lerp(from.Open, to.Open, amount),
        Rgba32.Lerp(from.Shaded, to.Shaded, amount),
        Rgba32.Lerp(from.SpriteOpen, to.SpriteOpen, amount),
        Rgba32.Lerp(from.SpriteShaded, to.SpriteShaded, amount));
}
