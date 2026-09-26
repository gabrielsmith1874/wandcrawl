using System.Runtime.InteropServices;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Rendering;

/// <summary>How much a Cell stops light, for <see cref="LightField"/>.</summary>
public enum Shade : byte
{
    /// <summary>Light passes over it.</summary>
    Open,

    /// <summary>Low, like a bench or a coffin: its face is lit, it casts a short shadow and light carries on past it.</summary>
    Low,

    /// <summary>Tall, like a wall, a rock or a bookcase: its face is lit and light stops at it.</summary>
    Tall,
}

/// <summary>What the <see cref="LightField"/> baked for one Cell: its light per channel, its ambient occlusion step and how much of the open sky it sees, in steps.</summary>
public readonly record struct FieldLight(int R, int G, int B, int Occlusion, int Sky);

/// <summary>
/// The light of all that never moves, baked Chunk by Chunk over the Material Layer and kept until
/// what it was baked from changes. Scenes queue its static lights every frame (points, moonlight
/// through windows, the open sky under a roof) and the footprints of props standing on the Cells;
/// the Cells say the rest: walls, high ground and raised Materials stop light, low ones cast a short
/// shadow. Each Chunk near the view gets its point lights cast along rays with soft penumbrae and a
/// windowed inverse-square falloff, moonlight from the top left over the Heights (so walls, cliffs and
/// rocks throw shadows down and to the right, softening toward their ends), and ambient occlusion
/// where open floor meets what blocks it, all stepped with a dither anchored to the world. A Chunk in
/// view is baked on the frame it first shows; after that it is baked again only when its statics or
/// the Cells within reach of it change, a few Chunks a frame (the ring just outside the view too,
/// ahead of need), so a frame's cost stays bounded however much changes and its light catches up
/// within a few frames. Presentation only: it reads the Cells between ticks and writes only its own scratch.
/// </summary>
public sealed class LightField
{
    /// <summary>Steps of ambient occlusion above none.</summary>
    public const int OcclusionSteps = 3;

    /// <summary>Steps of open sky above none; a Cell sees all of the sky at this step.</summary>
    public const int SkySteps = 3;

    /// <summary>Height a Tall Cell stands above its own, and a Low one, as moonlight sees them.</summary>
    public const int TallRise = 40;

    public const int LowRise = 8;

    /// <summary>Cells east the moon's (and the sun's) light runs for each Cell south: it falls from the top left, so every shadow and shaft runs down and to the right.</summary>
    public const int MoonSlant = 1;

    /// <summary>Visible parts of a Cell a light sees all of, in <see cref="Visibility"/>.</summary>
    internal const int Visible = 9;

    // Cells a light may start among what it stands on or in (a candle on a desk, a lantern on a wall's face) before they stop it.
    private const int StartClear = 6;

    // The widest a light's source is, in Cells off its middle.
    private const int MaxSource = 3;

    // How many Heights make a Cell of rise, and how high above the ground a light stands, in Cells, for how slopes face it.
    private const int HeightPerCell = 4;
    private const float LampRise = 10;

    // Cells behind a Low Cell that lie in its shadow.
    private const int LowShadow = 7;
    private const int OcclusionReach = 3;
    private const int OcclusionDim = 36;

    // Moonlight falls from the top left: a shadow runs down and to the right, this much Height lower
    // per Cell, fading out over its last SkySoft of depth; the farthest Cells up and left it reads.
    private const int SkyFall = 5;
    private const int SkySoft = 20;
    private const int SkyReach = 40;

    // Cells round the view whose light a frame reads: its slack, and below it the feet of Sprites standing off its bottom edge.
    private const int Margin = 4;
    private const int FootMargin = 64;

    // Stale Chunks baked again in one frame, besides those in view never baked; and frames a Chunk or a light's sight is kept unused.
    private const int Rebakes = 2;
    private const int KeepFrames = 90;

    // Chunks and sights let go that are kept to be reused; sights are sized in steps of this many Cells of reach, so a few sizes serve every light.
    private const int SpareChunks = 32;
    private const int SpareSights = 24;
    private const int SightStep = 8;

    // The Material and Height bytes of two Cells side by side, all that says how a Cell stops light.
    private const ulong Shaping = 0x00FF00FF_00FF00FFUL;

    private const int Size = ChunkCoord.Size;
    private const int Cells = ChunkCoord.CellCount;

    private static readonly Shade[] ByMaterial = ShadesByMaterial();

    private readonly List<(int X, int Y, int Radius, Rgba32 Color, int Strength)> _points = [];
    private readonly List<(int Left, int Right, int Y, double StepX, int Length, Rgba32 Color, int Strength)> _shafts = [];
    private readonly List<(CellBox Box, Shade Shade)> _footprints = [];
    private readonly List<CellBox> _skies = [];
    private readonly List<ulong> _pointDeps = [];

    private readonly Dictionary<ChunkCoord, ChunkLight> _chunks = [];
    private readonly List<ChunkLight> _spare = [];
    private readonly List<int[]> _bakeSums = [];
    private readonly Dictionary<(int X, int Y, int Radius), Sight> _sights = [];
    private readonly List<Sight> _free = [];
    private readonly List<ChunkLight> _baking = [];
    private readonly List<(int Order, ChunkLight Chunk)> _waiting = [];
    private readonly List<int> _unseen = [];
    private readonly List<(int X, int Y, int Radius, byte[] Seen, bool Fine)> _queued = [];
    private readonly Action<int> _seeQueued;
    private readonly List<ChunkCoord> _stale = [];
    private readonly List<(int, int, int)> _unused = [];
    private readonly Action<int> _bake;
    private readonly Action<int> _see;
    private readonly Action<int> _check;
    private bool[] _changed = [];
    private MaterialLayer? _checking;
    private Sight?[] _pointSights = [];
    private bool[] _needed = [];

    private MaterialLayer? _layer;
    private int _frame;
    private int _revisions;
    private (long Tick, long Version) _updated = (-1, -1);

    // The Chunks whose shades rays and moonlight may read this frame, and those whose light it shows.
    private Window _shaded = Window.None;
    private ChunkLight[] _shadeGrid = [];
    private Window _lit = Window.None;
    private ChunkLight[] _litGrid = [];

    public LightField()
    {
        _bake = Bake;
        _see = See;
        _seeQueued = k => Visibility(_queued[k].X, _queued[k].Y, _queued[k].Radius, _queued[k].Seen, _queued[k].Fine);
        _check = i => _changed[i] = Check(_checking!, _shadeGrid[i]);
    }

    /// <summary>Whether the open sky lies only over the boxes queued with <see cref="AddSky"/>, as indoors; otherwise it lies over everything.</summary>
    public bool Roofed { get; set; }

    /// <summary>Chunks baked since this field was made, so tests can tell a kept bake from a new one.</summary>
    public int Bakes { get; private set; }

    /// <summary>Stale Chunks baked again at most in one frame drawn on a new tick; between ticks no Cell changes, so only Chunks in view never baked are.</summary>
    public int MostRebakes { get; set; } = Rebakes;

    /// <summary>The share of the ambient light an occlusion step leaves, out of 256.</summary>
    public static int AmbientLeft(int occlusion) => 256 - (occlusion * OcclusionDim);

    /// <summary>How much a Cell stops light, from its Material and Height alone.</summary>
    public static Shade ShadeOf(Cell cell) => cell.Height >= FootingCatalog.HighGround && cell.Material != MaterialId.None ? Shade.Tall : ByMaterial[(int)cell.Material];

    /// <summary>
    /// Queues a static point light on world Cell (<paramref name="x"/>, <paramref name="y"/>): at its
    /// center <paramref name="strength"/>/256 of <paramref name="color"/>, falling off to nothing at
    /// <paramref name="radius"/>, shadowed by what stands round it. Queue every static light near the view every frame.
    /// </summary>
    public void AddPoint(int x, int y, int radius, Rgba32 color, int strength)
    {
        if (strength > 0 && radius > 0)
        {
            _points.Add((x, y, Math.Min(radius, LightList.MaxRadius), color, strength));
        }
    }

    /// <summary>
    /// Queues light falling from world row <paramref name="y"/>, columns <paramref name="left"/> to
    /// <paramref name="right"/>, along (<paramref name="stepX"/>, 1) per row for <paramref name="length"/>
    /// rows, fading as it goes, stopped by Tall Cells and dimmed behind Low ones: moonlight through a window.
    /// </summary>
    public void AddShaft(int left, int right, int y, double stepX, int length, Rgba32 color, int strength) =>
        _shafts.Add((left, right, y, stepX, length, color, strength));

    /// <summary>Queues a prop's footprint: its Cells stop light as <paramref name="shade"/> says, whatever their Material.</summary>
    public void AddFootprint(CellBox box, Shade shade) => _footprints.Add((box, shade));

    /// <summary>Queues open sky over a box of Cells, where the field is <see cref="Roofed"/>.</summary>
    public void AddSky(CellBox box) => _skies.Add(box);

    /// <summary>Clears the queued statics; what was baked from them is kept.</summary>
    public void Clear()
    {
        _points.Clear();
        _shafts.Clear();
        _footprints.Clear();
        _skies.Clear();
    }

    /// <summary>What the field baked for world Cell (x, y) at the last <see cref="Update(MaterialLayer, Camera, int, int)"/>; no light and the sky as a Cell outside the view sees it elsewhere.</summary>
    public FieldLight At(int x, int y)
    {
        var packed = Packed(x, y);
        return new FieldLight((int)(packed & 255), (int)((packed >> 8) & 255), (int)((packed >> 16) & 255), OcclusionOf(packed), SkyOf(packed));
    }

    /// <summary>How much world Cell (x, y) stops light, as the last update classified it; Open where it did not read.</summary>
    public Shade ShadeAt(int x, int y) => Shaded(x, y) is { } chunk ? chunk.Shades[ChunkCoord.IndexOf(x, y)] : Shade.Open;

    /// <summary>
    /// Readies the light of a <paramref name="width"/> x <paramref name="height"/> view of
    /// <paramref name="layer"/> from <paramref name="camera"/>: reads what changed, bakes the Chunks
    /// whose light is stale, then serves <see cref="At"/>.
    /// </summary>
    public void Update(MaterialLayer layer, Camera camera, int width, int height) => Update(layer, camera, width, height, null);

    internal void Update(MaterialLayer? layer, Camera camera, int width, int height, FixedOrderScheduler? workers)
    {
        if (!ReferenceEquals(layer, _layer))
        {
            (_layer, _litGrid, _shadeGrid, _lit, _shaded, LitChunks) = (layer, [], [], Window.None, Window.None, []);
            _chunks.Clear();
            _sights.Clear();
        }

        _frame++;
        if (layer is null)
        {
            return;
        }

        var newTick = (layer.Tick, layer.Version) != _updated;
        _updated = (layer.Tick, layer.Version);

        var lit = Window.Of(camera.Left - Margin, camera.Top - Margin, camera.Left + width - 1 + Margin, camera.Top + height - 1 + FootMargin);
        var ahead = lit.Grow(1);
        Classify(layer, ahead.Grow(1), workers);
        Gather(ahead);
        _lit = lit;
        if (_litGrid.Length != lit.Wide * lit.High)
        {
            _litGrid = new ChunkLight[lit.Wide * lit.High];
        }

        for (var cy = lit.Y0; cy <= lit.Y1; cy++)
        {
            for (var cx = lit.X0; cx <= lit.X1; cx++)
            {
                _litGrid[((cy - lit.Y0) * lit.Wide) + cx - lit.X0] = ChunkOf(cx, cy);
            }
        }

        // Chunks in view never baked are baked now; any other stale Chunk of the view and the ring
        // ahead waits its turn, a few a frame, those in view and nearest its middle first.
        _baking.Clear();
        _waiting.Clear();
        var (mx, my) = ((lit.X0 + lit.X1) / 2, (lit.Y0 + lit.Y1) / 2);
        for (var cy = ahead.Y0; cy <= ahead.Y1; cy++)
        {
            for (var cx = ahead.X0; cx <= ahead.X1; cx++)
            {
                var chunk = ChunkOf(cx, cy);
                var inView = lit.Contains(cx, cy);
                if (!chunk.Baked && inView)
                {
                    _baking.Add(chunk);
                }
                else if (!chunk.Baked || chunk.BakedFrom != chunk.Statics)
                {
                    // A stale Chunk out of view matters least; one never baked will be needed as the view moves on.
                    var far = Math.Max(Math.Abs(cx - mx), Math.Abs(cy - my)) + (inView || !chunk.Baked ? 0 : 64);
                    _waiting.Add(((far << 16) | _waiting.Count, chunk));
                }
            }
        }

        _waiting.Sort((a, b) => a.Order.CompareTo(b.Order));
        for (var i = 0; i < Math.Min(newTick ? MostRebakes : 0, _waiting.Count); i++)
        {
            _baking.Add(_waiting[i].Chunk);
        }

        while (_bakeSums.Count < _baking.Count)
        {
            _bakeSums.Add(new int[3 * Cells]);
        }

        See(workers);
        Run(workers, _baking.Count, _bake);
        Bakes += _baking.Count;
        if (LitChunks.Length != _litGrid.Length)
        {
            LitChunks = new uint[_litGrid.Length][];
        }

        for (var i = 0; i < _litGrid.Length; i++)
        {
            LitChunks[i] = _litGrid[i].Light;
        }

        Evict();
    }

    /// <summary>
    /// The square that holds how much of each Cell round a light on world Cell (<paramref name="x"/>,
    /// <paramref name="y"/>) it sees, 0 to <see cref="Visible"/>, of side 2 * <paramref name="radius"/> + 1,
    /// kept while it stays put and nothing within its reach changes. For lights that move each frame:
    /// a square not yet known is filled by the next <see cref="SeeQueued"/>, cast from all of the light's
    /// disc when <paramref name="fine"/>, else from its middle alone, for a fifth of the cost. A square
    /// cast from the whole disc also serves a light asking only for its middle, never the other way round.
    /// </summary>
    internal byte[] SeenFrom(int x, int y, int radius, bool fine = true)
    {
        var deps = Dependencies(x, y, radius, radius);
        if (_sights.TryGetValue((x, y, radius), out var sight) && sight.From == deps && (sight.Fine || !fine))
        {
            sight.Used = _frame;
            return sight.Seen;
        }

        sight = Keep(x, y, radius, deps, fine);
        _queued.Add((x, y, radius, sight.Seen, fine));
        return sight.Seen;
    }

    /// <summary>Fills the squares <see cref="SeenFrom"/> handed out since the last call, on the workers, each writing only its own.</summary>
    internal void SeeQueued(FixedOrderScheduler? workers)
    {
        Run(workers, _queued.Count, _seeQueued);
        _queued.Clear();
    }

    /// <summary>A light's size in Cells: the wider it reaches, the larger its flame or glow, and the wider the penumbrae of what it lights.</summary>
    internal static int SourceSize(int radius) => Math.Min(MaxSource, radius / 16);

    /// <summary>The packed light of world Cell (x, y): red, green and blue bytes, then the occlusion step and the sky step.</summary>
    internal uint Packed(int x, int y)
    {
        var (gx, gy) = ((x >> ChunkCoord.SizeShift) - _lit.X0, (y >> ChunkCoord.SizeShift) - _lit.Y0);
        return (uint)gx < (uint)_lit.Wide && (uint)gy < (uint)_lit.High
            ? _litGrid[(gy * _lit.Wide) + gx].Light[ChunkCoord.IndexOf(x, y)]
            : Outside;
    }

    /// <summary>What a Cell no Chunk of the view holds gets: no light, no occlusion, the whole sky unless roofed.</summary>
    internal uint Outside => Roofed ? 0u : (uint)SkySteps << 26;

    internal static int OcclusionOf(uint packed) => (int)(packed >> 24) & 3;

    internal static int SkyOf(uint packed) => (int)(packed >> 26) & 3;

    /// <summary>The Chunks of the view's light, for reading many Cells fast: its window in Chunks, and each Chunk's packed light row by row.</summary>
    internal (int X0, int Y0, int Wide, int High) LitWindow => (_lit.X0, _lit.Y0, _lit.Wide, _lit.High);

    internal uint[][] LitChunks { get; private set; } = [];

    /// <summary>
    /// How much of each Cell round a light on world Cell (<paramref name="x"/>, <paramref name="y"/>)
    /// it sees, 0 to <see cref="Visible"/>, in a square of side 2 * <paramref name="radius"/> + 1, into
    /// <paramref name="visible"/>. The light is a small disc (<see cref="SourceSize"/>): rays cast from its
    /// middle and from four points round its rim mark what they reach, stopping at Tall Cells (but those
    /// they start among) and dimming behind Low ones. A Cell some of the disc sees lies in the penumbra,
    /// which so widens with distance from what casts the shadow and stays hard where the shadow touches
    /// it; each Cell is then softened with its neighbors. No ray passes a Tall Cell, so no light leaks through a wall.
    /// </summary>
    internal void Visibility(int x, int y, int radius, byte[] visible, bool fine = true)
    {
        var size = (2 * radius) + 1;
        Span<byte> reached = stackalloc byte[size * size];
        Span<byte> one = stackalloc byte[size * size];
        Span<Shade> around = stackalloc Shade[size * size];
        Gather(around, x - radius, y - radius, size, size);
        var source = SourceSize(radius);
        var samples = source == 0 || !fine ? 1 : 5;
        for (var sample = 0; sample < samples; sample++)
        {
            var (ox, oy) = sample switch { 1 => (-source, 0), 2 => (source, 0), 3 => (0, -source), 4 => (0, source), _ => (0, 0) };
            one.Clear();
            Cast(one, around, radius, ox, oy);
            for (var i = 0; i < reached.Length; i++)
            {
                reached[i] += one[i];
            }
        }

        // A box of three by three, summed along rows then down columns.
        Span<byte> rows = stackalloc byte[size * size];
        for (var dy = 0; dy < size; dy++)
        {
            for (var dx = 0; dx < size; dx++)
            {
                var i = (dy * size) + dx;
                rows[i] = (byte)(reached[i] + (dx > 0 ? reached[i - 1] : 0) + (dx < size - 1 ? reached[i + 1] : 0));
            }
        }

        // Two marks per sample in each of nine Cells is all of the light.
        var whole = 2 * samples * 9;
        for (var dy = 0; dy < size; dy++)
        {
            for (var dx = 0; dx < size; dx++)
            {
                var i = (dy * size) + dx;
                var sum = rows[i] + (dy > 0 ? rows[i - size] : 0) + (dy < size - 1 ? rows[i + size] : 0);
                visible[i] = reached[i] == 0 ? (byte)0 : (byte)Math.Min(Visible, ((sum * Visible) + (whole / 2)) / whole);
            }
        }
    }

    /// <summary>Casts rays over the <paramref name="around"/> square from (<paramref name="ox"/>, <paramref name="oy"/>) off its middle, marking in <paramref name="reached"/> 2 where they light a Cell and 1 where they only dimly do.</summary>
    private static void Cast(Span<byte> reached, ReadOnlySpan<Shade> around, int radius, int ox, int oy)
    {
        var size = (2 * radius) + 1;
        var rays = Math.Clamp(6 * radius, 32, 384);
        for (var k = 0; k < rays; k++)
        {
            // Steps along the ray in 1/65536 Cells, rounded to the nearest Cell.
            var (s, c) = Turns.SinCos(k * Turns.Whole / rays);
            var (stepX, stepY) = ((int)Math.Round(s * 65536), (int)Math.Round(-c * 65536));
            var (behind, starting) = (0, true);
            for (var t = 0; t <= radius; t++)
            {
                var (dx, dy) = ((((stepX * t) + 32768) >> 16) + ox, (((stepY * t) + 32768) >> 16) + oy);
                if (Math.Abs(dx) > radius || Math.Abs(dy) > radius)
                {
                    break;
                }

                var at = ((dy + radius) * size) + dx + radius;
                var shade = around[at];
                starting &= shade != Shade.Open && t <= StartClear;
                ref var cell = ref reached[at];
                if (shade != Shade.Open && !starting)
                {
                    // The face it strikes is lit; behind a Tall Cell nothing is, behind a Low one only dimly.
                    cell = 2;
                    if (shade == Shade.Tall)
                    {
                        break;
                    }

                    behind = LowShadow;
                    continue;
                }

                cell = Math.Max(cell, behind > 0 ? (byte)1 : (byte)2);
                behind = Math.Max(0, behind - 1);
            }
        }
    }

    /// <summary>Keeps a fresh sight for a light on (x, y) of <paramref name="radius"/>, in place of any stale one, its square reused from a sight let go.</summary>
    private Sight Keep(int x, int y, int radius, ulong deps, bool fine)
    {
        if (_sights.Remove((x, y, radius), out var stale))
        {
            LetGo(stale);
        }

        // Every Cell of a reused square that its light reads is written again, so which one comes back changes nothing.
        var side = (2 * (((radius + SightStep - 1) / SightStep) * SightStep)) + 1;
        var sight = default(Sight);
        for (var i = _free.Count - 1; i >= 0 && sight is null; i--)
        {
            if (_free[i].Seen.Length == side * side)
            {
                (sight, _free[i]) = (_free[i], _free[^1]);
                _free.RemoveAt(_free.Count - 1);
            }
        }

        sight ??= new Sight(new byte[side * side]);
        (sight.From, sight.Used, sight.Fine) = (deps, _frame, fine);
        _sights[(x, y, radius)] = sight;
        return sight;
    }

    private void LetGo(Sight sight)
    {
        if (_free.Count < SpareSights)
        {
            _free.Add(sight);
        }
    }

    private static Shade[] ShadesByMaterial()
    {
        var shades = new Shade[256];
        foreach (var material in MaterialCatalog.All)
        {
            var stops = material.Raised && FootingCatalog.Of(material.Id).Impassable;
            shades[(int)material.Id] = !stops ? Shade.Open : material.Low ? Shade.Low : Shade.Tall;
        }

        return shades;
    }

    private static void Run(FixedOrderScheduler? workers, int count, Action<int> work)
    {
        if (workers is null)
        {
            for (var i = 0; i < count; i++)
            {
                work(i);
            }
        }
        else
        {
            workers.Run(count, work);
        }
    }

    // The step of a falloff from 0 to 1, into GlowMask.Steps, dithered by the Cell so it stays put.
    private static int Step(double fall, int x, int y) =>
        Math.Min(GlowMask.Steps, (int)((fall * GlowMask.Steps) + ((Bayer.Threshold(x, y) + 0.5) / Bayer.Thresholds)));

    private static ulong Mix(ulong hash, long value)
    {
        hash = (hash ^ (ulong)value) * 0x100000001B3;
        return hash ^ (hash >> 29);
    }

    private static int Pack(Rgba32 color) => color.R | (color.G << 8) | (color.B << 16);

    private static int Rise(Shade shade) => shade == Shade.Tall ? TallRise : shade == Shade.Low ? LowRise : 0;

    private ChunkLight? Shaded(int x, int y)
    {
        var (gx, gy) = ((x >> ChunkCoord.SizeShift) - _shaded.X0, (y >> ChunkCoord.SizeShift) - _shaded.Y0);
        return (uint)gx < (uint)_shaded.Wide && (uint)gy < (uint)_shaded.High ? _shadeGrid[(gy * _shaded.Wide) + gx] : null;
    }

    private int TopAt(int x, int y, int fallback) => Shaded(x, y) is { } chunk ? chunk.Tops[ChunkCoord.IndexOf(x, y)] : fallback;

    /// <summary>Brings the shades of every Chunk of <paramref name="window"/> up to date with the Cells and the footprints, reading only what changed since the last frame.</summary>
    private void Classify(MaterialLayer layer, Window window, FixedOrderScheduler? workers)
    {
        if (_shadeGrid.Length != window.Wide * window.High)
        {
            _shadeGrid = new ChunkLight[window.Wide * window.High];
        }

        _shaded = window;
        for (var cy = window.Y0; cy <= window.Y1; cy++)
        {
            for (var cx = window.X0; cx <= window.X1; cx++)
            {
                var coord = new ChunkCoord(cx, cy);
                if (!_chunks.TryGetValue(coord, out var chunk))
                {
                    chunk = _spare.Count > 0 ? _spare[^1] : new ChunkLight();
                    if (_spare.Count > 0)
                    {
                        _spare.RemoveAt(_spare.Count - 1);
                    }

                    chunk.Reset(coord);
                    _chunks.Add(coord, chunk);
                }

                chunk.Used = _frame;
                chunk.Footprints.Clear();
                _shadeGrid[((cy - window.Y0) * window.Wide) + cx - window.X0] = chunk;
            }
        }

        for (var i = 0; i < _footprints.Count; i++)
        {
            var box = _footprints[i].Box;
            var (x0, y0, x1, y1) = Touching(window, box.Left, box.Top, box.Right, box.Bottom);
            for (var cy = y0; cy <= y1; cy++)
            {
                for (var cx = x0; cx <= x1; cx++)
                {
                    ChunkOf(cx, cy).Footprints.Add(i);
                }
            }
        }

        // Each Chunk reads only its own Cells, so the workers check them in any order; revisions are then numbered in order.
        if (_changed.Length < _shadeGrid.Length)
        {
            _changed = new bool[_shadeGrid.Length];
        }

        _checking = layer;
        Run(workers, _shadeGrid.Length, _check);
        for (var i = 0; i < _shadeGrid.Length; i++)
        {
            if (_changed[i])
            {
                _shadeGrid[i].Revision = ++_revisions;
            }
        }
    }

    /// <summary>The Chunk at (<paramref name="cx"/>, <paramref name="cy"/>) of this frame's shaded window.</summary>
    private ChunkLight ChunkOf(int cx, int cy) => _shadeGrid[((cy - _shaded.Y0) * _shaded.Wide) + cx - _shaded.X0];

    /// <summary>Reads again the Cells of <paramref name="chunk"/> that may have changed: every one when its Chunk or footprints changed or a tick went unseen, else the patches the last tick updated or marked.</summary>
    private bool Check(MaterialLayer layer, ChunkLight chunk)
    {
        var source = layer.ChunkAt(chunk.Coord);
        var footprints = 0xcbf29ce484222325UL;
        foreach (var i in chunk.Footprints)
        {
            var (box, shade) = _footprints[i];
            footprints = Mix(Mix(Mix(Mix(Mix(footprints, box.Left), box.Top), box.Right), box.Bottom), (int)shade);
        }

        var changed = false;
        if (!chunk.Classified || !ReferenceEquals(source, chunk.Source) || footprints != chunk.FootprintHash)
        {
            changed = Read(chunk, source, 0, 0, Size - 1, Size - 1);
        }
        else if (source is not null && (chunk.CheckedTick != layer.Tick || chunk.CheckedVersion != layer.Version))
        {
            var patches = chunk.CheckedTick == layer.Tick ? source.Pending
                : chunk.CheckedTick == layer.Tick - 1 ? source.Updating | source.Pending
                : ulong.MaxValue;
            // Most changes (liquids flowing, fire spreading) leave every Material's shade and Height as it was, so only rows whose Materials or Heights differ from those last read are read again.
            var now = MemoryMarshal.Cast<Cell, ulong>(source.Cells.AsSpan());
            for (; patches != 0; patches &= patches - 1)
            {
                var patch = System.Numerics.BitOperations.TrailingZeroCount(patches);
                var (px, py) = ((patch % Chunk.Patches) * Chunk.PatchSize, (patch / Chunk.Patches) * Chunk.PatchSize);
                for (var y = py; y < py + Chunk.PatchSize; y++)
                {
                    var at = ((y * Size) + px) / 2;
                    var was = chunk.Read.AsSpan(at, Chunk.PatchSize / 2);
                    var row = now.Slice(at, Chunk.PatchSize / 2);
                    if (((row[0] & Shaping) != was[0]) | ((row[1] & Shaping) != was[1]) | ((row[2] & Shaping) != was[2]) | ((row[3] & Shaping) != was[3]))
                    {
                        changed |= Read(chunk, source, px, y, px + Chunk.PatchSize - 1, y);
                    }
                }
            }
        }

        (chunk.Source, chunk.Classified, chunk.FootprintHash, chunk.CheckedTick, chunk.CheckedVersion) = (source, true, footprints, layer.Tick, layer.Version);
        return changed;
    }

    /// <summary>Classifies local Cells [x0, x1] x [y0, y1] of <paramref name="chunk"/>, footprints over Cells; true when any changed.</summary>
    private bool Read(ChunkLight chunk, Chunk? source, int x0, int y0, int x1, int y1)
    {
        var changed = !chunk.Classified;
        var (shades, tops, read) = (chunk.Shades, chunk.Tops, chunk.Read);

        // Under footprints a Cell is written twice, so what it was is kept to tell whether it changed.
        var footprinted = chunk.Footprints.Count > 0;
        var (wide, high) = (x1 - x0 + 1, y1 - y0 + 1);
        Span<Shade> wasShades = stackalloc Shade[footprinted ? wide * high : 0];
        Span<short> wasTops = stackalloc short[footprinted ? wide * high : 0];
        for (var y = y0; footprinted && y <= y1; y++)
        {
            shades.AsSpan((y * Size) + x0, wide).CopyTo(wasShades.Slice((y - y0) * wide, wide));
            tops.AsSpan((y * Size) + x0, wide).CopyTo(wasTops.Slice((y - y0) * wide, wide));
        }
        var cells = source is null ? default : MemoryMarshal.Cast<Cell, ulong>(source.Cells.AsSpan());
        for (var y = y0; y <= y1; y++)
        {
            for (var x = x0; x <= x1; x++)
            {
                var i = (y * Size) + x;
                var cell = source is null ? default : source.Cells[i];
                var shade = ShadeOf(cell);
                var top = (short)(cell.Height + Rise(shade));
                changed |= !footprinted && (shades[i] != shade || tops[i] != top);
                (shades[i], tops[i]) = (shade, top);
            }

            // Reads start and end on whole pairs of Cells: a Chunk, or a row of a patch.
            for (var k = ((y * Size) + x0) / 2; k <= ((y * Size) + x1) / 2; k++)
            {
                read[k] = cells.IsEmpty ? 0 : cells[k] & Shaping;
            }
        }

        // Footprints over the Cells read, in the order queued.
        var (ox, oy) = (chunk.Coord.OriginX, chunk.Coord.OriginY);
        foreach (var f in chunk.Footprints)
        {
            var (box, shade) = _footprints[f];
            for (var y = Math.Max(y0, box.Top - oy); y <= Math.Min(y1, box.Bottom - oy); y++)
            {
                for (var x = Math.Max(x0, box.Left - ox); x <= Math.Min(x1, box.Right - ox); x++)
                {
                    var i = (y * Size) + x;
                    (shades[i], tops[i]) = (shade, (short)((source is null ? 0 : source.Cells[i].Height) + Rise(shade)));
                }
            }
        }

        if (footprinted)
        {
            for (var y = y0; y <= y1; y++)
            {
                var was = (y - y0) * wide;
                changed |= !shades.AsSpan((y * Size) + x0, wide).SequenceEqual(wasShades.Slice(was, wide)) || !tops.AsSpan((y * Size) + x0, wide).SequenceEqual(wasTops.Slice(was, wide));
            }
        }

        return changed;
    }

    /// <summary>Lists this frame's statics touching each Chunk of <paramref name="window"/> and signs each Chunk with them and the shades within reach, so a changed signature means a stale bake.</summary>
    private void Gather(Window window)
    {
        for (var cy = window.Y0; cy <= window.Y1; cy++)
        {
            for (var cx = window.X0; cx <= window.X1; cx++)
            {
                var chunk = ChunkOf(cx, cy);
                chunk.Points.Clear();
                chunk.Shafts.Clear();
                chunk.Sky = !Roofed;
                chunk.Statics = Mix(0xcbf29ce484222325UL, Roofed ? 1 : 0);
            }
        }

        _pointDeps.Clear();
        for (var i = 0; i < _points.Count; i++)
        {
            var (x, y, radius, color, strength) = _points[i];
            var deps = Dependencies(x, y, radius, radius);
            _pointDeps.Add(deps);
            var hash = Mix(Mix(Mix(Mix(Mix(Mix(0x9E3779B97F4A7C15UL, x), y), radius), Pack(color)), strength), (long)deps);
            var (x0, y0, x1, y1) = Touching(window, x - radius, y - radius, x + radius, y + radius);
            for (var cy = y0; cy <= y1; cy++)
            {
                for (var cx = x0; cx <= x1; cx++)
                {
                    var chunk = ChunkOf(cx, cy);
                    chunk.Points.Add(i);
                    chunk.Statics = Mix(chunk.Statics, (long)hash);
                }
            }
        }

        for (var i = 0; i < _shafts.Count; i++)
        {
            var (left, right, y, stepX, length, color, strength) = _shafts[i];
            var drift = (int)Math.Floor((length * stepX) + 0.5);
            var hash = Mix(Mix(Mix(Mix(Mix(Mix(Mix(3, left), right), y), (long)(stepX * 1024)), length), Pack(color)), strength);
            hash = Mix(hash, (long)Dependencies((left + right + drift) / 2, y + (length / 2), (Math.Abs(drift) + right - left + 1) / 2, length / 2));
            var (x0, y0, x1, y1) = Touching(window, Math.Min(left, left + drift), y, Math.Max(right, right + drift), y + length);
            for (var cy = y0; cy <= y1; cy++)
            {
                for (var cx = x0; cx <= x1; cx++)
                {
                    var chunk = ChunkOf(cx, cy);
                    chunk.Shafts.Add(i);
                    chunk.Statics = Mix(chunk.Statics, (long)hash);
                }
            }
        }

        foreach (var sky in _skies)
        {
            var (x0, y0, x1, y1) = Touching(window, sky.Left - 1, sky.Top - 1, sky.Right + 1, sky.Bottom + 1);
            for (var cy = y0; cy <= y1; cy++)
            {
                for (var cx = x0; cx <= x1; cx++)
                {
                    var chunk = ChunkOf(cx, cy);
                    chunk.Sky = true;
                    chunk.Statics = Mix(Mix(Mix(Mix(Mix(chunk.Statics, 5), sky.Left), sky.Top), sky.Right), sky.Bottom);
                }
            }
        }

        // Its moonlight and occlusion read the shades of the Chunks round it; its lights and shafts, those they were signed with.
        for (var cy = window.Y0; cy <= window.Y1; cy++)
        {
            for (var cx = window.X0; cx <= window.X1; cx++)
            {
                var chunk = ChunkOf(cx, cy);
                for (var dy = -1; dy <= 1; dy++)
                {
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        chunk.Statics = Mix(chunk.Statics, ChunkOf(cx + dx, cy + dy).Revision);
                    }
                }
            }
        }
    }

    /// <summary>The Chunks of <paramref name="window"/> a box of world Cells touches, as a rectangle of Chunks, empty when none.</summary>
    private static (int X0, int Y0, int X1, int Y1) Touching(Window window, int left, int top, int right, int bottom) =>
        (Math.Max(window.X0, left >> ChunkCoord.SizeShift), Math.Max(window.Y0, top >> ChunkCoord.SizeShift),
            Math.Min(window.X1, right >> ChunkCoord.SizeShift), Math.Min(window.Y1, bottom >> ChunkCoord.SizeShift));

    /// <summary>A signature of the shades round a light, so what it sees is worked out again when any of them changes.</summary>
    private ulong Dependencies(int x, int y, int radiusX, int radiusY)
    {
        var hash = 0xcbf29ce484222325UL;
        for (var cy = (y - radiusY) >> ChunkCoord.SizeShift; cy <= (y + radiusY) >> ChunkCoord.SizeShift; cy++)
        {
            for (var cx = (x - radiusX) >> ChunkCoord.SizeShift; cx <= (x + radiusX) >> ChunkCoord.SizeShift; cx++)
            {
                hash = Mix(hash, Shaded(cx << ChunkCoord.SizeShift, cy << ChunkCoord.SizeShift)?.Revision ?? -1);
            }
        }

        return hash;
    }

    /// <summary>Works out what each point light of the Chunks being baked sees, where it is not already known, on the workers; points on one Cell of one radius share a sight.</summary>
    private void See(FixedOrderScheduler? workers)
    {
        if (_needed.Length < _points.Count)
        {
            (_needed, _pointSights) = (new bool[_points.Count * 2], new Sight?[_points.Count * 2]);
        }

        Array.Clear(_needed);
        _unseen.Clear();
        foreach (var chunk in _baking)
        {
            foreach (var i in chunk.Points)
            {
                if (_needed[i])
                {
                    continue;
                }

                _needed[i] = true;
                var (x, y, radius, _, _) = _points[i];
                var deps = _pointDeps[i];
                if (_sights.TryGetValue((x, y, radius), out var sight) && sight.From == deps && sight.Fine)
                {
                    sight.Used = _frame;
                    _pointSights[i] = sight;
                }
                else
                {
                    _pointSights[i] = Keep(x, y, radius, deps, true);
                    _unseen.Add(i);
                }
            }
        }

        Run(workers, _unseen.Count, _see);
    }

    private void See(int k)
    {
        var i = _unseen[k];
        var (x, y, radius, _, _) = _points[i];
        Visibility(x, y, radius, _pointSights[i]!.Seen);
    }

    /// <summary>Bakes Chunk <paramref name="k"/> of this frame's list: its point lights and shafts, its moonlight, its occlusion, packed. Writes only that Chunk.</summary>
    private void Bake(int k)
    {
        var chunk = _baking[k];
        var sums = _bakeSums[k];
        var light = chunk.Light;
        Array.Clear(sums);
        Span<(float X, float Y, float Tilt)> slopes = stackalloc (float, float, float)[chunk.Points.Count > 0 ? Cells : 0];
        if (chunk.Points.Count > 0)
        {
            Slopes(chunk, slopes);
        }

        foreach (var i in chunk.Points)
        {
            AddPoint(chunk, sums, i, slopes);
        }

        foreach (var i in chunk.Shafts)
        {
            AddShaft(chunk, sums, i);
        }

        Span<byte> sky = stackalloc byte[Cells];
        Span<byte> occlusion = stackalloc byte[Cells];
        if (chunk.Sky)
        {
            Moonlight(chunk, sky);
        }
        else
        {
            sky.Clear();
        }

        Occlude(chunk, occlusion);
        for (var i = 0; i < Cells; i++)
        {
            var (r, g, b) = (Math.Min(255, sums[3 * i]), Math.Min(255, sums[(3 * i) + 1]), Math.Min(255, sums[(3 * i) + 2]));
            light[i] = (uint)r | ((uint)g << 8) | ((uint)b << 16) | ((uint)occlusion[i] << 24) | ((uint)sky[i] << 26);
        }

        (chunk.BakedFrom, chunk.Baked) = (chunk.Statics, true);
    }

    private void AddPoint(ChunkLight chunk, int[] sums, int index, ReadOnlySpan<(float X, float Y, float Tilt)> slopes)
    {
        var (x, y, radius, color, strength) = _points[index];
        var seen = _pointSights[index]!.Seen;
        var size = (2 * radius) + 1;
        var (ox, oy) = (chunk.Coord.OriginX, chunk.Coord.OriginY);
        var reach = radius * radius;
        for (var cy = Math.Max(oy, y - radius); cy <= Math.Min(oy + Size - 1, y + radius); cy++)
        {
            for (var cx = Math.Max(ox, x - radius); cx <= Math.Min(ox + Size - 1, x + radius); cx++)
            {
                var (dx, dy) = (cx - x, cy - y);
                var sees = seen[((dy + radius) * size) + dx + radius];
                var squared = (dx * dx) + (dy * dy);
                if (sees > 0 && squared < reach)
                {
                    var at = ((cy - oy) * Size) + cx - ox;
                    var fall = Math.Min(1, GlowMask.FalloffOfSquare(squared, reach) * Facing(slopes[at], dx, dy));
                    Add(sums, at, color, strength * Step(fall * sees / Visible, cx, cy) / GlowMask.Steps);
                }
            }
        }
    }

    /// <summary>
    /// How much more or less a Cell sloping by <paramref name="slope"/> (Cells of rise per Cell, east
    /// and south) takes of a light standing (<paramref name="dx"/>, <paramref name="dy"/>) Cells before
    /// it, against flat ground: a slope turned toward the light takes more, one turned away less, as a
    /// surface lit by a lamp held above it does.
    /// </summary>
    internal static float Facing((float X, float Y, float Tilt) slope, int dx, int dy) =>
        slope.Tilt == 0 ? 1 : Math.Clamp(((slope.X * dx) + (slope.Y * dy) + LampRise) * slope.Tilt / LampRise, 0.25f, 1.75f);

    /// <summary>The slope of each open Cell of <paramref name="chunk"/>, from the Heights of the open Cells either side of it, with how much it tilts from flat (1 over the length of its normal); none on flat ground.</summary>
    private void Slopes(ChunkLight chunk, Span<(float X, float Y, float Tilt)> slopes)
    {
        var (ox, oy) = (chunk.Coord.OriginX, chunk.Coord.OriginY);
        var (shades, tops) = (chunk.Shades, chunk.Tops);
        for (var y = 0; y < Size; y++)
        {
            var edgeRow = y == 0 || y == Size - 1;
            for (var x = 0; x < Size; x++)
            {
                var i = (y * Size) + x;
                if (shades[i] != Shade.Open)
                {
                    slopes[i] = default;
                    continue;
                }

                int east, west, south, north;
                if (edgeRow || x == 0 || x == Size - 1)
                {
                    int Top(int wx, int wy) => ShadeAt(wx, wy) == Shade.Open ? TopAt(wx, wy, tops[i]) : tops[i];
                    var (wx, wy) = (ox + x, oy + y);
                    (east, west, south, north) = (Top(wx + 1, wy), Top(wx - 1, wy), Top(wx, wy + 1), Top(wx, wy - 1));
                }
                else
                {
                    // Inside the Chunk its own shades and Tops serve, the common case.
                    int Top(int at) => shades[at] == Shade.Open ? tops[at] : tops[i];
                    (east, west, south, north) = (Top(i + 1), Top(i - 1), Top(i + Size), Top(i - Size));
                }

                var (sx, sy) = ((east - west) / (2f * HeightPerCell), (south - north) / (2f * HeightPerCell));
                slopes[i] = sx == 0 && sy == 0 ? default : (sx, sy, 1 / MathF.Sqrt((sx * sx) + (sy * sy) + 1));
            }
        }
    }

    private void AddShaft(ChunkLight chunk, int[] sums, int index)
    {
        var (left, right, y, stepX, length, color, strength) = _shafts[index];
        var (ox, oy) = (chunk.Coord.OriginX, chunk.Coord.OriginY);
        for (var column = left; column <= right; column++)
        {
            var edge = Math.Min(column - left, right - column) < 2 ? 0.5 : 1;
            var behind = 0;
            for (var t = 0; t < length; t++)
            {
                var (cx, cy) = (column + (int)Math.Floor((t * stepX) + 0.5), y + t);
                var shade = ShadeAt(cx, cy);
                if (shade == Shade.Tall && t > 0)
                {
                    break;
                }

                behind = shade == Shade.Low ? LowShadow : Math.Max(0, behind - 1);
                if ((uint)(cx - ox) < Size && (uint)(cy - oy) < Size)
                {
                    var fall = (double)(length - t) / length * edge * (behind > 0 && shade == Shade.Open ? 0.35 : 1);
                    Add(sums, ((cy - oy) * Size) + cx - ox, color, strength * Step(fall, cx, cy) / GlowMask.Steps);
                }
            }
        }
    }

    /// <summary>
    /// How much of the open sky each Cell of <paramref name="chunk"/> sees, in steps: the moon stands to
    /// the top left, so the top of the shadow over a Cell is the highest Top up and to the left of it,
    /// less <see cref="SkyFall"/> a Cell, carried down each diagonal in one pass; a Cell lies as deep in
    /// shadow as that top stands over its own, softened across the shadow's edge. Where the field is
    /// <see cref="Roofed"/>, only Cells under a queued sky see any.
    /// </summary>
    private void Moonlight(ChunkLight chunk, Span<byte> sky)
    {
        // The Tops of the Chunk and of the reach up and to the left of it, one Cell more on every side for the soft edge.
        const int Wide = SkyReach + Size + 2;
        var (ox, oy) = (chunk.Coord.OriginX, chunk.Coord.OriginY);
        var (left, top) = (ox - SkyReach - 1, oy - SkyReach - 1);
        Span<short> tops = stackalloc short[Wide * Wide];
        Gather(tops, left, top, Wide, Wide, short.MinValue);
        Span<int> above = stackalloc int[Wide];
        Span<int> here = stackalloc int[Wide];

        // Depths of the Cells round the Chunk, one wider on each side.
        const int Round = Size + 2;
        Span<int> depth = stackalloc int[Round * Round];
        above.Fill(short.MinValue);
        here[0] = short.MinValue;
        for (var r = 1; r < Wide; r++)
        {
            var row = tops.Slice((r - 1) * Wide, Wide);
            for (var c = 1; c < Wide; c++)
            {
                here[c] = Math.Max(row[c - 1], above[c - 1]) - SkyFall;
            }

            if (r >= SkyReach)
            {
                var own = tops.Slice((r * Wide) + SkyReach, Round);
                var into = depth.Slice((r - SkyReach) * Round, Round);
                for (var c = 0; c < Round; c++)
                {
                    into[c] = Math.Clamp(here[c + SkyReach] - own[c], 0, SkySoft);
                }
            }

            var swap = above;
            above = here;
            here = swap;
        }

        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var (wx, wy) = (ox + x, oy + y);
                if (Roofed && !UnderSky(wx, wy))
                {
                    sky[(y * Size) + x] = 0;
                    continue;
                }

                // Across the shadow's edge, which runs down and to the right, its depth is shared with its neighbors either side.
                var d = ((y + 1) * Round) + x + 1;
                var soft = ((2 * depth[d]) + depth[d - Round + 1] + depth[d + Round - 1]) / 4;

                // The lit share in steps, dithered: ((SkySoft - soft) / SkySoft * SkySteps) + (threshold + 1/2) / Thresholds, in integers.
                var step = ((((SkySoft - soft) * SkySteps * 2 * Bayer.Thresholds) + (((2 * Bayer.Threshold(wx, wy)) + 1) * SkySoft)) / (2 * SkySoft * Bayer.Thresholds));
                sky[(y * Size) + x] = (byte)Math.Min(SkySteps, step);
            }
        }
    }

    /// <summary>Copies the Tops of a box of world Cells into <paramref name="into"/>, row by row, a run of a Chunk at a time; <paramref name="outside"/> where no Chunk was read.</summary>
    private void Gather(Span<short> into, int left, int top, int width, int height, short outside)
    {
        for (var row = 0; row < height; row++)
        {
            var y = top + row;
            for (var column = 0; column < width;)
            {
                var x = left + column;
                var run = Math.Min(Size - (x & ChunkCoord.Mask), width - column);
                var to = into.Slice((row * width) + column, run);
                if (Shaded(x, y) is { } chunk)
                {
                    chunk.Tops.AsSpan(ChunkCoord.IndexOf(x, y), run).CopyTo(to);
                }
                else
                {
                    to.Fill(outside);
                }

                column += run;
            }
        }
    }

    /// <summary>As <see cref="Gather(Span{short}, int, int, int, int, short)"/>, for the shades.</summary>
    private void Gather(Span<Shade> into, int left, int top, int width, int height)
    {
        for (var row = 0; row < height; row++)
        {
            var y = top + row;
            for (var column = 0; column < width;)
            {
                var x = left + column;
                var run = Math.Min(Size - (x & ChunkCoord.Mask), width - column);
                var to = into.Slice((row * width) + column, run);
                if (Shaded(x, y) is { } chunk)
                {
                    chunk.Shades.AsSpan(ChunkCoord.IndexOf(x, y), run).CopyTo(to);
                }
                else
                {
                    to.Clear();
                }

                column += run;
            }
        }
    }

    private bool UnderSky(int x, int y)
    {
        foreach (var box in _skies)
        {
            if (box.Contains(x, y))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Works out the ambient occlusion of every open Cell of <paramref name="chunk"/> from what blocks round it, nearer counting more.</summary>
    private void Occlude(ChunkLight chunk, Span<byte> occlusion)
    {
        // A table of blocked Cells summed from the top left over the Chunk and the reach round it, so each ring of neighbors is counted in a few reads.
        const int Span = Size + (2 * OcclusionReach);
        const int W = Span + 1;
        var (left, top) = (chunk.Coord.OriginX - OcclusionReach, chunk.Coord.OriginY - OcclusionReach);
        Span<Shade> shades = stackalloc Shade[Span * Span];
        Gather(shades, left, top, Span, Span);
        Span<int> sums = stackalloc int[W * W];
        sums[..W].Clear();
        for (var y = 0; y < Span; y++)
        {
            sums[(y + 1) * W] = 0;
            for (var x = 0; x < Span; x++)
            {
                var blocked = shades[(y * Span) + x] != Shade.Open ? 1 : 0;
                sums[((y + 1) * W) + x + 1] = blocked + sums[(y * W) + x + 1] + sums[((y + 1) * W) + x] - sums[(y * W) + x];
            }
        }

        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (chunk.Shades[(y * Size) + x] != Shade.Open)
                {
                    occlusion[(y * Size) + x] = 0;
                    continue;
                }

                // A blocked neighbor r Cells away is in the boxes of r to the reach, so it weighs reach + 1 - r.
                var (sx, sy) = (x + OcclusionReach, y + OcclusionReach);
                var weight = 0;
                for (var r = 1; r <= OcclusionReach; r++)
                {
                    var (x0, y0, x1, y1) = (sx - r, sy - r, sx + r + 1, sy + r + 1);
                    weight += sums[(y1 * W) + x1] - sums[(y0 * W) + x1] - sums[(y1 * W) + x0] + sums[(y0 * W) + x0];
                }

                // Stepped with a dither anchored to the world, so the darkening sits still.
                var (wx, wy) = (chunk.Coord.OriginX + x, chunk.Coord.OriginY + y);
                var level = (weight * 4) + Bayer.Threshold(wx, wy);
                occlusion[(y * Size) + x] = (byte)Math.Min(OcclusionSteps, level / 44);
            }
        }
    }

    private static void Add(int[] sums, int i, Rgba32 color, int amount)
    {
        if (amount > 0)
        {
            sums[3 * i] += color.R * amount >> 8;
            sums[(3 * i) + 1] += color.G * amount >> 8;
            sums[(3 * i) + 2] += color.B * amount >> 8;
        }
    }

    private void Evict()
    {
        _stale.Clear();
        foreach (var (coord, chunk) in _chunks)
        {
            if (_frame - chunk.Used > KeepFrames)
            {
                _stale.Add(coord);
            }
        }

        foreach (var coord in _stale)
        {
            _chunks.Remove(coord, out var chunk);
            if (_spare.Count < SpareChunks)
            {
                _spare.Add(chunk!);
            }
        }

        _unused.Clear();
        foreach (var (key, sight) in _sights)
        {
            if (_frame - sight.Used > KeepFrames)
            {
                _unused.Add(key);
            }
        }

        foreach (var key in _unused)
        {
            _sights.Remove(key, out var sight);
            LetGo(sight!);
        }
    }

    /// <summary>A rectangle of Chunks, all bounds inclusive.</summary>
    private readonly record struct Window(int X0, int Y0, int X1, int Y1)
    {
        public static readonly Window None = new(0, 0, -1, -1);

        public int Wide => X1 - X0 + 1;

        public int High => Y1 - Y0 + 1;

        public static Window Of(int left, int top, int right, int bottom) =>
            new(left >> ChunkCoord.SizeShift, top >> ChunkCoord.SizeShift, right >> ChunkCoord.SizeShift, bottom >> ChunkCoord.SizeShift);

        public Window Grow(int by) => new(X0 - by, Y0 - by, X1 + by, Y1 + by);

        public bool Contains(int x, int y) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1;
    }

    /// <summary>What a light sees from where it stands, and the shades it was worked out from; let go and reused when stale.</summary>
    private sealed class Sight(byte[] seen)
    {
        public byte[] Seen { get; } = seen;

        public ulong From { get; set; }

        public int Used { get; set; }

        /// <summary>Cast from the light's whole disc rather than its middle alone.</summary>
        public bool Fine { get; set; }
    }

    /// <summary>One Chunk's worth of the field: what its Cells stop and how high they stand, what was read to know it, and its baked light; reused for another Chunk once let go.</summary>
    private sealed class ChunkLight
    {
        public ChunkCoord Coord { get; private set; }

        public Shade[] Shades { get; } = new Shade[Cells];

        public short[] Tops { get; } = new short[Cells];

        /// <summary>The Materials and Heights of its Cells when last read, two Cells to an entry.</summary>
        public ulong[] Read { get; } = new ulong[Cells / 2];

        public Chunk? Source { get; set; }

        public bool Classified { get; set; }

        public long CheckedTick { get; set; }

        public long CheckedVersion { get; set; }

        public ulong FootprintHash { get; set; }

        /// <summary>Changes whenever its shades do, so what was baked from them can tell.</summary>
        public int Revision { get; set; }

        public int Used { get; set; }

        public uint[] Light { get; } = new uint[Cells];

        public bool Baked { get; set; }

        public ulong BakedFrom { get; set; }

        // This frame's statics touching it, whether it sees the sky, and their signature with the shades round it.
        public List<int> Points { get; } = [];

        public List<int> Shafts { get; } = [];

        public List<int> Footprints { get; } = [];

        public bool Sky { get; set; }

        public ulong Statics { get; set; }

        /// <summary>Makes it the Chunk at <paramref name="coord"/>, not yet read or baked.</summary>
        public void Reset(ChunkCoord coord)
        {
            (Coord, Source, Classified, CheckedTick, CheckedVersion, FootprintHash, Revision, Baked, BakedFrom) = (coord, null, false, 0, 0, 0, 0, false, 0);
            Points.Clear();
            Shafts.Clear();
            Footprints.Clear();
        }
    }
}
