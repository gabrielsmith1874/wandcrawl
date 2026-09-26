using Wandcrawl.Art.Scripts;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Art.Bake;

/// <summary>
/// The Contact Sheet: every Sprite enlarged, labeled with its name, with the same Sprite at 1x
/// beside it over a dark and a meadow swatch, so each can be judged at game size too.
/// </summary>
public static class ContactSheet
{
    public const int Scale = 4;

    private const int SheetWidth = 1600;
    private const int Pad = 8;
    private const int LabelHeight = 14;
    private const int Swatch = 36;

    private static readonly Rgba32 Background = Rgba32.FromRgb(0x14111c);
    private static readonly Rgba32 Checker = Rgba32.FromRgb(0x1c1826);
    private static readonly Rgba32 Dark = Rgba32.FromRgb(0x0a0810);
    private static readonly Rgba32 Meadow = Rgba32.FromRgb(0x3e6a34);
    private static readonly Rgba32 Label = Rgba32.FromRgb(0xd8d0e0);

    public static Framebuffer Draw(IReadOnlyList<Sprite> sprites)
    {
        var cells = sprites.Select(s => (Sprite: s, Width: Math.Max((s.Pixels.Width * Scale) + Swatch + Pad, TinyFont.Width(s.Name) + Pad), Height: Math.Max(s.Pixels.Height * Scale, Swatch) + LabelHeight)).ToList();
        var placed = new List<(Sprite Sprite, int X, int Y)>();
        var (x, y, row) = (Pad, Pad, 0);
        foreach (var (sprite, width, height) in cells)
        {
            if (x + width > SheetWidth - Pad && x > Pad)
            {
                (x, y, row) = (Pad, y + row + Pad, 0);
            }

            placed.Add((sprite, x, y));
            x += width + Pad;
            row = Math.Max(row, height);
        }

        var sheet = new Framebuffer(SheetWidth, y + row + Pad);
        sheet.Clear(Background);
        foreach (var (sprite, px, py) in placed)
        {
            var w = sprite.Pixels.Width * Scale;
            var h = sprite.Pixels.Height * Scale;
            for (var cy = 0; cy < h; cy += 8)
            {
                for (var cx = 0; cx < w; cx += 8)
                {
                    if (((cx + cy) / 8 % 2) == 0)
                    {
                        sheet.FillRect(px + cx, py + cy, Math.Min(8, w - cx), Math.Min(8, h - cy), Checker);
                    }
                }
            }

            var big = sprite.Pixels.Scaled(Scale);
            sheet.Blit(big, 0, 0, big.Width, big.Height, px, py);

            // The 1x Sprite over a dark and a meadow swatch.
            var sx = px + w + 4;
            sheet.FillRect(sx, py, Swatch - 4, Swatch / 2, Dark);
            sheet.FillRect(sx, py + (Swatch / 2), Swatch - 4, Swatch / 2, Meadow);
            var half = (Swatch - 4 - sprite.Pixels.Width) / 2;
            sheet.Blit(sprite.Pixels, 0, 0, Math.Min(sprite.Pixels.Width, Swatch - 4), Math.Min(sprite.Pixels.Height, Swatch / 2), sx + Math.Max(0, half), py);
            sheet.Blit(sprite.Pixels, 0, 0, Math.Min(sprite.Pixels.Width, Swatch - 4), Math.Min(sprite.Pixels.Height, Swatch / 2), sx + Math.Max(0, half), py + (Swatch / 2));
            TinyFont.Draw(sheet, sprite.Name, px, py + Math.Max(h, Swatch) + 4, Label);
        }

        return sheet;
    }
}
