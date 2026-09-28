using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Ui;

/// <summary>The interface palette, shadowed text and the plain shapes drawn between the interface's Sprites (<see cref="UiArt"/>).</summary>
public static class UiDraw
{
    public static readonly Rgba32 Ink = Rgba32.FromRgb(0xf4eee0);
    public static readonly Rgba32 Faint = Rgba32.FromRgb(0x9a90a8);
    public static readonly Rgba32 Gold = Rgba32.FromRgb(0xf0d68c);
    public static readonly Rgba32 Danger = Rgba32.FromRgb(0xe05060);
    public static readonly Rgba32 Shadow = new(8, 6, 14);
    public static readonly Rgba32 Fill = new(22, 16, 32);
    public static readonly Rgba32 Edge = new(70, 56, 86);
    public static readonly Rgba32 Health = new(200, 60, 70);

    /// <summary>Text with its top-left corner at (x, y), over a one-pixel shadow.</summary>
    public static void Text(Framebuffer target, ReadOnlySpan<char> text, int x, int y, Rgba32 color, int scale = 1)
    {
        TinyFont.Draw(target, text, x + scale, y + scale, Shadow, scale);
        TinyFont.Draw(target, text, x, y, color, scale);
    }

    /// <summary>Text ending at column <paramref name="right"/>, over a one-pixel shadow.</summary>
    public static void TextRight(Framebuffer target, ReadOnlySpan<char> text, int right, int y, Rgba32 color, int scale = 1) =>
        Text(target, text, right - TinyFont.Width(text, scale), y, color, scale);

    /// <summary>Splits <paramref name="text"/> at spaces into lines no wider than <paramref name="width"/> pixels at scale 1. A word wider than that gets a line of its own.</summary>
    public static List<string> Wrap(string text, int width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var joined = line.Length == 0 ? word : line + " " + word;
            if (line.Length > 0 && TinyFont.Width(joined) > width)
            {
                lines.Add(line);
                joined = word;
            }

            line = joined;
        }

        if (line.Length > 0)
        {
            lines.Add(line);
        }

        return lines;
    }

    /// <summary>A one-pixel rectangle outline.</summary>
    public static void Frame(Framebuffer target, int x, int y, int width, int height, Rgba32 color)
    {
        target.FillRect(x, y, width, 1, color);
        target.FillRect(x, y + height - 1, width, 1, color);
        target.FillRect(x, y, 1, height, color);
        target.FillRect(x + width - 1, y, 1, height, color);
    }

    /// <summary>Why a screen did not open, large across the upper view, fading out over its last ticks.</summary>
    public static void Refusal(Framebuffer target, string text, int ticksLeft)
    {
        const int FadeTicks = 20;
        var cover = Math.Min(256, ticksLeft * 256 / FadeTicks);
        var x = (target.Width - TinyFont.Width(text, 2)) / 2;
        TinyFont.Draw(target, text, x + 2, 62, Shadow, 2, cover);
        TinyFont.Draw(target, text, x, 60, Danger, 2, cover);
    }

    /// <summary>Darkens every pixel by <paramref name="shift"/> bits.</summary>
    public static void Dim(Framebuffer target, int shift)
    {
        foreach (ref var pixel in target.Pixels)
        {
            pixel = new Rgba32((byte)(pixel.R >> shift), (byte)(pixel.G >> shift), (byte)(pixel.B >> shift));
        }
    }

    /// <summary>Turns <paramref name="dark"/>/256 of the pixels black in an ordered dither, all of them at 256.</summary>
    public static void Fade(Framebuffer target, int dark)
    {
        var level = dark * Bayer.Thresholds / 256;
        for (var y = 0; level > 0 && y < target.Height; y++)
        {
            var row = target.Row(y);
            for (var x = 0; x < target.Width; x++)
            {
                if (Bayer.Threshold(x, y) < level)
                {
                    row[x] = Shadow;
                }
            }
        }
    }

    /// <summary>A run time in ticks as minutes and seconds, such as 4:05.</summary>
    public static string Clock(long ticks)
    {
        Span<char> text = stackalloc char[24];
        return new string(Clock(ticks, text));
    }

    /// <summary><see cref="Clock(long)"/> written into <paramref name="into"/>, without allocating, for text drawn every frame.</summary>
    public static ReadOnlySpan<char> Clock(long ticks, Span<char> into)
    {
        var seconds = ticks / Simulation.SimulationHost.TicksPerSecond;
        into.TryWrite(System.Globalization.CultureInfo.InvariantCulture, $"{seconds / 60}:{seconds % 60:00}", out var written);
        return into[..written];
    }

    /// <summary>Formats <paramref name="text"/> into <paramref name="into"/> without allocating, for text drawn every frame.</summary>
    public static ReadOnlySpan<char> Format(Span<char> into, [System.Runtime.CompilerServices.InterpolatedStringHandlerArgument(nameof(into))] ref MemoryExtensions.TryWriteInterpolatedStringHandler text)
    {
        into.TryWrite(ref text, out var written);
        return into[..written];
    }
}
