using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Rendering;

/// <summary>How much of the world's lighting is drawn: all of it, a cheaper part for slower machines, or none (the ambient alone, for benching).</summary>
public enum LightingDetail
{
    High,
    Low,
    Off,
}

/// <summary>
/// Lights queued for one frame, such as fire, projectiles, explosions and lanterns, over the baked
/// light of the <see cref="Field"/>, applied after Cells, Sprites and particles over an
/// <see cref="AmbientLight"/> that dims the whole frame: each light brings back the colors beneath
/// it as a pool with an inverse-square falloff, and every lit pixel goes through the
/// <see cref="ToneCurve"/>, so bursts flare without clipping. Light is exposed as an eye adapted to the
/// frame sees it: less under a bright sky, more at night, and less in a frame crowded with bursts, so
/// a barrage flares without washing out. The sights of the lights casting shadows are worked out on
/// the workers, and kept while a light stands still. The cost is bounded however many lights
/// crowd a frame: lights off screen are culled and the rest ranked by how much of the screen they
/// light; the strongest few queued with <see cref="AddShadowed"/> are stopped by what the field's
/// Cells stop, and a few more queued with <see cref="AddShadowedOnly"/>; the frame is cut into bins,
/// each summing at most a few lights at full resolution from its own list; wide unshadowed lights, and any light a full bin has no room for, are summed
/// at a quarter of the resolution and smoothly scaled back up, dithered to the world. Sums are
/// integers added four channels at a time, so any machine and any worker count give the same frame.
/// A Sprite's pixels take the light of the Cell just before their Sprite's foot, so a wall's face and
/// a bookcase are lit as the floor before them is. Wet and polished ground, and all open ground in
/// the rain, shows glints of the light that falls on it; the strongest lights also light the air
/// round them in a faint haze.
/// </summary>
public sealed class LightList
{
    /// <summary>Largest radius a light can have; larger ones are clamped.</summary>
    public const int MaxRadius = 64;

    /// <summary>Width in pixels of a bin; a bin is as tall as a band.</summary>
    public const int BinWidth = 32;

    /// <summary>Most lights one frame casts shadows for, at <see cref="LightingDetail.High"/>.</summary>
    public const int MostShadowed = 8;

    /// <summary>Most lights queued with <see cref="AddShadowedOnly"/> one frame casts shadows for besides, at <see cref="LightingDetail.High"/>: they are seen from baked lights, whose sights are kept, so they cost little.</summary>
    public const int MostShadowedOnly = 8;

    // Of those, how many cast from their whole disc.
    private const int FineShadows = 2;

    // The coarse sums are a quarter of the resolution each way.
    private const int CoarseShift = 2;
    private const int Coarse = 1 << CoarseShift;

    // How much a light brightens the colors beneath it, and how much it adds on top, out of 256.
    private const int Reveal = 420;
    private const int Glow = 64;

    // Sprites take less: light lifts their value and adds only a trace of its own color, so an Entity keeps its identity in a light pool.
    private const int SpriteReveal = 200;
    private const int SpriteGlow = 10;
    private const int SpriteMaxScale = 320;

    // Four ints per mask step: red, green, blue and a spare lane, so a step is added in one vector.
    private const int ShareLength = 4 * (GlowMask.Steps + 1);

    // How a baked light fades up a Sprite from its foot: this much less per row, out of 256, down to the least.
    private const int FaceLightFade = 5;
    private const int FaceLightLeast = 90;

    // Ambients: each sky step with each occlusion step for the ground, each sky step for Sprites.
    private const int GroundAmbients = (LightField.SkySteps + 1) * (LightField.OcclusionSteps + 1);
    private const int Ambients = GroundAmbients + LightField.SkySteps + 1;

    // How bright the open ambient may be before the eye adapts and lights show less, out of 255.
    private const int AdaptFrom = 200;

    // And how much brighter they show at most when it adapts to the dark, out of 256.
    private const int MostExposure = 352;

    // How much light a frame holds before the eye adapts to it: the summed strength of its lights over the area they light, per pixel of the frame, out of 256 a pixel.
    private const long CrowdFrom = 96;
    private const long CrowdAdapt = 384;

    // Light a glossy pixel needs before it glints, and the gloss a puddle Sprite shows.
    private const int GlintFrom = 36;
    private const int WetGloss = 220;

    // Lights stronger than this light the air round them: how far, in quarters of their radius, and what share of the excess.
    private const int HazeFrom = 300;
    private const int HazeReach = 3;
    private const int HazeShare = 5;

    // A light's falloff over its squared distance out of its radius, in 1/4096, for the coarse sums.
    private const int FalloffSteps = 1024;
    private static readonly int[] FalloffBySquare = BuildFalloff();

    // A mask step as far as a light's sight sees the Cell under it: step * seen / LightField.Visible, looked up.
    private static readonly byte[] SeenSteps = [.. Enumerable.Range(0, (GlowMask.Steps + 1) * (LightField.Visible + 1)).Select(i => (byte)(i / (LightField.Visible + 1) * (i % (LightField.Visible + 1)) / LightField.Visible))];

    private readonly GlowMask?[] _masks = new GlowMask?[MaxRadius + 1];
    private Light[] _lights = new Light[64];
    private int _count;

    private Camera _camera;
    private long _tick;
    private int _width;
    private int _height;

    // Ready for the bands after Prepare: each light's screen center, the rank keys of those on screen, each one's kind, sight and what each mask step adds per channel.
    private (int X, int Y)[] _centers = [];
    private long[] _order = [];
    private int _visible;
    private long _influence;
    private byte[] _kind = [];
    private int[] _sightOf = [];
    private int[] _shares = [];
    private readonly Sight[] _sights = new Sight[MostShadowed + MostShadowedOnly];
    private int _sightCount;

    // The full-resolution lights of each bin, and the four-lane sums of every frame pixel.
    private int _binsWide;
    private int _cap;
    private int[] _binCount = [];
    private int[] _binLights = [];
    private int[] _sum = [];

    // The quarter-resolution sums, one texel of border all round: four lanes a texel, red, green and blue light and the haze.
    private int _coarseWide;
    private int _coarseHigh;
    private int[] _coarse = [];

    // For each row of texels, the first and last texel any light reached this frame; first past last where none did.
    private (int From, int To)[] _coarseSpans = [];
    private bool _anyCoarse;

    private readonly Rgba32[] _ambients = new Rgba32[Ambients];
    private readonly byte[] _dim = new byte[Ambients * 3 * 256];
    private AmbientLight? _dimFor;
    private int _skyExposure = 256;
    private int _exposure = 256;

    private enum Kind : byte
    {
        Culled,
        Fine,
        Coarse,
    }

    public int Count => _count;

    /// <summary>How much of the lighting is drawn; at <see cref="LightingDetail.Off"/> the frame is only dimmed to its ambient.</summary>
    public LightingDetail Detail { get; set; }

    /// <summary>How wet open ground is, 0 to 255, as rain leaves it: wet ground glints where light falls.</summary>
    public int Wetness { get; set; }

    /// <summary>Lights the last <see cref="Prepare"/> was queued, for the bench.</summary>
    public int LastCount { get; private set; }

    /// <summary>The light baked from what never moves, whose Cells also shadow the lights queued with <see cref="AddShadowed"/>.</summary>
    public LightField Field { get; } = new();

    /// <summary>Lights one frame casts shadows for at <paramref name="detail"/>.</summary>
    public static int Shadowed(LightingDetail detail) => detail switch
    {
        LightingDetail.High => MostShadowed,
        LightingDetail.Low => 2,
        _ => 0,
    };

    /// <summary>Lights one bin sums at full resolution at <paramref name="detail"/>; the rest are summed coarsely.</summary>
    public static int BinCap(LightingDetail detail) => detail == LightingDetail.High ? 12 : 6;

    /// <summary>Queues a light on world Cell (<paramref name="x"/>, <paramref name="y"/>) with <paramref name="strength"/>/256 of <paramref name="color"/> at its center; past 256 it flares.</summary>
    public void Add(int x, int y, int radius, Rgba32 color, int strength = 256) => Queue(x, y, radius, color, strength, false, false, x, y);

    /// <summary>
    /// Queues a light as <see cref="Add"/> does whose light the <see cref="Field"/>'s Cells stop, casting
    /// their shadows, such as the Wizard's lantern, fire or an explosion, seen from <paramref name="from"/>
    /// (default its own Cell): a light drawn part of the way between two ticks keeps the sight of the Cell
    /// it stood on at the latest. Only the strongest few of a frame cast shadows; the rest light as plain ones.
    /// </summary>
    public void AddShadowed(int x, int y, int radius, Rgba32 color, int strength = 256, (int X, int Y)? from = null)
    {
        var (fx, fy) = from ?? (x, y);
        Queue(x, y, radius, color, strength, true, false, fx, fy);
    }

    /// <summary>
    /// Queues a light as <see cref="AddShadowed"/> does that lights nothing in a frame it casts no
    /// shadows in, rather than lighting through walls as a plain one: the wavering part of a light whose
    /// steady part the <see cref="Field"/> bakes.
    /// </summary>
    public void AddShadowedOnly(int x, int y, int radius, Rgba32 color, int strength, (int X, int Y) from) =>
        Queue(x, y, radius, color, strength, true, true, from.X, from.Y);

    /// <summary>Clears the queued lights and the field's queued statics.</summary>
    public void Clear()
    {
        _count = 0;
        Field.Clear();
    }

    /// <summary>
    /// Dims all of <paramref name="target"/> to <paramref name="ambient"/>, then lights it with the
    /// queued lights; <paramref name="marks"/> says which pixels Sprites cover, as
    /// <see cref="SpriteBatch.Draw"/> marks them. For a frame drawn outside a <see cref="WorldRenderer"/>.
    /// </summary>
    public void Apply(Framebuffer target, Camera camera, AmbientLight ambient, ReadOnlySpan<byte> marks)
    {
        Prepare(target, camera, ambient, target.Height, 0, null);
        ApplyBand(target, marks, 0, 0, target.Height);
    }

    /// <summary>
    /// Readies the lit apply of the queued lights over <paramref name="ambient"/> in bands of
    /// <paramref name="bandRows"/> frame rows, for <see cref="ApplyBand"/>, after the field's update for the same frame.
    /// </summary>
    /// <param name="tick">Times the glints on water, in ticks.</param>
    /// <param name="workers">Work out the sights of the lights casting shadows, when given.</param>
    internal void Prepare(Framebuffer target, Camera camera, AmbientLight ambient, int bandRows, long tick, FixedOrderScheduler? workers)
    {
        (_camera, _tick, _width, _height) = (camera, tick, target.Width, target.Height);
        LastCount = _count;
        if (Detail == LightingDetail.Off)
        {
            _count = 0;
        }

        Reserve(target, bandRows);
        Rank();
        Shadow();
        Field.SeeQueued(workers);
        Bin(bandRows);
        Splat();
        if (_dimFor != ambient)
        {
            Dims(ambient);
        }

        // A frame crowded with light, such as a barrage of explosions, is seen by an eye adapted to it, so it flares without washing out.
        var crowd = _influence / Math.Max(1, _width * _height);
        _exposure = crowd <= CrowdFrom ? _skyExposure : (int)(_skyExposure * CrowdAdapt / (CrowdAdapt + crowd - CrowdFrom));
    }

    /// <summary>
    /// The lit apply for band <paramref name="band"/>, frame rows [<paramref name="top"/>, <paramref name="bottom"/>),
    /// after <see cref="Prepare"/>. Bands never overlap in what they read or write, so they can be lit in parallel.
    /// </summary>
    /// <param name="marks">What <see cref="SpriteBatch"/> marked for each frame pixel.</param>
    /// <param name="foot">For each frame pixel a Sprite covers, the frame row of that Sprite's foot, whose Cell lights it; -1 elsewhere. Empty for none.</param>
    /// <param name="gloss">How glossy the Cell under each frame pixel is, 0 to 255, as <see cref="CellRenderer"/> shaded it. Empty for none.</param>
    internal void ApplyBand(Framebuffer target, ReadOnlySpan<byte> marks, int band, int top, int bottom, ReadOnlySpan<short> foot = default, ReadOnlySpan<byte> gloss = default)
    {
        var width = target.Width;
        _sum.AsSpan(4 * top * width, 4 * (bottom - top) * width).Clear();
        for (var tx = 0; tx < _binsWide; tx++)
        {
            var bin = (band * _binsWide) + tx;
            var (left, right) = (tx * BinWidth, Math.Min(width, (tx + 1) * BinWidth));
            for (var k = 0; k < _binCount[bin]; k++)
            {
                var i = _binLights[(bin * _cap) + k];
                if (_sightOf[i] >= 0)
                {
                    AccumulateShadowed(i, left, right, top, bottom, width, foot);
                }
                else
                {
                    Accumulate(i, left, right, top, bottom, width);
                }
            }
        }

        if (_anyCoarse)
        {
            AddCoarse(top, bottom, width);
        }

        Compose(target, marks, top, bottom, foot, gloss);
    }

    /// <summary>The light summed on frame pixel (<paramref name="x"/>, <paramref name="y"/>) by the last <see cref="ApplyBand"/> of its band, baked light too, per channel.</summary>
    internal (int R, int G, int B) LightAt(int x, int y)
    {
        var j = 4 * ((y * _width) + x);
        return (_sum[j], _sum[j + 1], _sum[j + 2]);
    }

    private static int[] BuildFalloff()
    {
        var table = new int[FalloffSteps + 1];
        for (var i = 0; i <= FalloffSteps; i++)
        {
            table[i] = (int)(GlowMask.Falloff(Math.Sqrt((double)i / FalloffSteps)) * 4096);
        }

        return table;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Ground(int sky, int occlusion) => (sky * (LightField.OcclusionSteps + 1)) + occlusion;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Sprite(int sky) => GroundAmbients + sky;

    // A channel lit by light, before the tone curve.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Lit(int color, int ambient, int light) => (color * (ambient + 1 + (light * Reveal >> 8)) >> 8) + (light * Glow >> 8);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int LitSprite(int color, int ambient, int light) =>
        (color * Math.Min(SpriteMaxScale, ambient + 1 + (light * SpriteReveal >> 8)) >> 8) + Math.Min(SpriteGlow, light * Glow >> 8);

    // Whether a light's circle reaches the bin whose top-left pixel is (left, top).
    private static bool Touches(int cx, int cy, int r, int left, int top, int bandRows)
    {
        var dx = Math.Max(0, Math.Max(left - cx, cx - (left + BinWidth - 1)));
        var dy = Math.Max(0, Math.Max(top - cy, cy - (top + bandRows - 1)));
        return (dx * dx) + (dy * dy) <= r * r;
    }

    private void Queue(int x, int y, int radius, Rgba32 color, int strength, bool shadowed, bool only, int fx, int fy)
    {
        if (strength <= 0 || radius <= 0)
        {
            return;
        }

        if (_count == _lights.Length)
        {
            Array.Resize(ref _lights, _count * 2);
        }

        _lights[_count++] = new Light(x, y, Math.Min(radius, MaxRadius), color, strength, shadowed, only, fx, fy);
    }

    /// <summary>Grows the per-frame scratch to the frame and the lights queued; it is kept, so a steady frame allocates nothing.</summary>
    private void Reserve(Framebuffer target, int bandRows)
    {
        if (_sum.Length != target.Pixels.Length * 4)
        {
            _sum = new int[target.Pixels.Length * 4];
        }

        if (_centers.Length < _count)
        {
            var size = Math.Max(64, _count * 2);
            (_centers, _order, _kind, _sightOf, _shares) = (new (int, int)[size], new long[size], new byte[size], new int[size], new int[size * ShareLength]);
        }

        _binsWide = (target.Width + BinWidth - 1) / BinWidth;
        var bins = _binsWide * ((target.Height + bandRows - 1) / bandRows);
        _cap = BinCap(Detail);
        if (_binCount.Length < bins)
        {
            (_binCount, _binLights) = (new int[bins], new int[bins * BinCap(LightingDetail.High)]);
        }

        (_coarseWide, _coarseHigh) = (((target.Width + Coarse - 1) >> CoarseShift) + 2, ((target.Height + Coarse - 1) >> CoarseShift) + 2);
        if (_coarse.Length < _coarseWide * _coarseHigh * 4)
        {
            (_coarse, _coarseSpans) = (new int[_coarseWide * _coarseHigh * 4], new (int, int)[_coarseHigh]);
            _anyCoarse = false;
        }
    }

    /// <summary>Culls the lights that light nothing on screen and ranks the rest by how much of it they light: strength times lit area, ties by queue order.</summary>
    private void Rank()
    {
        (_visible, _influence) = (0, 0);
        for (var i = 0; i < _count; i++)
        {
            ref readonly var light = ref _lights[i];
            var (sx, sy) = (_camera.ScreenX(light.X), _camera.ScreenY(light.Y));
            _centers[i] = (sx, sy);
            _sightOf[i] = -1;
            _kind[i] = (byte)Kind.Culled;
            var r = light.Radius;
            var wide = Math.Min(_width, sx + r + 1) - Math.Max(0, sx - r);
            var high = Math.Min(_height, sy + r + 1) - Math.Max(0, sy - r);
            if (wide > 0 && high > 0)
            {
                var influence = (long)light.Strength * wide * high;

                // The eye adapts to bursts, not to the waver of a baked light, or every flame would pump the whole frame.
                _influence += light.Only ? 0 : influence;
                _order[_visible++] = (influence << 24) | (uint)(0xFFFFFF - i);
            }
        }

        _order.AsSpan(0, _visible).Sort();
    }

    /// <summary>The light of rank <paramref name="rank"/>, 0 the strongest.</summary>
    private int Ranked(int rank) => 0xFFFFFF - (int)(_order[_visible - 1 - rank] & 0xFFFFFF);

    /// <summary>
    /// Gives the strongest shadowed lights the sight of the field's Cells from where they are seen, as
    /// many as the detail casts, and as many again of those shown only shadowed; a light seen from the
    /// Cell of one already given a wide enough sight shares it.
    /// </summary>
    private void Shadow()
    {
        _sightCount = 0;
        var most = Shadowed(Detail);
        var mostOnly = Detail == LightingDetail.High ? MostShadowedOnly : 0;
        for (var rank = 0; rank < _visible && most + mostOnly > 0; rank++)
        {
            var i = Ranked(rank);
            ref readonly var light = ref _lights[i];
            if (!light.Shadowed)
            {
                continue;
            }

            // Seen from elsewhere, the sight reaches as much farther as the light stands from it.
            var reach = Math.Min(MaxRadius, light.Radius + Math.Max(Math.Abs(light.X - light.FromX), Math.Abs(light.Y - light.FromY)));
            var shared = -1;
            for (var s = 0; s < _sightCount && shared < 0; s++)
            {
                shared = _sights[s].X == light.FromX && _sights[s].Y == light.FromY && _sights[s].Radius >= reach ? s : -1;
            }

            if (shared < 0)
            {
                if ((light.Only ? mostOnly : most) == 0)
                {
                    continue;
                }

                // The strongest few cast from their whole disc, with penumbrae that widen from what casts them; the rest from their middle.
                // One shown only shadowed casts as the baked light it wavers over, whose sight is kept, from its whole disc.
                (most, mostOnly) = light.Only ? (most, mostOnly - 1) : (most - 1, mostOnly);
                shared = _sightCount++;
                _sights[shared] = new Sight(Field.SeenFrom(light.FromX, light.FromY, reach, light.Only || shared < FineShadows), light.FromX, light.FromY, reach);
            }

            _sightOf[i] = shared;
        }
    }

    /// <summary>
    /// Sorts the lights into bins, strongest first, with what each mask step of each adds: a shadowed
    /// light, or a narrow one, goes into the list of every bin it touches while each has room; one
    /// that would overflow any, and every wide unshadowed light, is summed coarsely instead.
    /// </summary>
    private void Bin(int bandRows)
    {
        var bins = _binsWide * ((_height + bandRows - 1) / bandRows);
        Array.Clear(_binCount, 0, bins);
        var coarseFrom = Detail == LightingDetail.High ? 20 : 12;
        for (var rank = 0; rank < _visible; rank++)
        {
            var i = Ranked(rank);
            var light = _lights[i];
            if (light.Only && _sightOf[i] < 0)
            {
                continue;
            }

            var (cx, cy) = _centers[i];
            var r = light.Radius;
            var share = _shares.AsSpan(i * ShareLength, ShareLength);
            for (var step = 1; step <= GlowMask.Steps; step++)
            {
                var amount = step * light.Strength / GlowMask.Steps;
                (share[4 * step], share[(4 * step) + 1], share[(4 * step) + 2]) = (light.Color.R * amount >> 8, light.Color.G * amount >> 8, light.Color.B * amount >> 8);
            }

            _masks[r] ??= new GlowMask(r, r);
            var (tx0, tx1) = (Math.Max(0, cx - r) / BinWidth, Math.Min(_width - 1, cx + r) / BinWidth);
            var (ty0, ty1) = (Math.Max(0, cy - r) / bandRows, Math.Min(_height - 1, cy + r) / bandRows);
            var fits = _sightOf[i] >= 0 || r < coarseFrom;
            for (var ty = ty0; fits && ty <= ty1; ty++)
            {
                for (var tx = tx0; fits && tx <= tx1; tx++)
                {
                    fits = !Touches(cx, cy, r, tx * BinWidth, ty * bandRows, bandRows) || _binCount[(ty * _binsWide) + tx] < _cap;
                }
            }

            _kind[i] = (byte)(fits ? Kind.Fine : light.Only ? Kind.Culled : Kind.Coarse);
            if (!fits)
            {
                _sightOf[i] = -1;
                continue;
            }

            for (var ty = ty0; ty <= ty1; ty++)
            {
                for (var tx = tx0; tx <= tx1; tx++)
                {
                    var bin = (ty * _binsWide) + tx;
                    if (Touches(cx, cy, r, tx * BinWidth, ty * bandRows, bandRows))
                    {
                        _binLights[(bin * _cap) + _binCount[bin]++] = i;
                    }
                }
            }
        }
    }

    /// <summary>Sums the coarse lights, and the haze of the strongest, into their quarter-resolution texels.</summary>
    private void Splat()
    {
        for (var j = 0; j < _coarseHigh && _anyCoarse; j++)
        {
            var (from, to) = _coarseSpans[j];
            if (from <= to)
            {
                _coarse.AsSpan(4 * ((j * _coarseWide) + from), 4 * (to - from + 1)).Clear();
            }
        }

        _coarseSpans.AsSpan(0, _coarseHigh).Fill((int.MaxValue, -1));

        _anyCoarse = false;
        for (var rank = 0; rank < _visible; rank++)
        {
            var i = Ranked(rank);
            ref readonly var light = ref _lights[i];
            if (_kind[i] == (byte)Kind.Coarse)
            {
                SplatLight(_centers[i], light.Radius, light.Color.R * light.Strength, light.Color.G * light.Strength, light.Color.B * light.Strength, 0);
                _anyCoarse = true;
            }

            if (light.Strength > HazeFrom && Detail == LightingDetail.High && _kind[i] != (byte)Kind.Culled)
            {
                SplatLight(_centers[i], Math.Max(2, light.Radius * HazeReach / 4), 0, 0, 0, 255 * (light.Strength - HazeFrom) / HazeShare);
                _anyCoarse = true;
            }
        }
    }

    /// <summary>Adds a light centered on frame pixel <paramref name="center"/>, at its middle (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>, <paramref name="haze"/>)/256 per lane, to every coarse texel whose middle it reaches.</summary>
    private void SplatLight((int X, int Y) center, int radius, int r, int g, int b, int haze)
    {
        // Texel i's middle lies on frame x = Coarse * (i - 1) + 1.5; measured in half pixels from the light's middle, 8i - 5 - (2x + 1).
        var (hx, hy) = ((2 * center.X) + 1, (2 * center.Y) + 1);
        var reach = 2 * radius;
        var i0 = Math.Max(0, (hx - reach + 12) >> 3);
        var i1 = Math.Min(_coarseWide - 1, (hx + reach + 5) >> 3);
        var j0 = Math.Max(0, (hy - reach + 12) >> 3);
        var j1 = Math.Min(_coarseHigh - 1, (hy + reach + 5) >> 3);
        var reached = reach * reach;
        var scale = ((long)FalloffSteps << 16) / reached;
        var lanes = Vector128.Create(r, g, b, haze);
        ref var texels = ref MemoryMarshal.GetArrayDataReference(_coarse);
        for (var j = j0; j <= j1; j++)
        {
            ref var span = ref _coarseSpans[j];
            span = (Math.Min(span.From, i0), Math.Max(span.To, i1));
            var dy = (8 * j) - 5 - hy;
            for (var i = i0; i <= i1; i++)
            {
                var dx = (8 * i) - 5 - hx;
                var d = (dx * dx) + (dy * dy);
                if (d >= reached)
                {
                    continue;
                }

                // Lanes of at most 255 * 1024 times a falloff of at most 4096 stay inside an int only a step at a time.
                var f = FalloffBySquare[(int)((d * scale) >> 16)];
                var at = (nuint)(4 * ((j * _coarseWide) + i));
                (Vector128.LoadUnsafe(ref texels, at) + (((lanes >>> 4) * f) >>> 16)).StoreUnsafe(ref texels, at);
            }
        }
    }

    /// <summary>The ambient and dimmed color of every channel value per ambient, since most pixels see no light.</summary>
    private void Dims(AmbientLight ambient)
    {
        for (var sky = 0; sky <= LightField.SkySteps; sky++)
        {
            var open = Rgba32.Lerp(ambient.Shaded, ambient.Open, sky * 256 / LightField.SkySteps);
            for (var o = 0; o <= LightField.OcclusionSteps; o++)
            {
                var left = LightField.AmbientLeft(o);
                _ambients[Ground(sky, o)] = new Rgba32((byte)(open.R * left >> 8), (byte)(open.G * left >> 8), (byte)(open.B * left >> 8));
            }

            _ambients[Sprite(sky)] = Rgba32.Lerp(ambient.SpriteShaded, ambient.SpriteOpen, sky * 256 / LightField.SkySteps);
        }

        var tone = ToneCurve.Values;
        for (var a = 0; a < Ambients; a++)
        {
            for (var c = 0; c < 256; c++)
            {
                _dim[(3 * a * 256) + c] = tone[Lit(c, _ambients[a].R, 0)];
                _dim[(((3 * a) + 1) * 256) + c] = tone[Lit(c, _ambients[a].G, 0)];
                _dim[(((3 * a) + 2) * 256) + c] = tone[Lit(c, _ambients[a].B, 0)];
            }
        }

        // The eye adapts to the sky: a lamp or a spell shows less by day and more by night.
        var bright = ((2 * ambient.Open.R) + (5 * ambient.Open.G) + ambient.Open.B) / 8;
        _skyExposure = bright <= AdaptFrom ? Math.Min(MostExposure, 256 * AdaptFrom / Math.Max(1, bright)) : 256 * AdaptFrom * AdaptFrom / (bright * bright);
        _dimFor = ambient;
    }

    /// <summary>Adds light <paramref name="i"/> to the sums of frame columns [left, right) and rows [top, bottom), each mask step adding its share in one vector.</summary>
    private void Accumulate(int i, int left, int right, int top, int bottom, int width)
    {
        var (cx, cy) = _centers[i];
        var mask = _masks[_lights[i].Radius]!;
        var (mx0, my0) = (cx - mask.RadiusX, cy - mask.RadiusY);
        var (x0, x1) = (Math.Max(left, mx0) - mx0, Math.Min(right, mx0 + mask.Width) - mx0);
        var (y0, y1) = (Math.Max(top, my0), Math.Min(bottom, my0 + mask.Height));

        // The clipping keeps every index in range, so the hot loop skips bounds checks.
        ref var sums = ref MemoryMarshal.GetArrayDataReference(_sum);
        ref var shares = ref MemoryMarshal.GetArrayDataReference(_shares);
        var shareAt = (nuint)(i * ShareLength);
        for (var py = y0; py < y1; py++)
        {
            var my = py - my0;
            var steps = mask.Row(my);
            var (lit, end) = mask.Lit(my);
            var row = (nuint)(4 * ((py * width) + mx0));
            for (var mx = Math.Max(x0, lit); mx < Math.Min(x1, end); mx++)
            {
                var step = steps[mx];
                if (step > 0)
                {
                    var at = row + (nuint)(4 * mx);
                    (Vector128.LoadUnsafe(ref sums, at) + Vector128.LoadUnsafe(ref shares, shareAt + (nuint)(4 * step))).StoreUnsafe(ref sums, at);
                }
            }
        }
    }

    /// <summary>As <see cref="Accumulate"/>, but each mask pixel only as far as its light's sight sees the Cell under it (or at its Sprite's foot); none past its reach.</summary>
    private void AccumulateShadowed(int i, int left, int right, int top, int bottom, int width, ReadOnlySpan<short> foot)
    {
        var (cx, cy) = _centers[i];
        var mask = _masks[_lights[i].Radius]!;
        var sight = _sights[_sightOf[i]];
        var size = (2 * sight.Radius) + 1;
        var seen = sight.Seen;
        var (mx0, my0) = (cx - mask.RadiusX, cy - mask.RadiusY);
        var (x0, x1) = (Math.Max(left, mx0) - mx0, Math.Min(right, mx0 + mask.Width) - mx0);
        var (y0, y1) = (Math.Max(top, my0), Math.Min(bottom, my0 + mask.Height));

        // Frame pixel (px, py) lies over the Cell (px, py) + origin of the sight's square.
        var (ox, oy) = (_camera.Left - sight.X + sight.Radius, _camera.Top - sight.Y + sight.Radius);
        ref var sums = ref MemoryMarshal.GetArrayDataReference(_sum);
        ref var shares = ref MemoryMarshal.GetArrayDataReference(_shares);
        var shareAt = (nuint)(i * ShareLength);
        for (var py = y0; py < y1; py++)
        {
            var my = py - my0;
            var steps = mask.Row(my);
            var (lit, end) = mask.Lit(my);
            for (var mx = Math.Max(x0, lit); mx < Math.Min(x1, end); mx++)
            {
                var px = mx0 + mx;
                var footRow = foot.IsEmpty ? (short)-1 : foot[(py * width) + px];
                var (sx, sy) = (px + ox, (footRow >= 0 ? footRow + 1 : py) + oy);
                if (steps[mx] == 0 || (uint)sx >= (uint)size || (uint)sy >= (uint)size)
                {
                    continue;
                }

                var step = SeenSteps[(steps[mx] * (LightField.Visible + 1)) + seen[(sy * size) + sx]];
                if (step > 0)
                {
                    var at = (nuint)(4 * ((py * width) + px));
                    (Vector128.LoadUnsafe(ref sums, at) + Vector128.LoadUnsafe(ref shares, shareAt + (nuint)(4 * step))).StoreUnsafe(ref sums, at);
                }
            }
        }
    }

    /// <summary>
    /// Adds the coarse texels to the sums of frame rows [<paramref name="top"/>, <paramref name="bottom"/>),
    /// each pixel weighed between the four texels round it (a row of texels blended down, then across),
    /// dithered in steps of four by its world Cell so the steps sit still.
    /// </summary>
    private void AddCoarse(int top, int bottom, int width)
    {
        Span<int> mixed = stackalloc int[4 * _coarseWide];
        ref var texels = ref MemoryMarshal.GetArrayDataReference(_coarse);
        ref var row = ref MemoryMarshal.GetReference(mixed);
        ref var sums = ref MemoryMarshal.GetArrayDataReference(_sum);
        for (var y = top; y < bottom; y++)
        {
            // Texel j's middle lies on frame y = 4 (j - 1) + 1.5, so a pixel's lies (2y + 6) / 8 texels in.
            var v = (2 * y) + 6;
            var (j, fy) = (v >> 3, v & 7);
            var (from, to) = (Math.Min(_coarseSpans[j].From, _coarseSpans[j + 1].From), Math.Max(_coarseSpans[j].To, _coarseSpans[j + 1].To));
            if (from > to)
            {
                continue;
            }

            // Only the pixels between the texels either side of those lit see any of it.
            (from, to) = (Math.Max(0, from - 1), Math.Min(_coarseWide - 2, to));
            var (above, below) = ((nuint)(4 * j * _coarseWide), (nuint)(4 * (j + 1) * _coarseWide));
            var (wa, wb) = (Vector128.Create(8 - fy), Vector128.Create(fy));
            for (var i = from; i <= to + 1; i++)
            {
                var at = (nuint)(4 * i);
                ((Vector128.LoadUnsafe(ref texels, above + at) * wa) + (Vector128.LoadUnsafe(ref texels, below + at) * wb)).StoreUnsafe(ref row, at);
            }

            var wy = _camera.Top + y;
            var pixel = (nuint)(4 * y * width);
            for (var x = Math.Max(0, (4 * from) - 3); x < Math.Min(width, (4 * to) + 1); x++)
            {
                var u = (2 * x) + 6;
                var (at, fx) = ((nuint)(4 * (u >> 3)), u & 7);
                var blend = (Vector128.LoadUnsafe(ref row, at) * (8 - fx)) + (Vector128.LoadUnsafe(ref row, at + 4) * fx);
                var dither = Vector128.Create(Bayer.Threshold(_camera.Left + x, wy) << 4);
                var into = pixel + (nuint)(4 * x);
                (Vector128.LoadUnsafe(ref sums, into) + (((blend + dither) >> 8) << 2)).StoreUnsafe(ref sums, into);
            }
        }
    }

    /// <summary>
    /// Lights the band's pixels: the full-resolution sums, the coarse ones scaled up, and the field's
    /// baked light at the pixel (or its Sprite's foot), over the ambient of its sky and occlusion,
    /// through the tone curve; then the glints and the haze. Leaves each pixel's light in its sums, for the rain.
    /// </summary>
    private void Compose(Framebuffer target, ReadOnlySpan<byte> marks, int top, int bottom, ReadOnlySpan<short> foot, ReadOnlySpan<byte> gloss)
    {
        var pixels = target.Pixels;
        var width = target.Width;
        var dim = _dim;
        var sum = _sum;
        var (x0, y0, wide, high) = Field.LitWindow;
        var chunks = Field.LitChunks;
        var outside = Field.Outside;
        if (Detail == LightingDetail.Off)
        {
            (wide, high) = (0, 0);
        }

        var (left, above) = (_camera.Left, _camera.Top);
        // At Low, rain leaves no sheen: only liquids, polished floors and puddles glint.
        var wet = Detail == LightingDetail.High ? Math.Clamp(Wetness, 0, 255) : 0;
        var exposure = _exposure;
        for (var y = top; y < bottom; y++)
        {
            // The Cells of a row lie in runs of one Chunk each, so its light is looked up once a run.
            var wy = above + y;
            var gy = (wy >> ChunkCoord.SizeShift) - y0;
            var rowAt = (wy & ChunkCoord.Mask) << ChunkCoord.SizeShift;
            for (var x = 0; x < width;)
            {
                var wx = left + x;
                var run = Math.Min(width - x, ChunkCoord.Size - (wx & ChunkCoord.Mask));
                var gx = (wx >> ChunkCoord.SizeShift) - x0;
                var light = (uint)gx < (uint)wide && (uint)gy < (uint)high ? chunks[(gy * wide) + gx] : null;
                var at = rowAt + (wx & ChunkCoord.Mask);
                for (var end = x + run; x < end; x++, wx++, at++)
                {
                    var i = (y * width) + x;
                    var footRow = foot.IsEmpty ? (short)-1 : foot[i];
                    var packed = footRow < 0 ? light?[at] ?? outside : FieldAt(wx, above + footRow + 1, x0, y0, wide, high, chunks, outside);
                    int lr = (int)(packed & 255), lg = (int)((packed >> 8) & 255), lb = (int)((packed >> 16) & 255);
                    if (footRow > y)
                    {
                        // Light from the floor fades up a Sprite's height, so a wall's face is brightest at its foot.
                        var keep = Math.Max(FaceLightLeast, 256 - ((footRow - y) * FaceLightFade));
                        (lr, lg, lb) = (lr * keep >> 8, lg * keep >> 8, lb * keep >> 8);
                    }

                    var j = 4 * i;
                    var (r, g, b) = ((sum[j] + lr) * exposure >> 8, (sum[j + 1] + lg) * exposure >> 8, (sum[j + 2] + lb) * exposure >> 8);
                    (sum[j], sum[j + 1], sum[j + 2]) = (r, g, b);
                    ref var p = ref pixels[i];
                    var mark = marks[i];
                    var front = mark & SpriteBatch.Cover;
                    var sky = LightField.SkyOf(packed);
                    var a = front != 0 ? Sprite(sky) : Ground(sky, footRow < 0 ? LightField.OcclusionOf(packed) : 0);
                    if ((r | g | b) == 0 || front == SpriteBatch.Outline)
                    {
                        var o = 3 * a * 256;
                        p = new Rgba32(dim[o + p.R], dim[o + 256 + p.G], dim[o + 512 + p.B], p.A);
                    }
                    else if (front != 0)
                    {
                        var ambient = _ambients[a];
                        p = ToneCurve.Map(LitSprite(p.R, ambient.R, r), LitSprite(p.G, ambient.G, g), LitSprite(p.B, ambient.B, b), p.A);
                    }
                    else
                    {
                        var ambient = _ambients[a];
                        p = ToneCurve.Map(Lit(p.R, ambient.R, r), Lit(p.G, ambient.G, g), Lit(p.B, ambient.B, b), p.A);
                        var shine = (mark & SpriteBatch.Wet) != 0 ? WetGloss : (mark & SpriteBatch.Matte) != 0 ? 0 : Math.Max(gloss.IsEmpty ? 0 : gloss[i], wet);
                        if (shine > 0)
                        {
                            p = Glint(p, wx, wy, shine, r, g, b);
                        }
                    }

                    var haze = sum[j + 3];
                    if (haze > 0)
                    {
                        // The air round a strong light glows in the hue of the light there.
                        var most = Math.Max(1, Math.Max(r, Math.Max(g, b)));
                        haze = Math.Min(haze, 255) * 256 / most;
                        p = new Rgba32((byte)Math.Min(255, p.R + (r * haze >> 16)), (byte)Math.Min(255, p.G + (g * haze >> 16)), (byte)Math.Min(255, p.B + (b * haze >> 16)), p.A);
                    }
                }
            }
        }
    }

    private static uint FieldAt(int wx, int wy, int x0, int y0, int wide, int high, uint[][] chunks, uint outside)
    {
        var (gx, gy) = ((wx >> ChunkCoord.SizeShift) - x0, (wy >> ChunkCoord.SizeShift) - y0);
        return (uint)gx < (uint)wide && (uint)gy < (uint)high ? chunks[(gy * wide) + gx][ChunkCoord.IndexOf(wx, wy)] : outside;
    }

    /// <summary>
    /// A glossy pixel under light shows the light back in glints: short streaks drifting over a liquid
    /// (gloss of 200 and more), sparse fixed sparkles on a polished or wet floor, brighter the more light
    /// falls there and the glossier it is, in the light's own color.
    /// </summary>
    private Rgba32 Glint(Rgba32 p, int x, int y, int shine, int r, int g, int b)
    {
        var light = Math.Max(r, Math.Max(g, b));
        if (light <= GlintFrom)
        {
            return p;
        }

        int glint;
        if (shine >= 200)
        {
            var drift = (int)(_tick / 5);
            var streak = ShadeNoise.Fine(x + drift, (y * 4) - drift);
            glint = streak > 176 ? (streak - 176) * 3 : 0;
        }
        else
        {
            var grain = ShadeNoise.Grain(x, y);
            glint = grain < 14 ? 200 - (grain * 8) : 0;
        }

        // A faint sheen everywhere it is lit, and the glints over it; a flare's light counts as no more than a strong lamp's.
        (r, g, b) = (Math.Min(r, 400), Math.Min(g, 400), Math.Min(b, 400));
        var amount = (Math.Min(light, 400) - GlintFrom) * shine * (24 + glint) >> 16;
        return new Rgba32((byte)Math.Min(255, p.R + (r * amount >> 7)), (byte)Math.Min(255, p.G + (g * amount >> 7)), (byte)Math.Min(255, p.B + (b * amount >> 7)), p.A);
    }

    private readonly record struct Light(int X, int Y, int Radius, Rgba32 Color, int Strength, bool Shadowed, bool Only, int FromX, int FromY);

    /// <summary>What a light sees of the field's Cells from world Cell (<see cref="X"/>, <see cref="Y"/>), in a square <see cref="Radius"/> Cells out.</summary>
    private readonly record struct Sight(byte[] Seen, int X, int Y, int Radius);
}
