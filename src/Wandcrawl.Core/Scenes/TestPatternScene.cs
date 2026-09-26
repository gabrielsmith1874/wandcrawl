using System.Globalization;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// Placeholder scene for the render tool and test harnesses: seeded markers bouncing over a
/// grid. Integer fixed-point math only, so results are identical on every machine.
/// </summary>
public sealed class TestPatternScene : IScene
{
    public const string Name = "test-pattern";

    private const int MarkerCount = 48;
    private const int MarkerSize = 3;
    private const int SubCell = 256;
    private const int MaxSpeed = 2 * SubCell;
    private const int RetargetInterval = 30;

    private static readonly Rgba32[] Palette =
    [
        new(236, 182, 92),
        new(120, 196, 172),
        new(212, 96, 88),
        new(150, 132, 220),
        new(232, 226, 208),
        new(96, 150, 210),
    ];

    private readonly Rng _rng;
    private readonly Marker[] _markers = new Marker[MarkerCount];

    public TestPatternScene(ulong seed)
    {
        _rng = Rng.Stream(seed, "test-pattern.markers");
        for (var i = 0; i < _markers.Length; i++)
        {
            _markers[i] = new Marker
            {
                X = _rng.NextInt(MaxX),
                Y = _rng.NextInt(MaxY),
                Vx = RandomSpeed(),
                Vy = RandomSpeed(),
                Color = _rng.NextInt(Palette.Length),
            };
        }
    }

    private static int MaxX => (Framebuffer.WorldWidth - MarkerSize) * SubCell;

    private static int MaxY => (Framebuffer.WorldHeight - MarkerSize) * SubCell;

    public void Step(long tick, in TickInput input)
    {
        if (tick % RetargetInterval == 0)
        {
            ref var chosen = ref _markers[_rng.NextInt(_markers.Length)];
            chosen.Vx = RandomSpeed();
            chosen.Vy = RandomSpeed();
        }

        foreach (ref var m in _markers.AsSpan())
        {
            (m.X, m.Vx) = Bounce(m.X + m.Vx, m.Vx, MaxX);
            (m.Y, m.Vy) = Bounce(m.Y + m.Vy, m.Vy, MaxY);
        }
    }

    public void Render(Framebuffer target)
    {
        for (var y = 0; y < target.Height; y++)
        {
            var t = y * 255 / (target.Height - 1);
            target.Row(y).Fill(new Rgba32(Lerp(26, 8, t), Lerp(20, 6, t), Lerp(42, 14, t)));
        }

        var grid = new Rgba32(44, 36, 66);
        for (var x = 0; x < target.Width; x += 30)
        {
            target.FillRect(x, 0, 1, target.Height, grid);
        }

        for (var y = 0; y < target.Height; y += 30)
        {
            target.FillRect(0, y, target.Width, 1, grid);
        }

        var border = new Rgba32(110, 88, 150);
        target.FillRect(0, 0, target.Width, 1, border);
        target.FillRect(0, target.Height - 1, target.Width, 1, border);
        target.FillRect(0, 0, 1, target.Height, border);
        target.FillRect(target.Width - 1, 0, 1, target.Height, border);

        foreach (var m in _markers)
        {
            target.FillRect(m.X / SubCell, m.Y / SubCell, MarkerSize, MarkerSize, Palette[m.Color]);
        }
    }

    public void HashState(StateHasher hasher)
    {
        _rng.AddTo(hasher);
        foreach (var m in _markers)
        {
            hasher.Add(m.X);
            hasher.Add(m.Y);
            hasher.Add(m.Vx);
            hasher.Add(m.Vy);
            hasher.Add(m.Color);
        }
    }

    public void DumpState(TextWriter writer)
    {
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"markers: {_markers.Length}"));
        for (var i = 0; i < _markers.Length; i++)
        {
            var m = _markers[i];
            writer.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"marker {i}: x={m.X} y={m.Y} vx={m.Vx} vy={m.Vy} color={m.Color}"));
        }
    }

    private static (int Position, int Velocity) Bounce(int position, int velocity, int max) =>
        position < 0 ? (-position, -velocity)
        : position > max ? ((2 * max) - position, -velocity)
        : (position, velocity);

    private static byte Lerp(int from, int to, int t) => (byte)(from + ((to - from) * t / 255));

    private int RandomSpeed()
    {
        var speed = _rng.NextInt(SubCell / 4, MaxSpeed);
        return _rng.NextBool() ? speed : -speed;
    }

    private struct Marker
    {
        public int X;
        public int Y;
        public int Vx;
        public int Vy;
        public int Color;
    }
}
