using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The props of a Structure and their glow: statues, braziers, torches and candles burning while lit,
/// glowing mushrooms, and the rest of a Room's dressing, standing, hung on a wall or lying flat. Their
/// light is baked into the <see cref="LightField"/> with the shadows round it; at full lighting detail
/// part of a flame's light is cast live instead, wavering and swaying with the flame, so its pool and
/// shadows breathe. Each standing prop's footprint stops light as a statue does, or casts a short shadow.
/// A prop lying flat is hidden while a Material covers the Cell it lies on.
/// </summary>
internal sealed class StructureView
{
    private const int FlameTicks = 9;

    // Of a flame's light, the share in percent cast live and wavering; the rest is baked. Together they average what it bakes alone.
    private const int LiveShare = 50;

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
        // The throne glows warm in its own light, so the dais is the brightest part of the hall.
        _looks[(int)PropKind.Throne] = new(One(SpriteNames.Throne), -1, SpriteLayer.Standing, 12, Shade.Tall, new(44, fire, 170, 6, 0));
        _looks[(int)PropKind.Pillar] = new(One(SpriteNames.Pillar), -1, SpriteLayer.Standing, 8, Shade.Tall, default);
        _looks[(int)PropKind.HornedStatue] = new(One(SpriteNames.HornedStatue), -1, SpriteLayer.Standing, 10, Shade.Tall, default);
        _looks[(int)PropKind.FireBowl] = new(Frames(SpriteNames.FireBowl, SpriteNames.FlameFrames), -1, SpriteLayer.Standing, 6, Shade.Low, new(64, fire, 185, -2, 22));
        _looks[(int)PropKind.Candelabra] = new(Frames(SpriteNames.Candelabra, SpriteNames.FlameFrames), -1, SpriteLayer.Standing, 0, none, new(40, LightColors.Dimmed(LightColors.Candle, 190), 200, -2, 18));
        _looks[(int)PropKind.HallWindow] = new(One(SpriteNames.HallWindow), -1, SpriteLayer.Scenery, 0, none, new(52, LightColors.Dimmed(LightColors.Moon, 200), 160, 14, 0));
        _looks[(int)PropKind.Seal] = new(One(SpriteNames.Seal), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.Runner] = new(One(SpriteNames.Runner), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.Blood] = new(One(SpriteNames.Blood), -1, SpriteLayer.Ground, 0, none, default);
        _looks[(int)PropKind.EggSac] = new(One(SpriteNames.EggSac), -1, SpriteLayer.Standing, 4, Shade.Low, default);
        _looks[(int)PropKind.Stall] = new(One(SpriteNames.Stall), -1, SpriteLayer.Standing, Shop.Apart + 16, Shade.Low, default);
        _looks[(int)PropKind.Shopkeeper] = new(Frames(SpriteNames.Shopkeeper, SpriteNames.ShopkeeperFrames), -1, SpriteLayer.Standing, 0, none, default);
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
            if (!burning || light.Radius == 0)
            {
                continue;
            }

            var (x, y) = (prop.X, prop.Y + light.Rise);
            if (light.Flame == 0)
            {
                field.AddPoint(x, y, light.Radius, light.Color, light.Strength);
                continue;
            }

            var seed = (int)Noise.Hash(0x5eed, prop.X, prop.Y);
            var waver = FlameLight.Strength(seed, tick);
            renderer.Lights.Add(prop.X, prop.Y - light.Flame, 10, light.Color, 100 * waver / 256);

            // Only while the frame has shadows to spare, or the live part would light through walls.
            if (renderer.Lights.Detail != LightingDetail.High)
            {
                field.AddPoint(x, y, light.Radius, light.Color, light.Strength);
                continue;
            }

            field.AddPoint(x, y, light.Radius, light.Color, light.Strength * (100 - LiveShare) / 100);

            // Seen from the baked light's Cell, a Cell off it at most and a Cell narrower, so both share one sight.
            var (dx, dy) = (Sway(seed + 1, tick), Sway(seed + 2, tick));
            var live = light.Strength * LiveShare / 100 * waver / 256;
            renderer.Lights.AddShadowedOnly(x + dx, y + dy, light.Radius - Math.Max(Math.Abs(dx), Math.Abs(dy)), FlameLight.Color(light.Color, waver), live, (x, y));
        }
    }

    /// <summary>A flame's sway on one axis, -1, 0 or 1 Cells, drifting smoothly with the tick.</summary>
    private static int Sway(int seed, long tick) => (Noise.Value((ulong)(uint)seed, (int)tick, 0, 3) * 3 >> 8) - 1;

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
