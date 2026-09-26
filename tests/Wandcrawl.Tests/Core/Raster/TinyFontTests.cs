using Wandcrawl.Core.Raster;

namespace Wandcrawl.Tests.Core.Raster;

public class TinyFontTests
{
    [Fact]
    public void Text_is_as_wide_as_its_letters_and_draws_only_inside_its_box()
    {
        var frame = new Framebuffer(40, 12);
        frame.Clear(Rgba32.Black);

        TinyFont.Draw(frame, "Ab1", 2, 3, Rgba32.White, 2);

        Assert.Equal(22, TinyFont.Width("Ab1", 2));
        var lit = new List<(int X, int Y)>();
        for (var y = 0; y < frame.Height; y++)
        {
            for (var x = 0; x < frame.Width; x++)
            {
                if (frame[x, y] == Rgba32.White)
                {
                    lit.Add((x, y));
                }
            }
        }

        Assert.NotEmpty(lit);
        Assert.All(lit, p => Assert.InRange(p.X, 2, 2 + 22 - 1));
        Assert.All(lit, p => Assert.InRange(p.Y, 3, 3 + (TinyFont.Height * 2) - 1));
        Assert.Contains((2 + 2, 3), lit);
    }

    [Fact]
    public void Lower_case_draws_as_upper_case_and_unknown_characters_as_blanks()
    {
        var lower = new Framebuffer(20, 6);
        var upper = new Framebuffer(20, 6);
        var unknown = new Framebuffer(20, 6);

        TinyFont.Draw(lower, "rune", 0, 0, Rgba32.White);
        TinyFont.Draw(upper, "RUNE", 0, 0, Rgba32.White);
        TinyFont.Draw(unknown, "~é", 0, 0, Rgba32.White);

        Assert.True(lower.PixelsEqual(upper));
        Assert.True(unknown.PixelsEqual(new Framebuffer(20, 6)));
    }

    [Fact]
    public void Every_letter_and_digit_draws_its_own_pattern()
    {
        const string Characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        var patterns = Characters.Select(c =>
        {
            var frame = new Framebuffer(8, TinyFont.Height);
            TinyFont.Draw(frame, c.ToString(), 0, 0, Rgba32.White);
            return string.Concat(frame.Pixels.ToArray().Select(p => p == Rgba32.White ? '1' : '0'));
        }).ToList();

        Assert.Equal(Characters.Length, patterns.Distinct().Count());
    }

    [Fact]
    public void Wide_letters_widen_the_text_and_keep_their_gap()
    {
        Assert.True(TinyFont.Width("M") > TinyFont.Width("H"));
        Assert.True(TinyFont.Width("N") > TinyFont.Width("U"));
        Assert.True(TinyFont.Width("W") > TinyFont.Width("V"));
        Assert.Equal(TinyFont.Width("M") + TinyFont.Width("I") + 1, TinyFont.Width("MI"));

        // The letter after a wide one starts one blank column after it.
        var frame = new Framebuffer(20, TinyFont.Height);
        TinyFont.Draw(frame, "MI", 0, 0, Rgba32.White);
        Assert.All(Enumerable.Range(0, TinyFont.Height), y => Assert.Equal(default, frame[TinyFont.Width("M"), y]));
        Assert.Equal(Rgba32.White, frame[TinyFont.Width("M") + 1, 0]);
    }
}
