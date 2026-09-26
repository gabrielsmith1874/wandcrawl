using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Ui;
using Wandcrawl.Core.Wands;
using Wandcrawl.Tests.Core.Wands;

namespace Wandcrawl.Tests.Core.Ui;

public class WandHudTests
{
    private static readonly Rgba32 ManaBlue = Rgba32.FromRgb(0x3e8ee0);
    private static readonly Rgba32 ManaShort = Rgba32.FromRgb(0x6a4a9a);

    [Fact]
    public void The_mana_bar_dulls_to_violet_while_the_next_spell_costs_more_than_the_wand_holds()
    {
        var stats = ExampleSpells.Stats with { Mana = 40 };

        var (blue, dull) = Bar(ExampleSpells.Wand(stats, "spark-bolt"));
        Assert.True(blue > 20 && dull == 0, $"{blue} blue, {dull} dull while Mana suffices");

        (blue, dull) = Bar(ExampleSpells.Wand(stats, "dear-bolt"));
        Assert.True(dull > 20 && blue == 0, $"{blue} blue, {dull} dull while Mana falls short");
    }

    private static (int Blue, int Dull) Bar(Wand wand)
    {
        var frame = Framebuffer.CreateWorld();
        new WandHud(new UiArt(PlaceholderAtlas.Create()), ExampleSpells.Loaded.Spells).Draw(frame, wand);
        var (blue, dull) = (0, 0);
        foreach (var pixel in frame.Pixels)
        {
            blue += pixel == ManaBlue ? 1 : 0;
            dull += pixel == ManaShort ? 1 : 0;
        }

        return (blue, dull);
    }
}
