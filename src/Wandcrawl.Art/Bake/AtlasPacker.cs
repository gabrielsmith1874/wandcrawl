using Wandcrawl.Art.Scripts;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Bake;

/// <summary>
/// Packs Sprites into one atlas on shelves: tallest first (ties by name), left to right, a pixel
/// apart. The order is fixed, so the same Sprites always give the same atlas.
/// </summary>
public static class AtlasPacker
{
    public const int Width = 512;
    private const int Gap = 1;

    public static SpriteAtlas Pack(IReadOnlyList<Sprite> sprites)
    {
        var placed = new Dictionary<string, (int X, int Y)>(StringComparer.Ordinal);
        var (x, y, shelf) = (0, 0, 0);
        foreach (var s in sprites.OrderByDescending(s => s.Pixels.Height).ThenBy(s => s.Name, StringComparer.Ordinal))
        {
            if (s.Pixels.Width > Width)
            {
                throw new ArgumentException($"Sprite '{s.Name}' is wider than the {Width}-pixel atlas.", nameof(sprites));
            }

            if (x + s.Pixels.Width > Width)
            {
                (x, y, shelf) = (0, y + shelf + Gap, 0);
            }

            placed.Add(s.Name, (x, y));
            x += s.Pixels.Width + Gap;
            shelf = Math.Max(shelf, s.Pixels.Height);
        }

        var pixels = new Framebuffer(Width, Math.Max(1, y + shelf));
        pixels.Clear(Rgba32.Transparent);
        var rects = new List<SpriteRect>(sprites.Count);
        foreach (var s in sprites)
        {
            var (px, py) = placed[s.Name];
            for (var row = 0; row < s.Pixels.Height; row++)
            {
                s.Pixels.Row(row).CopyTo(pixels.Row(py + row).Slice(px, s.Pixels.Width));
            }

            rects.Add(new SpriteRect(s.Name, px, py, s.Pixels.Width, s.Pixels.Height, s.PivotX, s.PivotY));
        }

        return new SpriteAtlas(pixels, rects);
    }
}
