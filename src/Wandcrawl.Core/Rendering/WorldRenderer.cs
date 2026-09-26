using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Composites one world frame on the CPU (ADR 0003), in order: Cells, Sprites, particles, motes,
/// the lighting pass (the Light Field baked for the Chunks in view, and the frame's lights pooling
/// against an <see cref="AmbientLight"/>), rain, then the vignette. Scenes queue Sprites
/// and lights each frame, then call <see cref="Render"/>, which draws and clears the queues. Holds only per-frame scratch, never
/// simulation state, so rendering cannot change the State Hash. The frame is drawn in passes, on the
/// Material Layer's chunk workers when it has more than one (idle between ticks): the Cells read and
/// their cliffs found in strips of columns (from <see cref="Begin"/>, while the scene queues), the
/// Cells shaded unless those kept for an earlier frame still serve, then in bands of
/// <see cref="BandRows"/> rows the Cells and Sprites, then lighting, rain and vignette. Strips and
/// bands write disjoint pixels, so the frame is the same for any worker count. A frame rendered with keep can be
/// shown again by <see cref="Redraw"/> while the world holds still: its lit frame is copied and only
/// the rain, which falls on, and the vignette are drawn over it.
/// </summary>
public sealed class WorldRenderer
{
    // Sprites and lights crowd around the Wizard, so thin bands, taken in turn, spread them over the workers.
    private const int BandRows = CellRenderer.BandRows;

    private readonly CellRenderer _cells = new();
    private readonly Vignette _vignette = new(Rgba32.FromRgb(0x000008));
    private readonly List<(int X, int Y, int Age)> _drops = [];
    private readonly Action<int> _findCliffs;
    private readonly Action<int> _shadeBand;
    private readonly Action<int> _drawGround;
    private readonly Action<int> _drawLight;
    private readonly Action<int> _redrawBand;

    // The frame being rendered, read by the band actions.
    private Framebuffer _target = Framebuffer.CreateWorld();
    private Camera _camera;
    private MaterialLayer? _layer;
    private FixedOrderScheduler? _workers;
    private bool _begun;
    private bool _shaded;
    private byte[] _drawn = [];

    // The frame row of the foot of the Sprite over each pixel, -1 where none is, so the Light Field lights it from there; and the gloss of the Cell under each pixel.
    private short[] _foot = [];
    private byte[] _gloss = [];

    // The lit frame before rain of the last Render that kept it, for Redraw.
    private Framebuffer? _kept;
    private bool _keeping;

    public WorldRenderer(SpriteAtlas atlas)
    {
        Atlas = atlas;
        _findCliffs = _cells.FindCliffs;
        _shadeBand = _cells.ShadeBand;
        _drawGround = DrawGround;
        _drawLight = DrawLight;
        _redrawBand = RedrawBand;
    }

    public SpriteAtlas Atlas { get; }

    /// <summary>The ambient light of the frame, before any light; a Run's dusk unless a scene says otherwise.</summary>
    public AmbientLight AmbientLight { get; set; } = AmbientLight.Dusk;

    /// <summary>Rain and motes over the world, timed by the Material Layer's tick unless a render says otherwise.</summary>
    public Weather Weather { get; set; } = Weather.Drizzle;

    public SpriteBatch Sprites { get; } = new();

    public LightList Lights { get; } = new();

    /// <summary>What the last render marked for each frame pixel a Sprite covers, as <see cref="SpriteBatch.Draw"/> marks them.</summary>
    internal ReadOnlySpan<byte> Drawn => _drawn;

    /// <summary>
    /// Starts reading the Cells of the frame <see cref="Render"/> will draw with the same arguments, on
    /// the layer's workers, while the caller queues Sprites and lights. Optional: Render begins
    /// itself when this was not called for its frame.
    /// </summary>
    public void Begin(Framebuffer target, Camera camera, MaterialLayer? layer)
    {
        (_target, _camera, _layer, _begun) = (target, camera, layer, true);
        _workers = layer?.Scheduler is { Workers: > 1 } scheduler ? scheduler : null;
        _shaded = layer is not null && _cells.Begin(layer, target, camera);
        if (layer is not null && !_shaded)
        {
            if (_workers is null)
            {
                InBands(null, _findCliffs, _cells.Strips);
            }
            else
            {
                _workers.Start(_cells.Strips, _findCliffs);
            }
        }
    }

    /// <summary>
    /// Draws the frame. <paramref name="weatherTime"/> times the rain in 1/<see cref="Motion.Full"/>
    /// ticks (default: the layer's tick); <paramref name="keep"/> keeps the lit frame for <see cref="Redraw"/>;
    /// <paramref name="particleBlend"/> draws the particles part of the way along their last step.
    /// </summary>
    public void Render(Framebuffer target, Camera camera, MaterialLayer? layer = null, ParticleSystem? particles = null, long? weatherTime = null, bool keep = false, int particleBlend = Motion.Full)
    {
        if (!_begun || _target != target || _camera != camera || _layer != layer)
        {
            Begin(target, camera, layer);
        }

        var workers = _workers;
        (_keeping, _begun) = (keep, false);
        if (keep && (_kept?.Width != target.Width || _kept.Height != target.Height))
        {
            _kept = new Framebuffer(target.Width, target.Height);
        }

        if (_drawn.Length != target.Pixels.Length)
        {
            _drawn = new byte[target.Pixels.Length];
            _foot = new short[target.Pixels.Length];
            _gloss = new byte[target.Pixels.Length];
        }

        var bands = (target.Height + BandRows - 1) / BandRows;
        Sprites.Prepare(Atlas, camera, BandRows, target.Height);
        if (layer is not null && !_shaded)
        {
            InBands(workers, _shadeBand, _cells.ShadeBands);
        }

        InBands(workers, _drawGround, bands);
        if (layer is not null)
        {
            _cells.End(camera, Lights);
        }

        particles?.Draw(target, camera, Lights, particleBlend);
        var tick = layer?.Tick ?? 0;
        Weather.DrawMotes(target, camera, tick, Lights);
        if (Lights.Detail != LightingDetail.Off)
        {
            Lights.Field.Update(layer, camera, target.Width, target.Height, workers);
        }

        Lights.Wetness = Weather.Wetness;
        Lights.Prepare(target, camera, AmbientLight, BandRows, tick, workers);
        Weather.PrepareRain(target, camera, weatherTime ?? (tick * Motion.Full), _drops);
        _vignette.Prepare(target);
        InBands(workers, _drawLight, bands);
        Sprites.Clear();
        Lights.Clear();
        _layer = null;
        if (!keep)
        {
            _kept = null;
        }
    }

    /// <summary>
    /// Shows the frame the last <see cref="Render"/> kept again in <paramref name="target"/>, with the
    /// rain at <paramref name="weatherTime"/>. False, drawing nothing, when no frame of its size was kept.
    /// </summary>
    public bool Redraw(Framebuffer target, long weatherTime)
    {
        if (_kept is null || _kept.Width != target.Width || _kept.Height != target.Height)
        {
            return false;
        }

        _target = target;
        Weather.PrepareRain(target, _camera, weatherTime, _drops);
        InBands(_workers, _redrawBand, (target.Height + BandRows - 1) / BandRows);
        return true;
    }

    private static void InBands(FixedOrderScheduler? workers, Action<int> draw, int bands)
    {
        if (workers is null)
        {
            for (var band = 0; band < bands; band++)
            {
                draw(band);
            }
        }
        else
        {
            workers.Run(bands, draw);
        }
    }

    private (int Top, int Bottom) Rows(int band) => (band * BandRows, Math.Min((band + 1) * BandRows, _target.Height));

    /// <summary>The first pass of a band: its Cells, or the outside where there is no layer, then the Sprites over them.</summary>
    private void DrawGround(int band)
    {
        var (top, bottom) = Rows(band);
        var rows = _gloss.AsSpan(top * _target.Width, (bottom - top) * _target.Width);
        if (_layer is null)
        {
            Rows(_target, top, bottom).Fill(CellRenderer.Outside);
            rows.Clear();
        }
        else
        {
            _cells.DrawBand(_target, band, _gloss);
        }

        _drawn.AsSpan(top * _target.Width, (bottom - top) * _target.Width).Clear();
        _foot.AsSpan(top * _target.Width, (bottom - top) * _target.Width).Fill(-1);
        Sprites.DrawBand(_target, Atlas, _camera, _drawn, band, top, bottom, _foot);
    }

    /// <summary>The second pass of a band: lighting, then rain and the vignette over it.</summary>
    private void DrawLight(int band)
    {
        var (top, bottom) = Rows(band);
        Lights.ApplyBand(_target, _drawn, band, top, bottom, _foot, _gloss);
        if (_keeping)
        {
            Rows(_target, top, bottom).CopyTo(Rows(_kept!, top, bottom));
        }

        Weather.DrawRainRows(_target, _drops, top, bottom, Lights);
        _vignette.ApplyRows(_target, top, bottom);
    }

    private void RedrawBand(int band)
    {
        var (top, bottom) = Rows(band);
        Rows(_kept!, top, bottom).CopyTo(Rows(_target, top, bottom));
        Weather.DrawRainRows(_target, _drops, top, bottom, Lights);
        _vignette.ApplyRows(_target, top, bottom);
    }

    private static Span<Rgba32> Rows(Framebuffer frame, int top, int bottom) => frame.Pixels[(top * frame.Width)..(bottom * frame.Width)];
}
