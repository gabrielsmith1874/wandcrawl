namespace Wandcrawl.Core.Raster;

/// <summary>
/// A 3x5 pixel font for plain labels and numbers in the world framebuffer, drawn as code.
/// Letters are upper case; lower case maps to them and unknown characters draw as blanks.
/// M, N and W are wider, since three columns cannot tell them from H, U and a lower case n.
/// </summary>
public static class TinyFont
{
    public const int LetterWidth = 3;
    public const int Height = 5;

    /// <summary>Pixels from one letter to the next at scale 1, for all but the wide letters.</summary>
    public const int Advance = LetterWidth + 1;

    // Five rows of three bits each (five or four for the wide letters), top row first.
    private static readonly (char Letter, string Rows)[] Letters =
    [
        ('A', "010101111101101"), ('B', "110101110101110"), ('C', "011100100100011"), ('D', "110101101101110"),
        ('E', "111100110100111"), ('F', "111100110100100"), ('G', "011100101101011"), ('H', "101101111101101"),
        ('I', "111010010010111"), ('J', "001001001101010"), ('K', "101101110101101"), ('L', "100100100100111"),
        ('M', "1000111011101011000110001"), ('N', "10011101101110011001"), ('O', "010101101101010"), ('P', "110101110100100"),
        ('Q', "010101101110011"), ('R', "110101110101101"), ('S', "011100010001110"), ('T', "111010010010010"),
        ('U', "101101101101111"), ('V', "101101101010010"), ('W', "1000110001101011101110001"), ('X', "101101010101101"),
        ('Y', "101101010010010"), ('Z', "111001010100111"), ('0', "111101101101111"), ('1', "010110010010111"),
        ('2', "110001010100111"), ('3', "110001010001110"), ('4', "101101111001001"), ('5', "111100110001110"),
        ('6', "011100111101111"), ('7', "111001010010010"), ('8', "111101111101111"), ('9', "111101111001110"),
        ('-', "000000111000000"), (':', "000010000010000"), ('.', "000000000000010"), ('/', "001001010100100"),
        ('!', "010010010000010"), ('+', "000010111010000"), ('%', "101001010100101"), ('\'', "010010000000000"),
        ('<', "001010100010001"), ('>', "100010001010100"), ('?', "110001010000010"), (',', "000000000010100"),
    ];

    private static readonly (uint Bits, int Width)[] Shapes = BuildShapes();

    /// <summary>Width in pixels of <paramref name="text"/> at <paramref name="scale"/>, without the trailing gap.</summary>
    public static int Width(ReadOnlySpan<char> text, int scale = 1)
    {
        var width = 0;
        foreach (var c in text)
        {
            width += ShapeOf(c).Width + 1;
        }

        return Math.Max(0, width - 1) * scale;
    }

    /// <summary>
    /// Draws <paramref name="text"/> with its top-left corner at (x, y), each font pixel a <paramref name="scale"/>-pixel square.
    /// Below 256, <paramref name="cover"/> fades it out by ordered dither: only that share of its pixels, out of 256, is drawn.
    /// </summary>
    public static void Draw(Framebuffer target, ReadOnlySpan<char> text, int x, int y, Rgba32 color, int scale = 1, int cover = 256)
    {
        foreach (var c in text)
        {
            var (bits, width) = ShapeOf(c);
            for (var row = 0; row < Height; row++)
            {
                for (var column = 0; column < width; column++)
                {
                    if ((bits & (1u << ((row * width) + column))) == 0)
                    {
                        continue;
                    }

                    if (cover >= 256)
                    {
                        target.FillRect(x + (column * scale), y + (row * scale), scale, scale, color);
                        continue;
                    }

                    for (var py = y + (row * scale); py < y + ((row + 1) * scale); py++)
                    {
                        for (var px = x + (column * scale); px < x + ((column + 1) * scale); px++)
                        {
                            if (Bayer.Threshold(px, py) * 256 / Bayer.Thresholds < cover && target.Contains(px, py))
                            {
                                target[px, py] = color;
                            }
                        }
                    }
                }
            }

            x += (width + 1) * scale;
        }
    }

    /// <summary>Draws <paramref name="text"/> centered on column <paramref name="centerX"/>, over a one-pixel shadow, faded by <paramref name="cover"/> as in <see cref="Draw"/>.</summary>
    public static void DrawCentered(Framebuffer target, ReadOnlySpan<char> text, int centerX, int y, Rgba32 color, int scale = 1, int cover = 256)
    {
        var x = centerX - (Width(text, scale) / 2);
        Draw(target, text, x + scale, y + scale, new Rgba32(8, 6, 14), scale, cover);
        Draw(target, text, x, y, color, scale, cover);
    }

    private static (uint Bits, int Width) ShapeOf(char c) => c < Shapes.Length ? Shapes[char.ToUpperInvariant(c)] : (0, LetterWidth);

    private static (uint, int)[] BuildShapes()
    {
        var shapes = new (uint Bits, int Width)[128];
        Array.Fill(shapes, (0u, LetterWidth));
        foreach (var (letter, rows) in Letters)
        {
            var bits = 0u;
            for (var i = 0; i < rows.Length; i++)
            {
                bits |= rows[i] == '1' ? 1u << i : 0;
            }

            shapes[letter] = (bits, rows.Length / Height);
        }

        return shapes;
    }
}
