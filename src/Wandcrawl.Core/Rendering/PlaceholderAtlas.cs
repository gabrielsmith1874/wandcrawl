using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Stand-in Sprites drawn from simple shapes, used when no baked atlas is available. It holds every
/// name in <see cref="SpriteNames.All"/>, so swapping in the baked atlas changes no call sites: the
/// Wizard and the enemies have simple drawings, and everything else is a framed box.
/// </summary>
public static class PlaceholderAtlas
{
    private const int GeneratedTop = 18;
    private const int Width = 256;

    public static SpriteAtlas Create()
    {
        var pixels = new Framebuffer(Width, 256);
        pixels.Clear(Rgba32.Transparent);
        DrawWizard(pixels, 0);
        DrawChaser(pixels, 12);
        DrawRunner(pixels, 22);

        var wizard = new SpriteRect("", 0, 0, 11, 16, 5, 15);
        var enemies = new Dictionary<string, SpriteRect>(StringComparer.Ordinal)
        {
            ["chaser"] = new("", 12, 8, 9, 8, 4, 7),
            ["runner"] = new("", 22, 9, 7, 7, 3, 6),

            // The chaser's drawing stands in for every other enemy.
            ["spitter"] = new("", 12, 8, 9, 8, 4, 7),
            ["brood-mother"] = new("", 12, 8, 9, 8, 4, 7),
            ["cinderling"] = new("", 12, 8, 9, 8, 4, 7),
            ["slag-brute"] = new("", 12, 8, 9, 8, 4, 7),
            ["ash-wraith"] = new("", 12, 8, 9, 8, 4, 7),
            ["cinder-colossus"] = new("", 12, 8, 9, 8, 4, 7),
            ["shardling"] = new("", 12, 8, 9, 8, 4, 7),
            ["frost-wisp"] = new("", 12, 8, 9, 8, 4, 7),
            ["rime-hurler"] = new("", 12, 8, 9, 8, 4, 7),
            ["rime-lich"] = new("", 12, 8, 9, 8, 4, 7),
            ["tomb-shroud"] = new("", 12, 8, 9, 8, 4, 7),
            ["dune-lurker"] = new("", 12, 8, 9, 8, 4, 7),
            ["sand-seer"] = new("", 12, 8, 9, 8, 4, 7),
            ["hollow-pharaoh"] = new("", 12, 8, 9, 8, 4, 7),
            ["spark-mite"] = new("", 12, 8, 9, 8, 4, 7),
            ["coil-sentry"] = new("", 12, 8, 9, 8, 4, 7),
            ["lodestone-brute"] = new("", 12, 8, 9, 8, 4, 7),
            ["tempest-engine"] = new("", 12, 8, 9, 8, 4, 7),
            ["puffball"] = new("", 12, 8, 9, 8, 4, 7),
            ["thornvine"] = new("", 12, 8, 9, 8, 4, 7),
            ["husk"] = new("", 12, 8, 9, 8, 4, 7),
            ["carrion-bloom"] = new("", 12, 8, 9, 8, 4, 7),
        };
        var cursor = (X: 0, Y: GeneratedTop, Row: 0);
        var sprites = new List<SpriteRect>();
        foreach (var name in SpriteNames.All)
        {
            if (name.StartsWith("wizard-", StringComparison.Ordinal))
            {
                sprites.Add(wizard with { Name = name });
            }
            else if (EnemyFor(name) is { } enemy)
            {
                var rect = enemies[enemy];
                if (name.EndsWith("-hit", StringComparison.Ordinal))
                {
                    var (x, y) = Place(ref cursor, rect.Width, rect.Height);
                    rect = Flash(pixels, rect, x, y);
                }

                sprites.Add(rect with { Name = name });
            }
            else if (name == SpriteNames.WizardMarker)
            {
                var (x, y) = Place(ref cursor, 9, 3);
                DrawBox(pixels, x, y, 9, 3, Rgba32.Transparent, Rgba32.FromRgb(0x8a7a5a));
                sprites.Add(new SpriteRect(name, x, y, 9, 3, 4, 1));
            }
            else
            {
                const int size = 13;
                var (x, y) = Place(ref cursor, size, size);
                DrawBox(pixels, x, y, size, size, Rgba32.FromRgb(0x16101f), Rgba32.FromRgb(0x46384e));
                sprites.Add(new SpriteRect(name, x, y, size, size, size / 2, size - 1));
            }
        }

        return new SpriteAtlas(pixels, sprites);
    }

    private static string? EnemyFor(string name) =>
        SpriteNames.Enemies.FirstOrDefault(s => name == SpriteNames.EnemyHit(s) || Enumerable.Range(0, SpriteNames.EnemyFrames).Any(f => name == SpriteNames.Enemy(s, f)));

    private static (int X, int Y) Place(ref (int X, int Y, int Row) cursor, int width, int height)
    {
        if (cursor.X + width > Width)
        {
            cursor = (0, cursor.Y + cursor.Row + 1, 0);
        }

        var at = (cursor.X, cursor.Y);
        cursor = (cursor.X + width + 1, cursor.Y, Math.Max(cursor.Row, height));
        return at;
    }

    private static SpriteRect Flash(Framebuffer s, SpriteRect source, int x, int y)
    {
        for (var dy = 0; dy < source.Height; dy++)
        {
            for (var dx = 0; dx < source.Width; dx++)
            {
                if (s[source.X + dx, source.Y + dy].A > 0)
                {
                    s[x + dx, y + dy] = Rgba32.White;
                }
            }
        }

        return source with { X = x, Y = y };
    }

    private static void DrawBox(Framebuffer s, int x, int y, int width, int height, Rgba32 fill, Rgba32 edge)
    {
        s.FillRect(x, y, width, height, edge);
        s.FillRect(x + 1, y + 1, width - 2, height - 2, fill);
    }

    private static void DrawWizard(Framebuffer s, int ox)
    {
        var hat = Rgba32.FromRgb(0x5b3f8c);
        var hatLight = Rgba32.FromRgb(0x8466c0);
        var robe = Rgba32.FromRgb(0x46387a);
        var robeLight = Rgba32.FromRgb(0x6a58a8);
        var robeDark = Rgba32.FromRgb(0x2a2148);
        for (var i = 0; i < 6; i++)
        {
            var half = (i + 1) / 2;
            s.FillRect(ox + 5 - half + (i < 2 ? 1 : 0), i, (2 * half) + 1, 1, hat);
            s.Plot(ox + 5 - half + (i < 2 ? 1 : 0), i, hatLight);
        }

        s.FillRect(ox + 1, 6, 9, 1, Rgba32.FromRgb(0x2a1f4a));
        s.FillRect(ox + 3, 5, 5, 1, Rgba32.FromRgb(0xd9b44a));
        s.FillRect(ox + 4, 7, 3, 2, Rgba32.FromRgb(0xe8c9a0));
        s.FillRect(ox + 4, 7, 3, 1, Rgba32.FromRgb(0xa8846a));
        for (var y = 9; y < 16; y++)
        {
            var half = 2 + ((y - 9) / 3);
            s.FillRect(ox + 5 - half, y, (2 * half) + 1, 1, robe);
            s.Plot(ox + 5 - half, y, robeLight);
            s.Plot(ox + 5 + half, y, robeDark);
        }

        s.FillRect(ox + 4, 9, 3, 2, Rgba32.FromRgb(0xd8d4e0));
        s.FillRect(ox + 2, 15, 7, 1, robeDark);
        s.Line(ox + 10, 5, ox + 10, 15, Rgba32.FromRgb(0x6e4a2e));
        s.Plot(ox + 10, 4, Rgba32.FromRgb(0xfff0a8));
        s.Plot(ox + 10, 3, Rgba32.FromRgb(0xffc860));
    }

    private static void DrawChaser(Framebuffer s, int ox)
    {
        var body = Rgba32.FromRgb(0x8a2a3a);
        s.Disc(ox + 4, 12, 3, body);
        s.FillRect(ox + 1, 12, 7, 3, body);
        s.FillRect(ox + 2, 9, 4, 1, Rgba32.FromRgb(0xc04a50));
        s.FillRect(ox + 1, 15, 7, 1, Rgba32.FromRgb(0x4a1422));
        s.Plot(ox + 3, 11, Rgba32.FromRgb(0xffd060));
        s.Plot(ox + 5, 11, Rgba32.FromRgb(0xffd060));
    }

    private static void DrawRunner(Framebuffer s, int ox)
    {
        var body = Rgba32.FromRgb(0xb86a2a);
        s.FillRect(ox + 1, 11, 5, 3, body);
        s.FillRect(ox + 2, 10, 4, 1, Rgba32.FromRgb(0xe09a4a));
        s.Plot(ox + 6, 10, Rgba32.FromRgb(0xe09a4a));
        s.Plot(ox, 11, Rgba32.FromRgb(0x6a3418));
        s.Plot(ox + 5, 11, Rgba32.FromRgb(0xfff0a0));
        s.Plot(ox + 1, 14, Rgba32.FromRgb(0x6a3418));
        s.Plot(ox + 3, 15, Rgba32.FromRgb(0x6a3418));
        s.Plot(ox + 5, 14, Rgba32.FromRgb(0x6a3418));
        s.Plot(ox + 4, 9, Rgba32.FromRgb(0x6a3418));
    }
}
