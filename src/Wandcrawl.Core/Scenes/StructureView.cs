using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The props of a Structure and their glow: statues, and braziers, burning while lit. Their light is
/// baked into the <see cref="LightField"/> with the shadows round it, a flame's waver moving on top,
/// and each prop's footprint stops light as a statue does, or casts a short shadow.
/// </summary>
internal sealed class StructureView
{
    private const int FlameTicks = 9;

    // Props this far outside the view can still cast light into the Chunks round it.
    private const int Reach = 256;
    private const int BrazierRadius = 40;
    private static readonly Rgba32 BrazierLight = LightColors.Dimmed(LightColors.Fire, 190);

    private readonly int _brazier;
    private readonly int _statue;
    private readonly int[] _flames;

    public StructureView(SpriteAtlas atlas)
    {
        _brazier = atlas.IndexOf(SpriteNames.Brazier);
        _statue = atlas.IndexOf(SpriteNames.Statue);
        _flames = [.. Enumerable.Range(0, SpriteNames.BrazierFrames).Select(f => atlas.IndexOf(SpriteNames.BrazierLit(f)))];
    }

    /// <summary>Queues the props of <paramref name="script"/> near the view of <paramref name="camera"/>.</summary>
    /// <param name="lit">Whether the braziers burn.</param>
    /// <param name="tick">Ticks so far, for the flames.</param>
    public void Queue(WorldRenderer renderer, Camera camera, int width, int height, StructureScript script, bool lit, long tick) =>
        Queue(renderer, camera, width, height, script.Props, lit, tick);

    /// <summary>Queues <paramref name="props"/> near the view of <paramref name="camera"/>.</summary>
    public void Queue(WorldRenderer renderer, Camera camera, int width, int height, IReadOnlyList<Prop> props, bool lit, long tick)
    {
        var sprites = renderer.Sprites;
        foreach (var prop in props)
        {
            if (prop.X < camera.Left - Reach || prop.X > camera.Left + width + Reach || prop.Y < camera.Top - Reach || prop.Y > camera.Top + height + Reach)
            {
                continue;
            }

            var field = renderer.Lights.Field;
            switch (prop.Kind)
            {
                case PropKind.Statue:
                    sprites.Add(_statue, prop.X, prop.Y);
                    field.AddFootprint(new CellBox(prop.X - 3, prop.Y - 2, prop.X + 3, prop.Y), Shade.Tall);
                    break;
                default:
                    var frame = (int)((((tick / FlameTicks) + prop.X + prop.Y) % SpriteNames.BrazierFrames) + SpriteNames.BrazierFrames) % SpriteNames.BrazierFrames;
                    sprites.Add(lit ? _flames[frame] : _brazier, prop.X, prop.Y);
                    field.AddFootprint(new CellBox(prop.X - 3, prop.Y - 2, prop.X + 3, prop.Y), Shade.Low);
                    if (lit)
                    {
                        // Cast from above the bowl, so the brazier's own foot does not hold its light.
                        field.AddPoint(prop.X, prop.Y - 3, BrazierRadius, BrazierLight, 200);
                        renderer.Lights.Add(prop.X, prop.Y - 9, 10, BrazierLight, 80 + (2 * Waver(prop, tick)));
                    }

                    break;
            }
        }
    }

    /// <summary>A flame's waver, 0 to 40, new every few ticks, from the tick alone.</summary>
    private static int Waver(Prop prop, long tick) => (int)(Noise.Hash(0x5eed, prop.X + (int)(tick / 4), prop.Y) % 41);
}
