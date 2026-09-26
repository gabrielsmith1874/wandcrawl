using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Draws the Cells of a Material Layer on the CPU (ADR 0003). Each Material picks from its own
/// shade ramp: ground by Height and its slope toward the light, with clustered texture, tufts and
/// cliffs where Height drops steeply or rises onto impassable high ground (a streaked face below
/// the higher ground, darkening downward, and a lit lip above it), raised Materials that block walkers
/// in flat value clusters with a lit rim, patches of cracks and a dark foot, outlined dark on the
/// walkable ground round them and under their face, raised ones walkers cross low with loose stones,
/// and smouldering specks (the shadows they cast are the moonlight of the <see cref="LightField"/>); laid floors block by block with
/// mortar seams and a dark crevice along each block's lower and right edges, their wall faces in
/// courses; liquids in calm clusters by depth, with a foam row on the shores facing the light, lighter
/// shallows and sparse drifting ripple dashes, and on a sheened liquid (oil) a drifting film of dithered bands; gases in puffs over the Ground below; fire flickering
/// with tongues licking north. Glowing Cells are gathered into coarse bins and queued as shadowed
/// lights that waver. Each shaded Cell also says how glossy it is (liquids, glossy and polished
/// Materials), so the lighting can show glints where light falls on it.
/// The Cells are shaded into a buffer a little larger than the view and kept: a frame of the same
/// layer tick and version whose view still lies inside it (as display frames between two ticks do,
/// ADR 0007) copies its rows instead of shading them again. A frame of a later tick copies from the
/// last shade each Cell whose shade does not follow the tick and none of whose Cells read have
/// changed. Shading reads only the tick and the Cells, so a kept pixel is the pixel a fresh shade would give.
/// </summary>
public sealed class CellRenderer
{
    public static readonly Rgba32 Outside = Rgba32.FromRgb(0x07060c);

    /// <summary>
    /// A drop in Height of at least this from one Cell to the next draws as a cliff, one step per
    /// multiple. Gentle slopes shade by their slope instead, so smooth ground shows no contour lines.
    /// </summary>
    public const int CliffStep = 16;

    /// <summary>Rows of cliff face per cliff step.</summary>
    public const int FaceRows = 4;

    /// <summary>Rows per band of <see cref="ShadeBand"/> and <see cref="DrawBand"/>.</summary>
    internal const int BandRows = 8;

    // Cells shaded past each side of the view, so a view moved by up to this much reuses them.
    private const int Slack = 2;

    // Cells read around the view: above, so cliff faces and their shadows entering from the top
    // edge still draw; to the sides and below, for the slope toward the light and the shore distance.
    private const int MarginTop = 8;
    private const int MarginSide = Deep;
    private const int MarginBottom = Deep;
    private const int MaxFace = 5;

    // Marks the Cell just below a face of ground that blocks walkers, which draws as a dark foot.
    private const byte FaceFoot = MaxFace + 1;
    private const int BinShift = 5;
    private const int BinInts = 6;

    /// <summary>Buffer columns per strip of <see cref="FindCliffs"/>.</summary>
    internal const int StripColumns = 32;

    // Ramp positions of a cliff face's top row, and how much darker each row below it is.
    private const int FaceTop = 104;
    private const int FaceStep = 30;

    // Tone of mortar between laid blocks, and how much lighter a laid wall's top draws.
    private const int Mortar = -44;
    private const int WallTop = 28;

    // Liquid Cells this many Cells or more from the shore are deep.
    private const int Deep = 4;

    // Levels of the drifting field from one sheen band on a liquid's film to the next, and half a band's width.
    private const int SheenEvery = 72;
    private const int SheenBand = 8;

    // Buffer rows above and below a Cell, and columns either side, whose Cells its shade may read: the
    // slope two Cells out, and a cliff face, which runs at most MaxFace rows down from the step that starts it, then its foot.
    private const int ReadAbove = MaxFace + 1;
    private const int ReadBelow = 2;
    private const int ReadSide = 2;

    // Bytes either side of a row of change marks, so they spread sideways with plain vector loads.
    private const int Pad = 16;

    private static readonly bool[] Liquids = ById(m => m.Phase == MaterialPhase.Liquid);
    private static readonly bool[] Glows = ById(m => m.Light.A != 0);
    private static readonly bool[] Raised = ById(m => m.Raised);

    // Raised Materials no walker can cross, as the Light Field reads them: walls and rock, not rubble.
    private static readonly bool[] Solid = ById(m => m.Raised && FootingCatalog.Of(m.Id).Impassable);
    private static readonly byte[] Gloss = GlossById();

    // Materials whose shade never follows the tick; a Cell north of fire still does, by its flame tongue.
    private static readonly bool[] Still = ById(m => m.Phase == MaterialPhase.Solid && !m.Embers);

    // The darker steps of each liquid's ramp, below its two shallows, foam and glint colors, for deep liquid.
    private static readonly Ramp[] DeepShades = DeepRamps();

    private Cell[] _cells = [];
    // Cliff faces by buffer column, then row (column-major), so strips of columns scanned in parallel never share a cache line.
    private byte[] _faces = [];
    private MaterialId[] _faceOf = [];
    private int _rows;
    private MaterialLayer? _layer;
    private int _left;
    private int _top;
    private int _stride;

    // The shaded Cells kept, from world Cell (_shadedLeft, _shadedTop), with what they were shaded from;
    // the glowing Cells of each band of them; the light bins of the frame, count, x, y, r, g, b per bin.
    private Rgba32[] _shaded = [];
    private byte[] _shadedGloss = [];
    private int _shadedWidth;
    private int _shadedHeight;
    private int _shadedLeft;
    private int _shadedTop;
    private (MaterialLayer? Layer, long Tick, long Version, int Width, int Height) _shadedFrom;
    private List<(int X, int Y, Rgba32 Light)>[] _glows = [];

    // The Cells, shaded Cells and gloss of the shade before, and the world Cell its buffer started at,
    // when one of this layer and size serves; each band's marks of Cells changed since, spread over
    // what reads them, and the marks of its shaded row.
    private Cell[] _lastCells = [];
    private Rgba32[] _lastShaded = [];
    private byte[] _lastGloss = [];
    private (int Left, int Top)? _last;
    private byte[][] _changed = [];
    private byte[][] _stale = [];
    private int _marksWide;
    private (int Width, int Height) _prepared;

    private int[] _bins = [];
    private int _binsWide;
    private (int X, int Y) _view;

    public void Draw(MaterialLayer layer, Framebuffer target, Camera camera, LightList lights)
    {
        if (!Begin(layer, target, camera))
        {
            for (var strip = 0; strip < Strips; strip++)
            {
                FindCliffs(strip);
            }

            for (var band = 0; band < ShadeBands; band++)
            {
                ShadeBand(band);
            }
        }

        for (var band = 0; band * BandRows < target.Height; band++)
        {
            DrawBand(target, band);
        }

        End(camera, lights);
    }

    /// <summary>Strips of <see cref="FindCliffs"/> after <see cref="Begin"/>.</summary>
    internal int Strips => (_stride + StripColumns - 1) / StripColumns;

    /// <summary>Bands of <see cref="ShadeBand"/> after <see cref="Begin"/>.</summary>
    internal int ShadeBands => (_shadedHeight + BandRows - 1) / BandRows;

    /// <summary>
    /// Readies a frame of the view and says whether the Cells shaded for an earlier frame still serve
    /// it. When not, run <see cref="FindCliffs"/> for every strip, then <see cref="ShadeBand"/> for
    /// every band, each in any order and on any thread. Then <see cref="DrawBand"/> for every band of
    /// the frame, in any order and on any thread, then <see cref="End"/>.
    /// </summary>
    internal bool Begin(MaterialLayer layer, Framebuffer target, Camera camera)
    {
        var from = (layer, layer.Tick, layer.Version, target.Width, target.Height);
        _view = (camera.Left - _shadedLeft, camera.Top - _shadedTop);
        if (from == _shadedFrom && _view.X is >= 0 and <= 2 * Slack && _view.Y is >= 0 and <= 2 * Slack)
        {
            return true;
        }

        _last = Prepare(target.Width, target.Height) && _shadedFrom.Layer == layer ? (_left, _top) : null;
        if (_last is not null)
        {
            (_cells, _lastCells) = (_lastCells, _cells);
            (_shaded, _lastShaded) = (_lastShaded, _shaded);
            (_shadedGloss, _lastGloss) = (_lastGloss, _shadedGloss);
        }

        (_shadedLeft, _shadedTop, _shadedFrom, _view) = (camera.Left - Slack, camera.Top - Slack, from, (Slack, Slack));
        (_layer, _left, _top) = (layer, _shadedLeft - MarginSide, _shadedTop - MarginTop);
        return false;
    }

    /// <summary>Shades the kept rows of band <paramref name="band"/> and lists its glowing Cells. Writes only those rows and the band's own list.</summary>
    internal void ShadeBand(int band)
    {
        var tick = _shadedFrom.Tick;
        var top = band * BandRows;
        var bottom = Math.Min(top + BandRows, _shadedHeight);
        var glows = _glows[band];
        glows.Clear();
        var (dx, dy) = _last is { } last ? (_left - last.Left, _top - last.Top) : (0, 0);
        if (_last is not null)
        {
            MarkChanged(band, top + MarginTop - ReadAbove, bottom + MarginTop + ReadBelow, dx, dy);
        }

        var stale = _stale[band];
        for (var sy = top; sy < bottom; sy++)
        {
            var row = _shaded.AsSpan(sy * _shadedWidth, _shadedWidth);
            var gloss = _shadedGloss.AsSpan(sy * _shadedWidth, _shadedWidth);
            var wy = _shadedTop + sy;
            var index = ((sy + MarginTop) * _stride) + MarginSide;
            var faceAt = (MarginSide * _rows) + sy + MarginTop;

            // The shaded Cells of this row the last shade holds too, and where it holds them.
            var (keepFrom, keepTo) = _last is null || (uint)(sy + dy) >= (uint)_shadedHeight ? (0, 0) : (Math.Max(0, -dx), Math.Min(_shadedWidth, _shadedWidth - dx));
            if (keepFrom < keepTo)
            {
                MarkStale(band, sy - top, stale);
            }

            var lastAt = ((sy + dy) * _shadedWidth) + dx;
            for (var sx = 0; sx < row.Length; sx++, index++, faceAt += _rows)
            {
                var material = _cells[index].Material;
                var wx = _shadedLeft + sx;
                if (sx >= keepFrom && sx < keepTo && stale[Pad + MarginSide + sx] == 0 && Still[(int)material] && _cells[index + _stride].Material != MaterialId.Fire)
                {
                    row[sx] = _lastShaded[lastAt + sx];
                    gloss[sx] = _lastGloss[lastAt + sx];
                }
                else
                {
                    row[sx] = material == MaterialId.None ? Outside : Shade(index, faceAt, wx, wy, tick);
                    gloss[sx] = _faces[faceAt] == 0 ? Gloss[(int)material] : (byte)0;
                }

                if (Glows[(int)material])
                {
                    glows.Add((wx, wy, MaterialCatalog.Get(material).Light));
                }
            }
        }
    }

    /// <summary>
    /// Marks, for buffer rows [<paramref name="from"/>, <paramref name="to"/>) into the band's own marks,
    /// each Cell that differs from the Cell the last shade held at its place, (<paramref name="dx"/>,
    /// <paramref name="dy"/>) along in its buffer, or that it did not hold, spread <see cref="ReadSide"/> columns either way.
    /// </summary>
    private void MarkChanged(int band, int from, int to, int dx, int dy)
    {
        var marks = _changed[band];
        var cells = MemoryMarshal.Cast<Cell, uint>(_cells);
        var last = MemoryMarshal.Cast<Cell, uint>(_lastCells);
        Span<byte> raw = stackalloc byte[_marksWide];
        var (c0, c1) = (Math.Max(0, -dx), Math.Min(_stride, _stride - dx));
        for (var r = from; r < to; r++)
        {
            raw.Fill(1);
            var old = r + dy;
            if ((uint)old < (uint)_rows)
            {
                var (at, lastAt) = (r * _stride, (old * _stride) + dx);
                for (var c = c0; c < c1; c++)
                {
                    raw[Pad + c] = cells[at + c] != last[lastAt + c] ? (byte)1 : (byte)0;
                }
            }

            ref var rawAt = ref MemoryMarshal.GetReference(raw);
            ref var into = ref marks[(r - from) * _marksWide];
            for (var c = Pad; c < _marksWide - Pad; c += Vector128<byte>.Count)
            {
                var spread = Vector128<byte>.Zero;
                for (var side = -ReadSide; side <= ReadSide; side++)
                {
                    spread |= Vector128.LoadUnsafe(ref rawAt, (nuint)(c + side));
                }

                spread.StoreUnsafe(ref into, (nuint)c);
            }
        }
    }

    /// <summary>Marks in <paramref name="stale"/> each Cell of the band's shaded row <paramref name="row"/> whose shade reads a Cell changed since the last shade.</summary>
    private void MarkStale(int band, int row, byte[] stale)
    {
        var marks = _changed[band];
        ref var from = ref marks[row * _marksWide];
        for (var c = 0; c < _marksWide; c += Vector128<byte>.Count)
        {
            var any = Vector128<byte>.Zero;
            for (var r = 0; r <= ReadAbove + ReadBelow; r++)
            {
                any |= Vector128.LoadUnsafe(ref from, (nuint)((r * _marksWide) + c));
            }

            any.StoreUnsafe(ref stale[0], (nuint)c);
        }
    }

    /// <summary>Copies the shaded Cells of frame rows [band * <see cref="BandRows"/>, +<see cref="BandRows"/>) into <paramref name="target"/>, and their gloss into <paramref name="gloss"/> (one byte a frame pixel) when given.</summary>
    internal void DrawBand(Framebuffer target, int band, Span<byte> gloss = default)
    {
        var top = band * BandRows;
        var bottom = Math.Min(top + BandRows, target.Height);
        for (var py = top; py < bottom; py++)
        {
            var from = ((py + _view.Y) * _shadedWidth) + _view.X;
            _shaded.AsSpan(from, target.Width).CopyTo(target.Row(py));
            if (!gloss.IsEmpty)
            {
                _shadedGloss.AsSpan(from, target.Width).CopyTo(gloss.Slice(py * target.Width, target.Width));
            }
        }
    }

    /// <summary>
    /// Queues the lights of the glowing Cells in the view: one per bin of the frame at the centroid of
    /// its glowing Cells, larger and brighter the more there are, wavering by the tick, and stopped by
    /// what stands round it.
    /// </summary>
    internal void End(Camera camera, LightList lights)
    {
        var tick = _shadedFrom.Tick;
        var (width, height) = (_shadedWidth - (2 * Slack), _shadedHeight - (2 * Slack));
        foreach (var glows in _glows)
        {
            foreach (var (wx, wy, light) in glows)
            {
                var (px, py) = (wx - camera.Left, wy - camera.Top);
                if ((uint)px < (uint)width && (uint)py < (uint)height)
                {
                    var bin = (((py >> BinShift) * _binsWide) + (px >> BinShift)) * BinInts;
                    _bins[bin]++;
                    _bins[bin + 1] += px;
                    _bins[bin + 2] += py;
                    _bins[bin + 3] += light.R;
                    _bins[bin + 4] += light.G;
                    _bins[bin + 5] += light.B;
                }
            }
        }

        for (var bin = 0; bin < _bins.Length; bin += BinInts)
        {
            var count = _bins[bin];
            if (count > 0)
            {
                var color = new Rgba32((byte)(_bins[bin + 3] / count), (byte)(_bins[bin + 4] / count), (byte)(_bins[bin + 5] / count));
                // Snapped to a few Cells, so the light keeps its sight while the flames flicker about it.
                var (x, y) = ((camera.Left + (_bins[bin + 1] / count)) & ~3, (camera.Top + (_bins[bin + 2] / count)) & ~3);
                var waver = 88 + (ShadeNoise.Grain(x + (int)(tick >> 2), y) >> 4);
                lights.AddShadowed(x + 2, y + 2, 16 + (Math.Min(count, 384) / 16), color, Math.Min(320, 140 + (3 * count)) * waver / 100);
            }
        }

        Array.Clear(_bins);
    }

    private static Ramp[] DeepRamps()
    {
        var ramps = new Ramp[256];
        foreach (var material in MaterialCatalog.All)
        {
            var shades = material.Shades;
            ramps[(int)material.Id] = new Ramp([.. Enumerable.Range(0, Math.Max(1, shades.Count - 4)).Select(i => shades[i])]);
        }

        return ramps;
    }

    // Liquids shine most and drift; glossy solids less; polished floors faintly.
    private static byte[] GlossById()
    {
        var table = new byte[256];
        foreach (var material in MaterialCatalog.All)
        {
            table[(int)material.Id] = material.Phase == MaterialPhase.Liquid ? (byte)255 : material.Glossy ? (byte)180 : material.Polished ? (byte)70 : (byte)0;
        }

        return table;
    }

    private static bool[] ById(Func<Material, bool> test)
    {
        var table = new bool[256];
        foreach (var material in MaterialCatalog.All)
        {
            table[(int)material.Id] = test(material);
        }

        return table;
    }

    /// <summary>Cliff steps down from a Cell of Height <paramref name="upper"/> to its neighbor of Height <paramref name="lower"/>: steep drops, and the edge of impassable high ground.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int CliffSteps(int upper, int lower) =>
        upper - lower >= CliffStep ? (upper - lower) / CliffStep
        : upper >= FootingCatalog.HighGround && lower < FootingCatalog.HighGround ? 1 : 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // A new grain offset every other tick: independent per Cell, changing twice as slow as the tick.
    private static int Flicker(int x, int y, long tick) => ShadeNoise.Grain(x + (int)((tick >> 1) * 97), y + (int)((tick >> 1) * 53)) >> 2;

    /// <summary>Sizes the buffers for a frame; false when they had to be made anew, so nothing of the last shade is kept.</summary>
    private bool Prepare(int width, int height)
    {
        (_shadedWidth, _shadedHeight) = (width + (2 * Slack), height + (2 * Slack));
        _stride = _shadedWidth + (2 * MarginSide);
        _rows = _shadedHeight + MarginTop + MarginBottom;
        _binsWide = (width >> BinShift) + 1;
        _marksWide = Pad + ((_stride + 15) & ~15) + Pad;
        if (_prepared == (width, height))
        {
            return true;
        }

        _prepared = (width, height);
        var size = _stride * _rows;
        (_cells, _lastCells, _faces, _faceOf) = (new Cell[size], new Cell[size], new byte[size], new MaterialId[size]);
        (_shaded, _lastShaded) = (new Rgba32[_shadedWidth * _shadedHeight], new Rgba32[_shadedWidth * _shadedHeight]);
        (_shadedGloss, _lastGloss) = (new byte[_shadedWidth * _shadedHeight], new byte[_shadedWidth * _shadedHeight]);
        _glows = [.. Enumerable.Range(0, ShadeBands).Select(_ => new List<(int, int, Rgba32)>())];
        _changed = [.. Enumerable.Range(0, ShadeBands).Select(_ => new byte[(BandRows + ReadAbove + ReadBelow) * _marksWide])];
        _stale = [.. Enumerable.Range(0, ShadeBands).Select(_ => new byte[_marksWide])];
        _bins = new int[_binsWide * ((height >> BinShift) + 1) * BinInts];
        return false;
    }

    // faceAt: the Cell's place in the column-major face arrays.
    private Rgba32 Shade(int index, int faceAt, int x, int y, long tick)
    {
        var cell = _cells[index];
        var material = MaterialCatalog.Get(cell.Material);
        return material.Phase switch
        {
            MaterialPhase.Liquid => Liquid(index, x, y, tick, material),
            MaterialPhase.Gas => Gas(index, faceAt, x, y, tick, material),
            MaterialPhase.Energy => Energy(index, x, y, tick, material),
            _ => Ground(index, faceAt, x, y, tick, material),
        };
    }

    private Rgba32 Ground(int index, int faceAt, int x, int y, long tick, Material material)
    {
        var cell = _cells[index];
        var raised = Raised[(int)cell.Material];
        var blocks = Blocks(index);

        // Blocking raised Materials shade their tops in a few flat value clusters, a laid wall's courses only
        // faint there, so it never reads as the floor; laid floors block by block; other ground mottles in small clusters.
        var pattern = raised && blocks ? ((ShadeNoise.Coarse(x + 311, y + 173) - 128) / 2) + (material.Laid != Courses.None ? LaidTone(material.Laid, x, y) / 2 : 0)
            : material.Laid != Courses.None ? LaidTone(material.Laid, x, y)
            : ShadeNoise.Mottle(x, y);
        var t = 56 + (cell.Height - 16) + pattern + Slope(index);

        var face = _faces[faceAt];
        if (face is > 0 and <= MaxFace)
        {
            // The face of the ground above it, in rows darkening downward from a top row that catches a
            // little light, streaked so it reads as rock or earth, not shadow.
            var top = MaterialCatalog.Get(_faceOf[faceAt]);
            var faceMaterial = MaterialCatalog.Get(top.Face == MaterialId.None ? top.Id : top.Face);
            return faceMaterial.Shades.Banded(
                faceMaterial.Laid != Courses.None ? CourseFace(face, x) : FaceTop - ((face - 1) * FaceStep) + (ShadeNoise.Grain(x, y) >> 4) - ((x & 1) * 12),
                x,
                y);
        }

        // A dark outline wherever walkable ground meets ground that blocks walkers, and along the foot of its face.
        if (!blocks && (face == FaceFoot || Blocks(index - 1) || Blocks(index + 1) || Blocks(index - _stride) || Blocks(index + _stride)))
        {
            return material.Shades[0];
        }

        if (CliffSteps(cell.Height, _cells[index + _stride].Height) > 0)
        {
            t += 96;
        }
        else if (CliffSteps(_cells[index - 1].Height, cell.Height) > 0)
        {
            t -= 28;
        }

        if (IsWet(index))
        {
            t -= 56;
        }

        if (raised && blocks)
        {
            if (!Blocks(index + _stride) && CliffSteps(cell.Height, _cells[index + _stride].Height) == 0)
            {
                return material.Shades.At(8 + (ShadeNoise.Grain(x, y) >> 3) + ((x & 1) * 16), x, y);
            }

            // A laid wall's top catches the light above the floor around it.
            t += material.Laid != Courses.None ? WallTop : 0;

            // A rim two ramp steps up on the edges facing the light, and a darker east side turned away from it.
            t += !Blocks(index - _stride) || !Blocks(index - 1) ? 2 * Ramp.Max / (material.Shades.Count - 1) : 0;
            t -= !Blocks(index + 1) ? 40 : 0;

            // Cracks: dark strokes where two fields cross, only in scattered patches.
            t -= ShadeNoise.Coarse(x + 91, y + 37) > 120 && Math.Abs(ShadeNoise.Fine(x + 57, y) - ShadeNoise.Fine(x, y + 131)) < 6 ? 80 : 0;
        }
        else if (raised)
        {
            // Loose stones lying low: a lit chip here and there with its shadow just below it, no rim or foot.
            t += 24 + (ShadeNoise.Grain(x + 29, y) < 28 ? 56 : ShadeNoise.Grain(x + 29, y - 1) < 28 ? -48 : 0);
        }

        if (material.Tufted)
        {
            t += Tuft(index, x, y);
        }
        else if (material.Embers && ShadeNoise.Tuft(x + 7, y + 3) == ShadeNoise.TuftRoot && ShadeNoise.Coarse(x + 5, y) > 160)
        {
            return MaterialCatalog.Get(MaterialId.Fire).Shades.At(40 + Flicker(y, x, tick), x, y);
        }

        // Glints: short diagonal streaks in scattered patches, plus the odd lone sparkle.
        if (material.Glossy && ((((x + y) % 7) == 0 && ShadeNoise.Fine(x + 211, y + 97) > 190) || (ShadeNoise.Grain(x, y) == 0 && (x & 1) == 0)))
        {
            return material.Shades[material.Shades.Count - 1];
        }

        var shade = material.Shades.Banded(t, x, y);
        return IsUnderFlame(index, x, y, tick) ? Lick(x, y, tick) : shade;
    }

    /// <summary>
    /// The tone of a laid Cell: dark mortar at the seams, a lit edge just inside each block's top and
    /// left sides (they face the light), and a value of its own for each block.
    /// </summary>
    private static int LaidTone(Courses courses, int x, int y)
    {
        int row, column, across, down;
        var whole = false;
        if (courses == Courses.Bricks)
        {
            (row, down) = (y >> 2, y & 3);
            var shifted = x + ((row & 1) * 3);
            across = ((shifted % 6) + 6) % 6;
            column = (shifted - across) / 6;
        }
        else
        {
            // Each row shifted its own way; some pairs of narrow slabs lie as one wide slab.
            (row, down) = (y >> 3, y & 7);
            var shifted = x + (ShadeNoise.Grain(row, 7) & 15);
            whole = (ShadeNoise.Grain((shifted >> 4) + 211, row) & 1) == 0;
            across = whole ? shifted & 15 : shifted & 7;
            column = whole ? (shifted >> 4) * 2 : shifted >> 3;
        }

        if (down == 0 || across == 0)
        {
            return Mortar;
        }

        // The lower and right edges turn from the light into the seam, a crevice the light barely reaches.
        var (last, lastAcross) = courses == Courses.Bricks ? (3, 5) : (7, whole ? 15 : 7);
        var edge = down == 1 || across == 1 ? 10 : down == last || across == lastAcross ? -12 : 0;
        return (ShadeNoise.Grain((column * 3) + 17, (row * 5) + 29) >> 3) - 16 + edge;
    }

    /// <summary>
    /// The face of a laid wall, row <paramref name="face"/> from the top: a lit lip, then two courses
    /// of bricks, the lower darker, their joints staggered.
    /// </summary>
    private static int CourseFace(int face, int x)
    {
        if (face == 1)
        {
            return FaceTop + 20;
        }

        var course = (face - 2) >> 1;
        var joint = ((x + (course * 3)) % 6 + 6) % 6 == 0;
        return FaceTop - 30 - (course * 30) - (joint ? 40 : 0) + ((ShadeNoise.Grain((x + (course * 3)) / 6, course) >> 5) - 4);
    }

    /// <summary>Ground rising away from the light (top left) faces it and draws lighter; falling away, darker.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int Slope(int index)
    {
        var reach = (2 * _stride) + 2;
        return Math.Clamp((_cells[index + reach].Height - _cells[index - reach].Height) * 5, -24, 24);
    }

    /// <summary>
    /// Marks the cliff faces of the buffer columns of strip <paramref name="strip"/> in one pass down
    /// each column: a face starts on a Cell below higher ground and runs <see cref="FaceRows"/> rows
    /// per cliff step, at most <see cref="MaxFace"/>, until the ground rises again. Writes only
    /// the strip's columns, after reading their Cells in and around the view.
    /// </summary>
    internal void FindCliffs(int strip)
    {
        var from = strip * StripColumns;
        var to = Math.Min(from + StripColumns, _stride);
        _layer!.CopyCells(_left + from, _top, to - from, _rows, _cells.AsSpan(from), _stride);
        _faces.AsSpan(from * _rows, (to - from) * _rows).Clear();
        for (var c = from; c < to; c++)
        {
            var (run, rows, top, solid) = (0, 0, MaterialId.None, false);
            for (int r = 1, i = _stride + c; r < _rows; r++, i += _stride)
            {
                var above = _cells[i - _stride].Height;
                var here = _cells[i].Height;
                var step = CliffSteps(above, here);
                var foot = false;
                if (step > 0)
                {
                    (run, rows, top, solid) = (1, Math.Min(MaxFace, step * FaceRows), _cells[i - _stride].Ground, Blocks(i - _stride));
                }
                else if (run > 0)
                {
                    var rises = CliffSteps(here, above) > 0;
                    foot = solid && !rises && run >= rows;
                    run = rises || run >= rows ? 0 : run + 1;
                }

                if (run > 0 || foot)
                {
                    var at = (c * _rows) + r;
                    _faceOf[at] = top;
                    _faces[at] = foot ? FaceFoot : (byte)run;
                }
            }
        }
    }

    /// <summary>A tuft's dark root, only where the Cell above is the same Material, so tufts never sit on edges; its blades lit.</summary>
    private int Tuft(int index, int x, int y) => ShadeNoise.Tuft(x, y) switch
    {
        ShadeNoise.TuftRoot => _cells[index - _stride].Material == _cells[index].Material ? -48 : 0,
        ShadeNoise.TuftBlade => 90,
        _ => 0,
    };

    private Rgba32 Liquid(int index, int x, int y, long tick, Material material)
    {
        var cell = _cells[index];
        var shades = material.Shades;
        var slow = material.MovePercent < 50 ? 3 : 1;
        var shore = ShoreDistance(index, cell, Deep + 1);
        var foam = shore == 1 && (!IsSame(index - 1, cell) || !IsSame(index - _stride, cell));
        if (foam || IsRipple(x + (int)(tick / (6 * slow)), y, tick / (90 * slow)))
        {
            return shades[shades.Count - 2];
        }

        // A glossy liquid, such as charged water, shows sparse bright glints crawling across it.
        if (material.Glossy && ShadeNoise.Grain(x + (int)(tick / 2), y - (int)(tick / 3)) < 5)
        {
            return shades[shades.Count - 1];
        }

        // Foam only on shores facing the light; a shore turned from it starts with the shallows,
        // so small puddles read as water lying in the ground, not as outlined blobs.
        shore = Math.Max(shore, 2);

        if (shore < Deep || (shore == Deep && ((x ^ y) & 1) == 0))
        {
            // Two lighter shallows steps toward the shore, the outer one dithered into the deep liquid.
            return shades[shades.Count - Math.Min(shore + 1, Deep)];
        }

        // Calm clusters of the deep colors, darker where the bed lies lower, drifting slowly.
        var drift = (int)(tick / (24 * slow));
        if (material.Sheen)
        {
            // A film: broad bands of a drifting field, alternating the foam and glint colors, dithered thinner
            // from their middle out to their edges.
            var film = ShadeNoise.Coarse(x - drift + 57, y + (drift >> 1) + 91);
            var across = Math.Abs((film % SheenEvery) - SheenBand);
            if ((SheenBand - across) * 10 / SheenBand > Bayer.Threshold(x, y))
            {
                return shades[shades.Count - 1 - ((film / SheenEvery) & 1)];
            }
        }

        return DeepShades[(int)cell.Material].Banded(60 + ((cell.Height - 16) * 3) + ((ShadeNoise.Coarse(x + drift, y) - 128) * 3 / 2), x, y);
    }

    /// <summary>Cells to the nearest Cell of another Material along a row or column, up to <paramref name="limit"/>.</summary>
    private int ShoreDistance(int index, Cell cell, int limit)
    {
        for (var d = 1; d < limit; d++)
        {
            if (!IsSame(index - d, cell) || !IsSame(index + d, cell) || !IsSame(index - (d * _stride), cell) || !IsSame(index + (d * _stride), cell))
            {
                return d;
            }
        }

        return limit;
    }

    /// <summary>Sparse ripples: dashes two or three Cells long on every other row, each lasting one <paramref name="life"/> before others appear.</summary>
    private static bool IsRipple(int x, int y, long life)
    {
        var along = x & 3;
        if ((y & 1) != 0 || along == 3)
        {
            return false;
        }

        var roll = ShadeNoise.Grain((x >> 2) + (int)(life * 37), y + (int)(life * 101));
        return roll < 6 && (along < 2 || (roll & 1) == 0);
    }

    private Rgba32 Gas(int index, int faceAt, int x, int y, long tick, Material material)
    {
        var cell = _cells[index];
        var beneath = MaterialCatalog.Get(cell.Ground);
        var under = Ground(index, faceAt, x, y, tick, beneath);
        var density = 5 + (material.Lifetime > 0 ? cell.State * 8 / material.Lifetime : 8);
        var puff = ShadeNoise.Fine((2 * x) + (int)(tick / 3) + 31, (2 * y) + 17);
        var color = material.Shades.Banded(puff, x, y);

        // Solid where a second drifting field falls under the density, faint elsewhere: clustered puffs, not an even checker.
        return ShadeNoise.Fine(x + (int)(tick / 6) + 211, y + 97) < density * 16 ? color : Rgba32.Lerp(under, color, 60);
    }

    private Rgba32 Energy(int index, int x, int y, long tick, Material material)
    {
        var cell = _cells[index];
        var hot = 0;
        hot += IsSame(index - 1, cell) ? 1 : 0;
        hot += IsSame(index + 1, cell) ? 1 : 0;
        hot += IsSame(index - _stride, cell) ? 1 : 0;
        hot += IsSame(index + _stride, cell) ? 1 : 0;
        // Sampling further south each tick scrolls the noise north, so flames seem to rise.
        var rise = ShadeNoise.Fine((2 * x) + 301, (2 * y) + (2 * (int)tick)) - 128;
        var t = 24 + (hot * 24) + Math.Min(cell.State * 2, 30) + (rise / 2) + ((Flicker(x, y, tick) - 32) / 2);
        return material.Shades.At(t, x, y);
    }

    /// <summary>Some Cells just north of fire show a flame tongue, flickering with the tick.</summary>
    private bool IsUnderFlame(int index, int x, int y, long tick) =>
        _cells[index + _stride].Material == MaterialId.Fire && Flicker(x, y, tick) < 24;

    private static Rgba32 Lick(int x, int y, long tick) =>
        MaterialCatalog.Get(MaterialId.Fire).Shades.At(80 + Flicker(y, x, tick), x, y);

    /// <summary>Ground touching a liquid reads darker, like wet sand at a shore.</summary>
    private bool IsWet(int index) =>
        IsLiquid(index - 1) || IsLiquid(index + 1) || IsLiquid(index - _stride) || IsLiquid(index + _stride);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsLiquid(int index) => Liquids[(int)_cells[index].Material];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsSame(int index, Cell cell) => _cells[index].Material == cell.Material;

    /// <summary>Whether the Cell blocks walkers and stands above them: a wall, rock or impassable high ground.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Blocks(int index) => Solid[(int)_cells[index].Material] || _cells[index].Height >= FootingCatalog.HighGround;
}
