using System.Globalization;
using System.Text;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Where one Sprite sits in an atlas. The pivot is the pixel, relative to the rectangle, that is
/// placed on the Entity's Cell, usually the middle of its feet.
/// </summary>
public readonly record struct SpriteRect(string Name, int X, int Y, int Width, int Height, int PivotX, int PivotY);

/// <summary>
/// Packed Sprite pixels plus the named rectangles that locate each Sprite. The baked atlas (a PNG
/// decoded outside Core, plus its manifest) and <see cref="PlaceholderAtlas"/> both end up as one of these.
/// </summary>
public sealed class SpriteAtlas
{
    public const string ManifestHeader = "sprite-atlas 1";

    private readonly SpriteRect[] _sprites;
    private readonly Dictionary<string, int> _byName = new(StringComparer.Ordinal);
    private readonly bool[] _outline;

    public SpriteAtlas(Framebuffer pixels, IReadOnlyList<SpriteRect> sprites)
    {
        Pixels = pixels;
        _sprites = [.. sprites];
        for (var i = 0; i < _sprites.Length; i++)
        {
            var r = _sprites[i];
            if (r.Width <= 0 || r.Height <= 0 || r.X < 0 || r.Y < 0 || r.X + r.Width > pixels.Width || r.Y + r.Height > pixels.Height)
            {
                throw new ArgumentException($"Sprite '{r.Name}' lies outside the {pixels.Width}x{pixels.Height} atlas.", nameof(sprites));
            }

            if (!_byName.TryAdd(r.Name, i))
            {
                throw new ArgumentException($"Sprite '{r.Name}' appears twice.", nameof(sprites));
            }
        }

        _outline = new bool[pixels.Width * pixels.Height];
        foreach (var r in _sprites)
        {
            for (var y = r.Y; y < r.Y + r.Height; y++)
            {
                for (var x = r.X; x < r.X + r.Width; x++)
                {
                    bool Clear(int nx, int ny) => nx < r.X || ny < r.Y || nx >= r.X + r.Width || ny >= r.Y + r.Height || pixels[nx, ny].A == 0;
                    _outline[(y * pixels.Width) + x] = pixels[x, y].A != 0 && (Clear(x - 1, y) || Clear(x + 1, y) || Clear(x, y - 1) || Clear(x, y + 1));
                }
            }
        }
    }

    public Framebuffer Pixels { get; }

    public IReadOnlyList<SpriteRect> Sprites => _sprites;

    public SpriteRect this[int index] => _sprites[index];

    public bool Contains(string name) => _byName.ContainsKey(name);

    /// <summary>Whether atlas pixel (<paramref name="x"/>, <paramref name="y"/>) is on the outline of its Sprite: opaque, next to a clear pixel or the Sprite's edge.</summary>
    public bool IsOutline(int x, int y) => _outline[(y * Pixels.Width) + x];

    /// <summary>Whether each of <paramref name="width"/> atlas pixels from (<paramref name="x"/>, <paramref name="y"/>) is on an outline, as <see cref="IsOutline"/>.</summary>
    internal ReadOnlySpan<bool> OutlineRow(int x, int y, int width) => _outline.AsSpan((y * Pixels.Width) + x, width);

    /// <summary>The index of a Sprite by name. Look it up once and keep the index; drawing takes indices.</summary>
    public int IndexOf(string name) =>
        _byName.TryGetValue(name, out var index)
            ? index
            : throw new KeyNotFoundException($"No sprite '{name}'. Known sprites: {string.Join(", ", _sprites.Select(r => r.Name))}.");

    /// <summary>Reads a manifest: the header line, then one <c>sprite name x y width height pivotX pivotY</c> line per Sprite. Blank lines and <c>#</c> comments are skipped.</summary>
    public static IReadOnlyList<SpriteRect> ParseManifest(string text)
    {
        var lines = text.Split('\n');
        var sprites = new List<SpriteRect>();
        var sawHeader = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (!sawHeader)
            {
                sawHeader = line == ManifestHeader ? true : throw new FormatException($"Line {i + 1}: expected '{ManifestHeader}'.");
                continue;
            }

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 8 || parts[0] != "sprite")
            {
                throw new FormatException($"Line {i + 1}: expected 'sprite name x y width height pivotX pivotY'.");
            }

            var n = new int[6];
            for (var k = 0; k < 6; k++)
            {
                if (!int.TryParse(parts[k + 2], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out n[k]))
                {
                    throw new FormatException($"Line {i + 1}: '{parts[k + 2]}' is not an integer.");
                }
            }

            sprites.Add(new SpriteRect(parts[1], n[0], n[1], n[2], n[3], n[4], n[5]));
        }

        return sawHeader ? sprites : throw new FormatException($"Empty manifest; expected '{ManifestHeader}'.");
    }

    public static string FormatManifest(IEnumerable<SpriteRect> sprites)
    {
        var text = new StringBuilder(ManifestHeader).Append('\n');
        foreach (var r in sprites)
        {
            text.Append(CultureInfo.InvariantCulture, $"sprite {r.Name} {r.X} {r.Y} {r.Width} {r.Height} {r.PivotX} {r.PivotY}\n");
        }

        return text.ToString();
    }
}
