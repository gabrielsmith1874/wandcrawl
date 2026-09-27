using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>How a queued Sprite stands in the world.</summary>
public enum SpriteLayer : byte
{
    /// <summary>Stands up from the ground: sorted by Y, with a ground shadow, lit as an Entity.</summary>
    Standing,

    /// <summary>Built into the world, such as a wall's face: sorted by Y like <see cref="Standing"/>, but with no shadow and lit as the ground is.</summary>
    Scenery,

    /// <summary>Lies flat on the ground, such as a rug: under every other Sprite in the order added, with no shadow, lit as the ground is.</summary>
    Ground,
}

/// <summary>
/// Sprites queued for one frame. Ground Sprites go first; the rest are drawn back to front by world
/// Y (then in the order added), so Entities lower on screen overlap those behind them. Each
/// Standing Sprite gets a dithered ground shadow. The
/// Wizard's marker ring is drawn over every other Sprite, and wherever another Sprite covers the
/// Wizard, its outline shows through in the ring's gold over a dithered ghost of it, so the Wizard
/// can always be picked out of a crowd; neither covers a Sprite held with the Wizard, such as its Wand.
/// </summary>
public sealed class SpriteBatch
{
    /// <summary>What <see cref="Draw"/> marks for a frame pixel a Sprite covers.</summary>
    public const byte Covered = 1;

    /// <summary>What <see cref="Draw"/> marks for a covered pixel on a Sprite's outline, which light never lifts.</summary>
    public const byte Outline = 2;

    /// <summary>The bits of a mark that say <see cref="Covered"/> or <see cref="Outline"/>.</summary>
    public const byte Cover = Covered | Outline;

    /// <summary>
    /// Also marked where the Wizard, its shadow, ring or silhouette, or a Sprite held with it, shows: the shell keeps these still
    /// on screen while it shifts the world by the camera's sub-Cell offset, since the camera follows the Wizard.
    /// </summary>
    public const byte Still = 4;

    /// <summary>Marked where a Sprite lying on or built into the ground covers the Cells, so their gloss never shows through it.</summary>
    public const byte Matte = 8;

    /// <summary>Marked where a Sprite lying on the ground shines like water, as a puddle does.</summary>
    public const byte Wet = 16;

    /// <summary>Marked where a Sprite held with the Wizard shows, such as its floating Wand, which the Wizard's ring and silhouette leave alone.</summary>
    public const byte Held = 32;

    /// <summary>The ring's gold, for the Wizard's outline where something covers it.</summary>
    public static readonly Rgba32 WizardGold = Rgba32.FromRgb(0xf0c860);

    private static readonly Rgba32 ShadowColor = Rgba32.FromRgb(0x0a0814);

    private Queued[] _queued = new Queued[256];
    private long[] _keys = new long[256];
    private int _count;
    private (int Sprite, int X, int Y, bool FlipX, int Marker, int MarkerY)? _wizard;

    // The sorted queue placed on the frame, and split into bands of frame rows: the Sprites each band touches, in drawing order.
    private Placed[] _placed = new Placed[256];
    private int[] _bandStart = [];
    private int[] _inBand = [];

    private enum Paint
    {
        // The marker ring, over everything but the Wizard itself.
        Ring,

        // Only the Wizard's pixels that something else has covered.
        Silhouette,
    }

    /// <summary>Cells a held Sprite may float, as the Wand does, before its shadow starts to shrink.</summary>
    public const int Hover = 16;

    /// <summary>The scale a Sprite is drawn at unstretched.</summary>
    public const int FullScale = 256;

    public int Count => _count;

    /// <summary>
    /// Queues Sprite <paramref name="sprite"/> of the atlas with its pivot on world Cell (<paramref name="x"/>, <paramref name="y"/>),
    /// stretched to <paramref name="scaleX"/> and <paramref name="scaleY"/> out of <see cref="FullScale"/> about the pivot (squash and stretch), nearest neighbor.
    /// </summary>
    public void Add(int sprite, int x, int y, bool flipX = false, int scaleX = FullScale, int scaleY = FullScale) =>
        Add(sprite, x, y, SpriteLayer.Standing, flipX, 0, scaleX, scaleY);

    /// <summary>
    /// Queues a Sprite as <see cref="Add(int, int, int, bool, int, int)"/> does, standing in the world as
    /// <paramref name="layer"/>, drawn <paramref name="lift"/> Cells above (x, y) but sorted by y, as a
    /// note pinned high on a board is sorted with the board. A <paramref name="wet"/> Sprite on the ground glints in the light.
    /// </summary>
    public void Add(int sprite, int x, int y, SpriteLayer layer, bool flipX = false, int lift = 0, int scaleX = FullScale, int scaleY = FullScale, bool wet = false)
    {
        if (_count == _queued.Length)
        {
            Array.Resize(ref _queued, _count * 2);
            Array.Resize(ref _keys, _count * 2);
        }

        // Back to front by Y, then in the order added; the order makes every key unique, so the sort has one result. Ground Sprites sort before any Y.
        _keys[_count] = ((long)(layer == SpriteLayer.Ground ? int.MinValue : y) << 32) | (uint)_count;
        _queued[_count++] = new Queued(sprite, x, y - lift, flipX, 0, scaleX, scaleY, layer, lift, wet);
    }

    /// <summary>
    /// Queues the Wizard like <see cref="Add"/>, with its <paramref name="marker"/> ring pivoted on
    /// (<paramref name="x"/>, <paramref name="markerY"/>). One Wizard per frame; a second replaces the first's ring and silhouette.
    /// </summary>
    public void AddWizard(int sprite, int x, int y, bool flipX, int marker, int markerY)
    {
        Add(sprite, x, y, flipX);
        _queued[_count - 1] = _queued[_count - 1] with { Marks = Still };
        _wizard = (sprite, x, y, flipX, marker, markerY);
    }

    /// <summary>
    /// Queues a Sprite that moves with the Wizard, such as its floating Wand, or the Wizard itself in the air: standing, sorted by row <paramref name="y"/>,
    /// drawn <paramref name="lift"/> Cells above it with its shadow on that row, stretched as <see cref="Add(int, int, int, bool, int, int)"/> does,
    /// and marked <see cref="Still"/> and <see cref="Held"/>.
    /// </summary>
    public void AddWithWizard(int sprite, int x, int y, int lift, int scaleX = FullScale, int scaleY = FullScale)
    {
        Add(sprite, x, y, SpriteLayer.Standing, lift: lift, scaleX: scaleX, scaleY: scaleY);
        _queued[_count - 1] = _queued[_count - 1] with { Marks = Still | Held };
    }

    /// <summary>
    /// Queues the Wizard cut off, with no ring or silhouette: standing, sorted by row <paramref name="y"/>, drawn <paramref name="lift"/>
    /// Cells above it (below for a negative lift), with no shadow, marked <see cref="Still"/>, and shown only on world rows <paramref name="top"/> to
    /// <paramref name="bottom"/>, so it can drop through a hole in the floor.
    /// </summary>
    public void AddCut(int sprite, int x, int y, int lift, int top, int bottom)
    {
        Add(sprite, x, y, SpriteLayer.Standing, lift: lift);
        _queued[_count - 1] = _queued[_count - 1] with { Marks = Still, CutTop = top, CutBottom = bottom };
    }

    public void Clear()
    {
        _count = 0;
        _wizard = null;
    }

    /// <summary>Draws every queued Sprite; <paramref name="drawn"/>, when given, marks each frame pixel a Sprite covers (<see cref="Covered"/> or <see cref="Outline"/>).</summary>
    public void Draw(Framebuffer target, SpriteAtlas atlas, Camera camera, Span<byte> drawn = default)
    {
        Prepare(atlas, camera, target.Height, target.Height);
        DrawBand(target, atlas, camera, drawn, 0, 0, target.Height);
    }

    /// <summary>Puts the queue in drawing order and splits it into bands of <paramref name="bandRows"/> frame rows, for <see cref="DrawBand"/>.</summary>
    internal void Prepare(SpriteAtlas atlas, Camera camera, int bandRows, int height)
    {
        Array.Sort(_keys, _queued, 0, _count);
        if (_placed.Length < _count)
        {
            _placed = new Placed[_queued.Length];
        }

        for (var i = 0; i < _count; i++)
        {
            var q = _queued[i];
            var r = atlas[q.Sprite];
            var (sx, sy) = (camera.ScreenX(q.X), camera.ScreenY(q.Y));
            var (wide, high) = (Math.Max(1, r.Width * q.ScaleX / FullScale), Math.Max(1, r.Height * q.ScaleY / FullScale));
            var (pivotX, pivotY) = (r.PivotX * q.ScaleX / FullScale, r.PivotY * q.ScaleY / FullScale);
            var left = q.FlipX ? sx - (wide - 1 - pivotX) : sx - pivotX;
            var foot = q.Layer == SpriteLayer.Ground ? (short)-1 : (short)Math.Clamp(sy + q.Lift, short.MinValue, short.MaxValue);
            var ground = q.Layer == SpriteLayer.Standing ? (byte)0 : q.Wet ? Wet : Matte;
            var cut = q.CutTop != int.MinValue || q.CutBottom != int.MaxValue;
            // A held Sprite floats over its shadow, which shrinks the higher it floats past a hover; any other lifted one keeps its shadow under it.
            var held = (q.Marks & Held) != 0;
            var shadowY = held ? sy + q.Lift : sy;
            var half = Math.Max(1, r.Width * 2 / 5);
            half = held && q.Lift > Hover ? Math.Max(1, half * 64 / (64 + q.Lift - Hover)) : half;
            var cutTop = q.CutTop == int.MinValue ? 0 : Math.Clamp(camera.ScreenY(q.CutTop), 0, height);
            var cutBottom = q.CutBottom == int.MaxValue ? height : Math.Clamp(camera.ScreenY(q.CutBottom) + 1, 0, height);
            _placed[i] = new Placed(r.X, r.Y, r.Width, r.Height, wide, high, left, sy - pivotY, sx, shadowY, half, q.FlipX, q.Marks, ground, foot, cutTop, cutBottom, cut);
        }

        var bands = (height + bandRows - 1) / bandRows;
        if (_bandStart.Length < bands + 1)
        {
            _bandStart = new int[bands + 1];
        }

        // Counted, then filled, so each band lists its Sprites in drawing order.
        Array.Clear(_bandStart);
        SplitIntoBands(bandRows, height, fill: false);
        for (var band = 0; band < bands; band++)
        {
            _bandStart[band + 1] += _bandStart[band];
        }

        if (_inBand.Length < _bandStart[bands])
        {
            _inBand = new int[_bandStart[bands]];
        }

        SplitIntoBands(bandRows, height, fill: true);
        for (var band = bands; band > 0; band--)
        {
            _bandStart[band] = _bandStart[band - 1];
        }

        _bandStart[0] = 0;
    }

    /// <summary>
    /// Draws band <paramref name="band"/>, frame rows [<paramref name="top"/>, <paramref name="bottom"/>): the part of every Sprite and shadow in it, in drawing order, then the Wizard's ring and silhouette.
    /// <paramref name="foot"/>, when given, takes for each pixel a Standing or Scenery Sprite covers the frame row of its foot.
    /// </summary>
    internal void DrawBand(Framebuffer target, SpriteAtlas atlas, Camera camera, Span<byte> drawn, int band, int top, int bottom, Span<short> foot = default)
    {
        for (var k = _bandStart[band]; k < _bandStart[band + 1]; k++)
        {
            ref readonly var p = ref _placed[_inBand[k]];
            if (p.Ground == 0 && !p.Cut)
            {
                DrawShadow(target, p.ShadowX, p.ShadowY, p.HalfWidth, top, bottom, p.Still == 0 ? default : drawn);
            }

            BlitSprite(target, atlas, p, drawn, top, bottom, foot);
        }

        if (_wizard is { } wizard)
        {
            var r = atlas[wizard.Sprite];
            var sx = camera.ScreenX(wizard.X);
            var placed = (r, sx - (wizard.FlipX ? r.Width - 1 - r.PivotX : r.PivotX), camera.ScreenY(wizard.Y) - r.PivotY, wizard.FlipX);
            var m = atlas[wizard.Marker];
            Blit(target, atlas, m, sx - m.PivotX, camera.ScreenY(wizard.MarkerY) - m.PivotY, false, drawn, top, bottom, Paint.Ring, placed);
            Blit(target, atlas, r, placed.Item2, placed.Item3, wizard.FlipX, drawn, top, bottom, Paint.Silhouette);
        }
    }

    /// <summary>Counts the queued Sprites each band touches, with their shadows, or with <paramref name="fill"/> lists them from each band's start, in queue order.</summary>
    private void SplitIntoBands(int bandRows, int height, bool fill)
    {
        for (var i = 0; i < _count; i++)
        {
            ref readonly var p = ref _placed[i];
            var first = Math.Max(0, Math.Min(p.ShadowY - 1, p.Top));
            var last = Math.Min(height - 1, Math.Max(p.ShadowY + 1, p.Top + p.DrawHeight - 1));
            for (var band = first / bandRows; first <= last && band <= last / bandRows; band++)
            {
                if (fill)
                {
                    _inBand[_bandStart[band]++] = i;
                }
                else
                {
                    _bandStart[band + 1]++;
                }
            }
        }
    }

    /// <summary>
    /// Copies placed Sprite <paramref name="p"/> within rows [<paramref name="top"/>, <paramref name="bottom"/>), as <see cref="Primitives.Blit"/> does,
    /// stretched to its drawn size, marking each covered pixel in <paramref name="drawn"/> when it is given.
    /// </summary>
    private static void BlitSprite(Framebuffer target, SpriteAtlas atlas, in Placed p, Span<byte> drawn, int top, int bottom, Span<short> foot = default)
    {
        var (x, y, flipX, still) = (p.Left, p.Top, p.FlipX, p.Still);
        var x0 = Math.Max(0, -x);
        var x1 = Math.Min(p.DrawWidth, target.Width - x);
        var y0 = Math.Max(Math.Max(0, top - y), p.CutTop - y);
        var y1 = Math.Min(Math.Min(p.DrawHeight, Math.Min(bottom, target.Height) - y), p.CutBottom - y);
        for (var row = y0; row < y1; row++)
        {
            var sourceY = p.DrawHeight == p.Height ? row : row * p.Height / p.DrawHeight;
            var from = atlas.Pixels.Row(p.AtlasY + sourceY).Slice(p.AtlasX, p.Width);
            var outline = atlas.OutlineRow(p.AtlasX, p.AtlasY + sourceY, p.Width);
            var to = target.Row(y + row);
            var mark = drawn.IsEmpty ? drawn : drawn.Slice((y + row) * target.Width, target.Width);
            var feet = foot.IsEmpty || p.Foot < 0 ? default : foot.Slice((y + row) * target.Width, target.Width);
            for (var column = x0; column < x1; column++)
            {
                var drawnX = flipX ? p.DrawWidth - 1 - column : column;
                var sourceX = p.DrawWidth == p.Width ? drawnX : drawnX * p.Width / p.DrawWidth;
                var pixel = from[sourceX];
                if (pixel.A == 0)
                {
                    continue;
                }

                ref var at = ref to[x + column];
                at = pixel.A == 255 ? pixel : Rgba32.Lerp(at, pixel, pixel.A + (pixel.A >> 7));
                if (!mark.IsEmpty)
                {
                    // What lies on or is built into the ground is lit as the ground, even over a Sprite behind it.
                    mark[x + column] = p.Ground != 0 ? p.Ground : (byte)((outline[sourceX] ? Outline : Covered) | still);
                }

                if (!feet.IsEmpty)
                {
                    feet[x + column] = p.Foot;
                }
            }
        }
    }

    /// <summary>
    /// Copies Sprite <paramref name="r"/> to (<paramref name="x"/>, <paramref name="y"/>) within rows
    /// [<paramref name="top"/>, <paramref name="bottom"/>), as <see cref="Primitives.Blit"/> does, marking
    /// each covered pixel in <paramref name="drawn"/> when it is given. A <see cref="Paint.Ring"/> leaves
    /// the opaque pixels of the Sprite <paramref name="behind"/> alone.
    /// </summary>
    private static void Blit(
        Framebuffer target,
        SpriteAtlas atlas,
        SpriteRect r,
        int x,
        int y,
        bool flipX,
        Span<byte> drawn,
        int top,
        int bottom,
        Paint paint,
        (SpriteRect Rect, int Left, int Top, bool FlipX) behind = default)
    {
        var x0 = Math.Max(0, -x);
        var x1 = Math.Min(r.Width, target.Width - x);
        var y0 = Math.Max(0, top - y);
        var y1 = Math.Min(r.Height, Math.Min(bottom, target.Height) - y);
        for (var row = y0; row < y1; row++)
        {
            var from = atlas.Pixels.Row(r.Y + row).Slice(r.X, r.Width);
            var to = target.Row(y + row);
            var mark = drawn.IsEmpty ? drawn : drawn.Slice((y + row) * target.Width, target.Width);
            for (var column = x0; column < x1; column++)
            {
                var sourceX = flipX ? r.Width - 1 - column : column;
                var pixel = from[sourceX];
                if (pixel.A == 0)
                {
                    continue;
                }

                var outline = atlas.IsOutline(r.X + sourceX, r.Y + row);
                ref var at = ref to[x + column];
                switch (paint)
                {
                    case Paint.Ring or Paint.Silhouette when !mark.IsEmpty && (mark[x + column] & Held) != 0:
                    case Paint.Ring when Opaque(atlas, behind, x + column, y + row):
                    case Paint.Silhouette when at == pixel || pixel.A != 255:
                    case Paint.Silhouette when !outline && ((x + column + y + row) & 1) != 0:
                        continue;
                    case Paint.Silhouette:
                        at = outline ? WizardGold : pixel;
                        break;
                    case Paint.Ring:
                        at = pixel.A == 255 ? pixel : Rgba32.Lerp(at, pixel, pixel.A + (pixel.A >> 7));
                        break;
                }

                if (!mark.IsEmpty)
                {
                    mark[x + column] = (byte)((outline ? Outline : Covered) | Still);
                }
            }
        }
    }

    // Whether the Sprite placed with its top-left corner on (Left, Top) has an opaque pixel on frame pixel (x, y).
    private static bool Opaque(SpriteAtlas atlas, (SpriteRect Rect, int Left, int Top, bool FlipX) placed, int x, int y)
    {
        var (r, left, top, flipX) = placed;
        var column = x - left;
        var row = y - top;
        return (uint)column < (uint)r.Width && (uint)row < (uint)r.Height
            && atlas.Pixels[r.X + (flipX ? r.Width - 1 - column : column), r.Y + row].A != 0;
    }

    // A flat ellipse: solid in the middle row, dithered at its ends and in the rows above and below. Marks Still in stills when given.
    private static void DrawShadow(Framebuffer target, int x, int y, int halfWidth, int top, int bottom, Span<byte> stills = default)
    {
        (top, bottom) = (Math.Max(top, 0), Math.Min(bottom, target.Height));
        var (left, right) = (Math.Max(x - halfWidth, 0), Math.Min(x + halfWidth, target.Width - 1));
        var (innerLeft, innerRight) = (Math.Max(x - halfWidth + 2, 0), Math.Min(x + halfWidth - 2, target.Width - 1));
        if (y >= top && y < bottom)
        {
            var row = target.Row(y);
            for (var px = left; px <= right; px++)
            {
                row[px] = Rgba32.Lerp(row[px], ShadowColor, Math.Abs(px - x) == halfWidth ? 110 : 170);
            }

            MarkStill(target, stills, y, left, right);
        }

        if (y + 1 >= top && y + 1 < bottom)
        {
            var row = target.Row(y + 1);
            for (var px = innerLeft; px <= innerRight; px++)
            {
                row[px] = Rgba32.Lerp(row[px], ShadowColor, ((px + y) & 1) == 0 ? 150 : 90);
            }

            MarkStill(target, stills, y + 1, innerLeft, innerRight);
        }

        if (y - 1 >= top && y - 1 < bottom)
        {
            var row = target.Row(y - 1);
            for (var px = innerLeft; px <= innerRight; px++)
            {
                row[px] = Rgba32.Lerp(row[px], ShadowColor, 110);
            }

            MarkStill(target, stills, y - 1, innerLeft, innerRight);
        }
    }

    private static void MarkStill(Framebuffer target, Span<byte> stills, int y, int left, int right)
    {
        if (!stills.IsEmpty)
        {
            for (var x = left; x <= right; x++)
            {
                stills[(y * target.Width) + x] |= Still;
            }
        }
    }

    // Y is where it is drawn, Lift above the row it sorts by; Marks the extra marks of its pixels (Still, Held); CutTop and CutBottom the world rows it shows on.
    private readonly record struct Queued(int Sprite, int X, int Y, bool FlipX, byte Marks, int ScaleX = FullScale, int ScaleY = FullScale, SpriteLayer Layer = SpriteLayer.Standing, int Lift = 0, bool Wet = false)
    {
        public int CutTop { get; init; } = int.MinValue;

        public int CutBottom { get; init; } = int.MaxValue;
    }

    // A queued Sprite placed on the frame: its atlas rectangle, the size it is drawn at, its top-left pixel, its shadow's center and half width;
    // Still, the extra marks of its pixels (Still, Held); Ground, for a Scenery or Ground Sprite, unshadowed and lit as the ground, what it marks (Matte or Wet), else 0; Foot the frame row it sorts by, -1 for a Ground Sprite;
    // CutTop and CutBottom the frame rows it shows on, bottom exclusive, and Cut whether it is cut, which leaves it unshadowed.
    private readonly record struct Placed(int AtlasX, int AtlasY, int Width, int Height, int DrawWidth, int DrawHeight, int Left, int Top, int ShadowX, int ShadowY, int HalfWidth, bool FlipX, byte Still, byte Ground, short Foot, int CutTop, int CutBottom, bool Cut);
}
