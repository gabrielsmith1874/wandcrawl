using System.Runtime.InteropServices;

namespace Wandcrawl.Core.Raster;

/// <summary>
/// A CPU pixel buffer, row-major, top-left origin. The world is composited into one of
/// <see cref="WorldWidth"/> x <see cref="WorldHeight"/> (ADR 0003); Art Scripts use any size.
/// </summary>
public sealed class Framebuffer
{
    public const int WorldWidth = 480;
    public const int WorldHeight = 270;

    private readonly Rgba32[] _pixels;

    public Framebuffer(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _pixels = new Rgba32[width * height];
    }

    public int Width { get; }

    public int Height { get; }

    public Span<Rgba32> Pixels => _pixels;

    public static Framebuffer CreateWorld() => new(WorldWidth, WorldHeight);

    public ref Rgba32 this[int x, int y]
    {
        get
        {
            if (!Contains(x, y))
            {
                throw new ArgumentOutOfRangeException(nameof(x), $"({x}, {y}) is outside {Width}x{Height}.");
            }

            return ref _pixels[(y * Width) + x];
        }
    }

    /// <summary>The pixels as memory, for uploads that take arrays (<c>MemoryMarshal.TryGetArray</c>) without a copy.</summary>
    public ReadOnlyMemory<Rgba32> Memory => _pixels;

    public ReadOnlySpan<byte> AsBytes() => MemoryMarshal.AsBytes(_pixels.AsSpan());

    public Span<Rgba32> Row(int y) => _pixels.AsSpan(y * Width, Width);

    public bool Contains(int x, int y) => (uint)x < (uint)Width && (uint)y < (uint)Height;

    public void Clear(Rgba32 color) => _pixels.AsSpan().Fill(color);

    /// <summary>Sets one pixel; coordinates outside the buffer are ignored.</summary>
    public void Plot(int x, int y, Rgba32 color)
    {
        if (Contains(x, y))
        {
            _pixels[(y * Width) + x] = color;
        }
    }

    /// <summary>Fills a rectangle, clipped to the buffer.</summary>
    public void FillRect(int x, int y, int width, int height, Rgba32 color)
    {
        var x0 = Math.Max(x, 0);
        var y0 = Math.Max(y, 0);
        var x1 = Math.Min(x + width, Width);
        var y1 = Math.Min(y + height, Height);
        if (x1 <= x0)
        {
            return;
        }

        for (var row = y0; row < y1; row++)
        {
            _pixels.AsSpan((row * Width) + x0, x1 - x0).Fill(color);
        }
    }

    /// <summary>Returns a nearest-neighbor copy enlarged by an integer factor.</summary>
    public Framebuffer Scaled(int factor)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(factor);
        var result = new Framebuffer(Width * factor, Height * factor);
        for (var y = 0; y < result.Height; y++)
        {
            var source = Row(y / factor);
            var target = result.Row(y);
            for (var x = 0; x < result.Width; x++)
            {
                target[x] = source[x / factor];
            }
        }

        return result;
    }

    public bool PixelsEqual(Framebuffer other) =>
        Width == other.Width && Height == other.Height && _pixels.AsSpan().SequenceEqual(other._pixels);
}
