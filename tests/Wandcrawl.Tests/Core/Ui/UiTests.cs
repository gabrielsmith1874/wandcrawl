using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tests.Core.Ui;

public class UiTests
{
    [Theory]
    [InlineData(0L, "0:00")]
    [InlineData(59L, "0:00")]
    [InlineData(60L * 65, "1:05")]
    [InlineData(60L * 60 * 12, "12:00")]
    public void Clock_shows_minutes_and_seconds_of_play(long ticks, string expected)
    {
        Assert.Equal(expected, UiDraw.Clock(ticks));
    }

    [Fact]
    public void Wrap_keeps_every_word_in_order_within_the_width()
    {
        const string Text = "next spell releases the spell after it on a hit";

        var lines = UiDraw.Wrap(Text, 60);

        Assert.True(lines.Count > 1);
        Assert.All(lines, l => Assert.True(TinyFont.Width(l) <= 60, l));
        Assert.Equal(Text, string.Join(' ', lines));
        Assert.Equal(["unbreakable"], UiDraw.Wrap("unbreakable", 4));
        Assert.Empty(UiDraw.Wrap("   ", 40));
    }

}
