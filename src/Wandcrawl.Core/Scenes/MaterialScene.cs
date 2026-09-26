using System.Globalization;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// Material showcase, built from <see cref="MaterialCatalog"/> so new rows appear on their own.
/// The top row holds one pen per Material; the bottom row one bench per Reaction rule, with the
/// other Material in its lower part and the active one fed in from above. Pens are sunk into a
/// stone ground behind raised rims, and each is kept stocked, so every Material and Reaction is
/// on screen at any tick. Reactions throw off particles, fire and sparks light the scene, and a
/// strip between the rows shows every Sprite. Tick Input pans the view.
/// </summary>
public sealed class MaterialScene : IScene, IDisposable
{
    public const string Name = "materials";

    private const int BaseHeight = 80;
    private const int RimHeight = 112;
    private const int PenHeight = 64;
    private const int BasinHeight = 44;
    private const int Rim = 2;
    private const int PatchMargin = 6;
    private const int RefillInterval = 120;
    private const int GasRefillInterval = 30;
    private const int Left = -Framebuffer.WorldWidth / 2;
    private const int SwatchTop = -126;
    private const int SwatchHeight = 64;
    private const int StripY = -46;
    private const int BenchTop = -34;
    private const int BenchHeight = 162;
    private const int Ember = 0;
    private const int Puff = 1;
    private const int Glint = 2;
    private const int Drip = 3;

    // The Sprites shown in the strip, lit like the Cells around them.
    private static readonly string[] Showcase =
    [
        SpriteNames.Wizard(WizardFacing.Down, false, 0), .. SpriteNames.Enemies.Select(e => SpriteNames.Enemy(e, 0)), SpriteNames.Statue, SpriteNames.BrazierLit(0),
    ];

    private static readonly Pen[] Pens = BuildPens();

    private static readonly ParticleStyle[] Styles =
    [
        new(Ramp.Of(0xfff0a0, 0xffb040, 0xe0502a, 0x8a2a2a)) { Gravity = -4, Drag = 236, Additive = true, LightRadius = 5, LightColor = new(120, 60, 20) },
        new(Ramp.Of(0xf4f6fc, 0xdadeea, 0xb4b8cc, 0x8a90a8)) { Gravity = -3, Drag = 226 },
        new(Ramp.Of(0xffffff, 0x8adcf0, 0x2a86a8)) { Drag = 210, Additive = true, LightRadius = 4, LightColor = new(40, 110, 140) },
        new(Ramp.Of(0xc8f8ff, 0x7fd0e0, 0x2e7188)) { Gravity = 10, Drag = 240 },
    ];

    private readonly MaterialLayer _layer;
    private readonly Rng _events;
    private readonly Rng _sparks;
    private readonly ParticleSystem _particles = new(1024, Styles);
    private readonly WorldRenderer _renderer;
    private readonly int[] _showcase;
    private int _x;
    private int _y;

    public MaterialScene(ulong seed, SpriteAtlas? atlas = null)
    {
        // A chart of Materials: rain would only hide them.
        _renderer = new WorldRenderer(atlas ?? PlaceholderAtlas.Create()) { Weather = Weather.Clear };
        _showcase = [.. Showcase.Select(_renderer.Atlas.IndexOf)];
        _layer = new MaterialLayer(seed, source: new PenChunks());
        _events = Rng.Stream(seed, "materials.events");
        _sparks = Rng.Stream(seed, "materials.particles");
        foreach (var pen in Pens)
        {
            Refill(pen);
        }
    }

    public void Step(long tick, in TickInput input)
    {
        _x += input.MoveX / 64;
        _y += input.MoveY / 64;
        _layer.SetFocus(_x, _y);
        foreach (var pen in Pens)
        {
            if (pen.Active != MaterialId.None && tick % pen.Period == 0)
            {
                Feed(pen);
            }

            var gas = MaterialCatalog.Get(pen.Fill).Phase == MaterialPhase.Gas;
            if (tick % (gas ? GasRefillInterval : RefillInterval) == 0)
            {
                Refill(pen);
            }
        }

        _layer.Step();
        _particles.Step();
        foreach (var reaction in _layer.Reactions)
        {
            ThrowOff(reaction);
        }
    }

    public void Render(Framebuffer target)
    {
        var atlas = _renderer.Atlas;
        var spacing = Framebuffer.WorldWidth / (_showcase.Length + 1);
        for (var i = 0; i < _showcase.Length; i++)
        {
            var x = Left + (spacing * (i + 1));
            _renderer.Sprites.Add(_showcase[i], x, StripY);
            _renderer.Lights.Add(x, StripY - (atlas[_showcase[i]].Height / 2), 14, new Rgba32(70, 56, 40), 160);
        }

        _renderer.Render(target, Camera.CenteredOn(_x, _y, target.Width, target.Height), _layer, _particles);
    }

    public void HashState(StateHasher hasher)
    {
        hasher.Add(_x);
        hasher.Add(_y);
        _events.AddTo(hasher);
        _sparks.AddTo(hasher);
        _particles.AddTo(hasher);
        _layer.HashState(hasher);
    }

    public void DumpState(TextWriter writer)
    {
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"focus: x={_x} y={_y}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"particles: {_particles.Count}"));
        _layer.DumpState(writer);
        foreach (var reaction in _layer.Reactions)
        {
            writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"reaction {reaction.Active}+{reaction.Other} at ({reaction.X}, {reaction.Y})"));
        }
    }

    public void Dispose() => _layer.Dispose();

    private static Pen[] BuildPens()
    {
        var pens = new List<Pen>();
        var materials = MaterialCatalog.All;
        var swatch = Framebuffer.WorldWidth / materials.Count;
        for (var i = 0; i < materials.Count; i++)
        {
            var m = materials[i];
            // A raised Material stands on sand, not sunk into the stone around the pens; gases drift over
            // pale sand, where they read, and fire and sparks burn on ash. Sparks live 4 ticks, so one is fed every tick.
            var (ground, fill, active, basin, patch) = m.Phase switch
            {
                MaterialPhase.Solid when m.Raised => (MaterialId.Sand, MaterialId.None, MaterialId.None, false, m.Id),
                MaterialPhase.Solid when m.CanBeGround => (m.Id, MaterialId.None, MaterialId.None, false, MaterialId.None),
                MaterialPhase.Solid => (MaterialId.Stone, m.Id, MaterialId.None, false, MaterialId.None),
                MaterialPhase.Liquid => (MaterialId.Sand, m.Id, MaterialId.None, true, MaterialId.None),
                MaterialPhase.Gas => (MaterialId.Sand, MaterialId.None, m.Id, false, MaterialId.None),
                _ => (MaterialId.Ash, MaterialId.None, m.Id, false, MaterialId.None),
            };
            var period = m.Lifetime is > 0 and < 8 ? 1 : 3;
            pens.Add(new Pen(Left + (i * swatch) + 1, SwatchTop, swatch - 2, SwatchHeight, ground, fill, 0, active, basin, period) { Patch = patch });
        }

        var rules = MaterialCatalog.Reactions;
        var bench = Framebuffer.WorldWidth / rules.Count;
        for (var i = 0; i < rules.Count; i++)
        {
            var other = MaterialCatalog.Get(rules[i].Other);
            var ground = other.CanBeGround ? other.Id : MaterialId.Stone;
            var basin = other.Phase is MaterialPhase.Liquid || (other.Phase is MaterialPhase.Solid && !other.CanBeGround);
            var period = rules[i].Active == MaterialId.Spark ? 15 : 20;
            pens.Add(new Pen(Left + (i * bench) + 1, BenchTop, bench - 2, BenchHeight, ground, other.Id, 45, rules[i].Active, basin, period));
        }

        return [.. pens];
    }

    private static Pen? PenAt(int x, int y)
    {
        foreach (var pen in Pens)
        {
            if (x >= pen.Left && x < pen.Left + pen.Width && y >= pen.Top && y < pen.Top + pen.Height)
            {
                return pen;
            }
        }

        return null;
    }

    /// <summary>Tops the fill zone back up: bare Cells get the fill Material again, which also regrows burnt Ground.</summary>
    private void Refill(Pen pen)
    {
        if (pen.Fill == MaterialId.None)
        {
            return;
        }

        for (var y = pen.FillTop; y < pen.InnerBottom; y++)
        {
            for (var x = pen.InnerLeft; x < pen.InnerRight; x++)
            {
                if (_layer.TryGetCell(x, y, out var cell) && cell.IsBare && cell.Material != pen.Fill)
                {
                    _layer.Place(x, y, pen.Fill);
                }
            }
        }
    }

    /// <summary>Drops the active Material into the upper zone: a spark bolt, or a small blot of fire or gas.</summary>
    private void Feed(Pen pen)
    {
        var x = _events.NextInt(pen.InnerLeft + 2, pen.InnerRight - 2);
        // Benches feed just above the fill so the Reaction starts; swatches anywhere inside.
        var y = pen.FillFrom == 0 ? _events.NextInt(pen.InnerTop + 2, pen.InnerBottom - 2) : _events.NextInt(pen.FillTop - 4, pen.FillTop);
        if (pen.Active == MaterialId.Spark)
        {
            // A short zigzag bolt striking down toward the fill.
            for (var i = 0; i < 8; i++)
            {
                _layer.Place(x, y + i, pen.Active);
                x = Math.Clamp(x + _events.NextInt(-1, 2), pen.InnerLeft, pen.InnerRight - 1);
            }

            return;
        }

        for (var dy = -2; dy <= 2; dy++)
        {
            for (var dx = -2; dx <= 2; dx++)
            {
                if (Primitives.InDisc(dx, dy, 2) && _layer.TryGetCell(x + dx, y + dy, out var cell) && cell.IsBare)
                {
                    _layer.Place(x + dx, y + dy, pen.Active);
                }
            }
        }

        if (pen.Active == MaterialId.Fire)
        {
            Emit(Ember, x, y - 2, 96);
        }
    }

    private void ThrowOff(Reaction reaction)
    {
        var style = MaterialCatalog.RuleFor(reaction.Active, reaction.Other)?.OtherInto switch
        {
            MaterialId.Steam => Puff,
            MaterialId.Fire => Ember,
            MaterialId.Glass => Glint,
            MaterialId.Water => Drip,
            _ => -1,
        };
        if (style >= 0 && _sparks.NextInt(3) == 0)
        {
            Emit(style, reaction.X, reaction.Y, 64);
        }
    }

    private void Emit(int style, int x, int y, int speed)
    {
        var vx = _sparks.NextInt(-speed, speed + 1);
        var vy = _sparks.NextInt(-speed * 2, 1);
        _particles.Emit(style, x, y, vx, vy, _sparks.NextInt(30, 80));
    }

    /// <summary>
    /// One pen: raised rim, sunken ground of <paramref name="Ground"/>, a fill zone from
    /// <paramref name="FillFrom"/> percent of the inside down (a lower basin when
    /// <paramref name="Basin"/>), and <paramref name="Active"/> fed in above it every <paramref name="Period"/> ticks.
    /// </summary>
    private sealed record Pen(int Left, int Top, int Width, int Height, MaterialId Ground, MaterialId Fill, int FillFrom, MaterialId Active, bool Basin, int Period)
    {
        /// <summary>A Material laid over the middle of the ground, leaving a margin of ground around it.</summary>
        public MaterialId Patch { get; init; }

        public int InnerLeft => Left + Rim;

        public int InnerRight => Left + Width - Rim;

        public int InnerTop => Top + Rim;

        public int InnerBottom => Top + Height - Rim;

        public int FillTop => InnerTop + ((InnerBottom - InnerTop) * FillFrom / 100);
    }

    /// <summary>The fixed pen layout as a chunk source: a pure function of position, as Persistence Tiers require.</summary>
    private sealed class PenChunks : IChunkSource
    {
        public void Generate(ulong seed, ChunkCoord coord, Span<Cell> cells)
        {
            for (var ly = 0; ly < ChunkCoord.Size; ly++)
            {
                var y = coord.OriginY + ly;
                for (var lx = 0; lx < ChunkCoord.Size; lx++)
                {
                    cells[(ly << ChunkCoord.SizeShift) | lx] = CellAt(seed, coord.OriginX + lx, y);
                }
            }
        }

        private static Cell CellAt(ulong seed, int x, int y)
        {
            if (PenAt(x, y) is not { } pen)
            {
                return Cell.Bare(MaterialId.Stone, (byte)(BaseHeight + (Noise.Value(seed, x, y, 3) >> 6)));
            }

            if (x < pen.InnerLeft || x >= pen.InnerRight || y < pen.InnerTop || y >= pen.InnerBottom)
            {
                return Cell.Bare(MaterialId.Stone, RimHeight);
            }

            var sunk = pen.Basin && y >= pen.FillTop;
            var patch = pen.Patch != MaterialId.None && x >= pen.InnerLeft + PatchMargin && x < pen.InnerRight - PatchMargin
                && y >= pen.InnerTop + (2 * PatchMargin) && y < pen.InnerBottom - PatchMargin;
            return Cell.Bare(patch ? pen.Patch : pen.Ground, (byte)(sunk ? BasinHeight : PenHeight));
        }
    }
}
