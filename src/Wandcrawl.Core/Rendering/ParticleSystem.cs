using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>How one kind of particle looks and moves. Typed data, like Materials.</summary>
public sealed record ParticleStyle(Ramp Colors)
{
    /// <summary>Added to vertical velocity every tick, in sub-cells; negative rises.</summary>
    public int Gravity { get; init; }

    /// <summary>Velocity kept per tick, out of 256.</summary>
    public int Drag { get; init; } = 256;

    /// <summary>Adds its color to the frame instead of covering it, as embers and sparks do.</summary>
    public bool Additive { get; init; }

    /// <summary>Radius of the light it casts; 0 for none. The light fades with the particle.</summary>
    public int LightRadius { get; init; }

    public Rgba32 LightColor { get; init; }
}

/// <summary>
/// A fixed-capacity pool of VFX particles in fixed-point sub-cells. It draws no randomness of its
/// own: emitters pass in velocities from their Rng stream, so it is deterministic and part of the
/// State Hash. A full pool drops new particles, and spent ones are removed in a fixed order.
/// </summary>
public sealed class ParticleSystem : IStateHashed
{
    private const int Sub = Position.SubCells;

    private readonly ParticleStyle[] _styles;
    private readonly Particle[] _particles;

    public ParticleSystem(int capacity, IReadOnlyList<ParticleStyle> styles)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        ArgumentOutOfRangeException.ThrowIfZero(styles.Count);
        _particles = new Particle[capacity];
        _styles = [.. styles];
    }

    public int Count { get; private set; }

    /// <summary>
    /// Adds a particle of style <paramref name="style"/> at world Cell (<paramref name="x"/>, <paramref name="y"/>)
    /// moving (<paramref name="vx"/>, <paramref name="vy"/>) sub-cells per tick for <paramref name="life"/> ticks.
    /// False when the pool is full.
    /// </summary>
    public bool Emit(int style, int x, int y, int vx, int vy, int life)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)style, (uint)_styles.Length, nameof(style));
        if (Count == _particles.Length || life <= 0)
        {
            return false;
        }

        _particles[Count++] = new Particle
        {
            X = (x * Sub) + (Sub / 2),
            Y = (y * Sub) + (Sub / 2),
            Vx = vx,
            Vy = vy,
            Age = 0,
            Life = life,
            Style = style,
        };
        return true;
    }

    public void Step()
    {
        var kept = 0;
        for (var i = 0; i < Count; i++)
        {
            var p = _particles[i];
            if (++p.Age >= p.Life)
            {
                continue;
            }

            var style = _styles[p.Style];
            p.X += p.Vx;
            p.Y += p.Vy;
            p.Vx = p.Vx * style.Drag / 256;
            p.Vy = (p.Vy * style.Drag / 256) + style.Gravity;
            _particles[kept++] = p;
        }

        Count = kept;
    }

    /// <summary>
    /// Draws every particle and queues the lights of glowing ones, <paramref name="blend"/>/<see cref="Motion.Full"/>
    /// of the way along its last step, so a frame between two ticks draws it part of the way.
    /// </summary>
    public void Draw(Framebuffer target, Camera camera, LightList lights, int blend = Motion.Full)
    {
        var back = Motion.Full - Math.Clamp(blend, 0, Motion.Full);
        for (var i = 0; i < Count; i++)
        {
            var p = _particles[i];
            var style = _styles[p.Style];
            p.X -= p.Vx * back / Motion.Full;
            p.Y -= p.Vy * back / Motion.Full;
            var x = camera.ScreenX(p.X >> Position.SubCellShift);
            var y = camera.ScreenY(p.Y >> Position.SubCellShift);
            var color = style.Colors.At(p.Age * Ramp.Max / p.Life, x, y);
            if (style.Additive)
            {
                target.Add(x, y, color);
            }
            else
            {
                target.Plot(x, y, color);
            }

            if (style.LightRadius > 0)
            {
                lights.Add(p.X >> Position.SubCellShift, p.Y >> Position.SubCellShift, style.LightRadius, style.LightColor, 256 - (p.Age * 256 / p.Life));
            }
        }
    }

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Count);
        for (var i = 0; i < Count; i++)
        {
            var p = _particles[i];
            hasher.Add(p.X);
            hasher.Add(p.Y);
            hasher.Add(p.Vx);
            hasher.Add(p.Vy);
            hasher.Add(p.Age);
            hasher.Add(p.Life);
            hasher.Add(p.Style);
        }
    }

    private struct Particle
    {
        public int X;
        public int Y;
        public int Vx;
        public int Vy;
        public int Age;
        public int Life;
        public int Style;
    }
}
