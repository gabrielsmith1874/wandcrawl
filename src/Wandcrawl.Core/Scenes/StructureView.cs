using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The props of a Structure and their glow: statues, braziers, torches and candles burning while lit,
/// glowing mushrooms, and the rest of a Room's dressing, standing, hung on a wall or lying flat. Their
/// light is baked into the <see cref="LightField"/> with the shadows round it, a flame's waver moving
/// on top, and each standing prop's footprint stops light as a statue does, or casts a short shadow.
/// A prop lying flat is hidden while a Material covers the Cell it lies on.
/// </summary>
internal sealed class StructureView
{
    private const int FlameTicks = 9;

    // Props this far outside the view can still cast light into the Chunks round it.
    private const int Reach = 256;

    private readonly Look[] _looks;

    public StructureView(SpriteAtlas atlas)
    {
        int[] Frames(Func<int, string> name, int count) => [.. Enumerable.Range(0, count).Select(f => atlas.IndexOf(name(f)))];
        int[] One(string name) => [atlas.IndexOf(name)];
        var fire = LightColors.Dimmed(LightColors.Fire, 190);
        var none = default(Shade?);
        _looks = new Look[Enum.GetValues<PropKind>().Length];
        _looks[(int)PropKind.Brazier] = new(Frames(SpriteNames.BrazierLit, SpriteNames.BrazierFrames), atlas.IndexOf(SpriteNames.Brazier), SpriteLayer.Standing, 3, Shade.Low, new(40, fire, 200, -3, 9));
        _looks[(int)PropKind.Statue] = new(One(SpriteNames.Statue), -1, SpriteLayer.Standing, 3, Shade.Tall, default);
        _looks[(int)PropKind.Banner] = new(One(SpriteNames.Banner), -1, SpriteLayer.Scenery, 0, none, default);

        // A torch's flame is on the wall's face; its light is cast from the foot of the wall, where the wall's own Cells cannot shade it.
        _looks[(int)PropKind.Torch] = new(Frames(SpriteNames.Torch, SpriteNames.FlameFrames), -1, SpriteLayer.Scenery, 0, none, new(46, LightColors.Dimmed(LightColors.Fire, 170), 190, 2, 12));
        _looks[(int)PropKind.Candles] = new(Frames(SpriteNames.Candles, SpriteNames.FlameFrames), -1, SpriteLayer.Standing, 0, none, new(26, LightColors.Dimmed(LightColors.Candle, 170), 170, -2, 0));
        _looks[(int)PropKind.Urn] = new(One(SpriteNames.Urn), -1, SpriteLayer.Standing, 3, Shade.Low, default);
        _looks[(int)PropKind.Coffin] = new(One(SpriteNames.Coffin), -1, SpriteLayer.Standing, 6, Shade.Low, default);
        _looks[(int)PropKind.Barrel] = new(One(SpriteNames.Barrel), -1, SpriteLayer.Standing, 4, Shade.Low, default);
        _looks[(int)PropKind.Crates] = new(One(SpriteNames.Crates), -1, SpriteLayer.Standing, 7, Shade.Low, default);
        _looks[(int)PropKind.Stalagmite] = new(One(SpriteNames.Stalagmite), -1, SpriteLayer.Standing, 3, Shade.Tall, default);
        _looks[(int)PropKind.Mushrooms] = new(One(SpriteNames.Mushrooms), -1, SpriteLayer.Standing, 0, none, new(22, new(80, 190, 220), 150, -3, 0));
        _looks[(int)PropKind.Reeds] = new(One(SpriteNames.Reeds), -1, SpriteLayer.Standing, 0, none, default);
        _looks[(int)PropKind.EggSac] = new(One(SpriteNames.EggSac), -1, SpriteLayer.Standing, 4, Shade.Low, default);
        _looks[(int)PropKind.Web] = new(One(SpriteNames.Web), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.Bones] = new(One(SpriteNames.Bones), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.Crack] = new(One(SpriteNames.Crack), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.Rug] = new(One(SpriteNames.Rug), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.Pebbles] = new(One(SpriteNames.Pebbles), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.CobwebLeft] = new(One(SpriteNames.Cobweb), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.CobwebRight] = _looks[(int)PropKind.CobwebLeft] with { Flip = true };
    }

    /// <summary>Queues the props of <paramref name="script"/> near the view of <paramref name="camera"/>.</summary>
    /// <param name="lit">Whether the braziers burn.</param>
    /// <param name="tick">Ticks so far, for the flames.</param>
    public void Queue(WorldRenderer renderer, Camera camera, int width, int height, StructureScript script, bool lit, long tick) =>
        Queue(renderer, camera, width, height, script.Props, lit, tick);

    /// <summary>Queues <paramref name="props"/> near the view of <paramref name="camera"/>; one lying flat on a Cell of <paramref name="layer"/> that a Material now covers is hidden.</summary>
    public void Queue(WorldRenderer renderer, Camera camera, int width, int height, IReadOnlyList<Prop> props, bool lit, long tick, MaterialLayer? layer = null)
    {
        var (sprites, field) = (renderer.Sprites, renderer.Lights.Field);
        for (var i = 0; i < props.Count; i++)
        {
            var prop = props[i];
            if (prop.X < camera.Left - Reach || prop.X > camera.Left + width + Reach || prop.Y < camera.Top - Reach || prop.Y > camera.Top + height + Reach)
            {
                continue;
            }

            var look = _looks[(int)prop.Kind];
            if (look.Layer == SpriteLayer.Ground && layer is not null && (!layer.TryGetCell(prop.X, prop.Y, out var under) || !under.IsBare))
            {
                continue;
            }

            var burning = lit || look.Cold < 0;
            var frame = (int)((((tick / FlameTicks) + prop.X + prop.Y) % look.Frames.Length) + look.Frames.Length) % look.Frames.Length;
            sprites.Add(burning ? look.Frames[frame] : look.Cold, prop.X, prop.Y, look.Layer, look.Flip);
            if (look.Footprint is { } shade)
            {
                field.AddFootprint(new CellBox(prop.X - look.Half, prop.Y - 2, prop.X + look.Half, prop.Y), shade);
            }

            var light = look.Light;
            if (burning && light.Radius > 0)
            {
                field.AddPoint(prop.X, prop.Y + light.Rise, light.Radius, light.Color, light.Strength);
                if (light.Flame > 0)
                {
                    renderer.Lights.Add(prop.X, prop.Y - light.Flame, 10, light.Color, 80 + (2 * Waver(prop, tick)));
                }
            }
        }
    }

    /// <summary>A flame's waver, 0 to 40, new every few ticks, from the tick alone.</summary>
    private static int Waver(Prop prop, long tick) => (int)(Noise.Hash(0x5eed, prop.X + (int)(tick / 4), prop.Y) % 41);

    /// <summary>
    /// The light a prop gives while lit, baked into the Light Field: its reach, color and strength, cast
    /// from <see cref="Rise"/> Cells below its foot (negative is above, clear of its own footprint), and
    /// how high over its foot its flame wavers, 0 for a steady glow.
    /// </summary>
    private readonly record struct Glow(int Radius, Rgba32 Color, int Strength, int Rise, int Flame);

    /// <summary>How one kind of prop is drawn: its frames (animated while lit), its Sprite when cold (-1 for none), its layer, the half width of its footprint and how that stops light, and its light.</summary>
    private readonly record struct Look(int[] Frames, int Cold, SpriteLayer Layer, int Half, Shade? Footprint, Glow Light)
    {
        public bool Flip { get; init; }
    }
}
