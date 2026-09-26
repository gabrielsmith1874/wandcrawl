using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Ui;

/// <summary>
/// The interface's Sprites, looked up once in an atlas, and the ways they are drawn: as they are,
/// with their top-left corner or their pivot at a point, or as a frame of any size whose corners
/// are kept and whose edges and middle repeat (so dithered surfaces never stretch).
/// </summary>
public sealed class UiArt
{
    /// <summary>Pixels of each frame Sprite's edge kept whole at the corners.</summary>
    public const int PanelInset = 4;

    public const int BarInset = 2;

    private readonly int _panel;
    private readonly int _panelGold;
    private readonly int _bar;
    private readonly int _cursor;

    public UiArt(SpriteAtlas atlas)
    {
        Atlas = atlas;
        _panel = atlas.IndexOf(SpriteNames.Panel);
        _panelGold = atlas.IndexOf(SpriteNames.PanelGold);
        _bar = atlas.IndexOf(SpriteNames.BarWell);
        _cursor = atlas.IndexOf(SpriteNames.Cursor);
    }

    public SpriteAtlas Atlas { get; }

    /// <summary>Draws Sprite <paramref name="sprite"/> with its top-left corner at (x, y).</summary>
    public void Draw(Framebuffer target, int sprite, int x, int y)
    {
        var r = Atlas[sprite];
        target.Blit(Atlas.Pixels, r.X, r.Y, r.Width, r.Height, x, y);
    }

    /// <summary>Draws Sprite <paramref name="sprite"/> with its pivot at (x, y).</summary>
    public void DrawAt(Framebuffer target, int sprite, int x, int y)
    {
        var r = Atlas[sprite];
        Draw(target, sprite, x - r.PivotX, y - r.PivotY);
    }

    /// <summary>Draws Sprite <paramref name="sprite"/> enlarged <paramref name="scale"/> times, nearest neighbor, with its pivot at (x, y); its hard edges stay hard.</summary>
    public void DrawScaled(Framebuffer target, int sprite, int x, int y, int scale)
    {
        var r = Atlas[sprite];
        var (left, top) = (x - (r.PivotX * scale), y - (r.PivotY * scale));
        for (var row = 0; row < r.Height; row++)
        {
            var from = Atlas.Pixels.Row(r.Y + row).Slice(r.X, r.Width);
            for (var column = 0; column < r.Width; column++)
            {
                if (from[column].A >= 128)
                {
                    target.FillRect(left + (column * scale), top + (row * scale), scale, scale, from[column] with { A = 255 });
                }
            }
        }
    }

    /// <summary>
    /// Draws Sprite <paramref name="sprite"/> over a <paramref name="width"/> x <paramref name="height"/>
    /// rectangle: the <paramref name="inset"/>-pixel corners as they are, the edges and middle repeated.
    /// </summary>
    public void Frame(Framebuffer target, int sprite, int inset, int x, int y, int width, int height)
    {
        var r = Atlas[sprite];
        for (var row = 0; row < 3; row++)
        {
            var (sy, sh, ty, th) = Segment(row, r.Height, height, inset);
            for (var column = 0; column < 3; column++)
            {
                var (sx, sw, tx, tw) = Segment(column, r.Width, width, inset);
                if (sw <= 0 || sh <= 0)
                {
                    continue;
                }

                for (var oy = 0; oy < th; oy += sh)
                {
                    for (var ox = 0; ox < tw; ox += sw)
                    {
                        target.Blit(Atlas.Pixels, r.X + sx, r.Y + sy, Math.Min(sw, tw - ox), Math.Min(sh, th - oy), x + tx + ox, y + ty + oy);
                    }
                }
            }
        }
    }

    /// <summary>A panel, framed in gold when <paramref name="gold"/>.</summary>
    public void Panel(Framebuffer target, int x, int y, int width, int height, bool gold = false) =>
        Frame(target, gold ? _panelGold : _panel, PanelInset, x, y, width, height);

    /// <summary>A bar filled <paramref name="value"/>/<paramref name="max"/> of its width, in a sunken well, with a lighter top row.</summary>
    public void Bar(Framebuffer target, int x, int y, int width, int height, int value, int max, Rgba32 color)
    {
        Frame(target, _bar, BarInset, x - BarInset, y - BarInset, width + (2 * BarInset), height + (2 * BarInset));
        var filled = max <= 0 ? 0 : Math.Clamp(value, 0, max) * width / max;
        target.FillRect(x, y, filled, height, color);
        target.FillRect(x, y, filled, 1, Rgba32.Lerp(color, Rgba32.White, 90));
        if (height > 2)
        {
            target.FillRect(x, y + height - 1, filled, 1, Rgba32.Lerp(color, Rgba32.Black, 80));
        }
    }

    /// <summary>The pointer with its tip at (x, y).</summary>
    public void Cursor(Framebuffer target, int x, int y) => Draw(target, _cursor, x, y);

    // Source start and length, and target start and length, of one of the three bands of a frame.
    private static (int S, int SLength, int T, int TLength) Segment(int band, int source, int target, int inset) => band switch
    {
        0 => (0, inset, 0, Math.Min(inset, target)),
        1 => (inset, source - (2 * inset), inset, Math.Max(0, target - (2 * inset))),
        _ => (source - inset, inset, Math.Max(inset, target - inset), Math.Min(inset, target)),
    };
}
