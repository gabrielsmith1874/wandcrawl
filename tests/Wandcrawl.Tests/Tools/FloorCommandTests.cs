using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class FloorCommandTests
{
    [Fact]
    public void Parse_reads_the_deck_keys_in_order_and_the_place_to_edit()
    {
        var command = FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--room", "0", "--deck", "spark-bolt, double-spell,spark-bolt", "--edit", "2"]);

        Assert.Equal(["spark-bolt", "double-spell", "spark-bolt"], command.Deck);
        Assert.Equal(2, command.Edit);
    }

    [Fact]
    public void Parse_leaves_the_starting_deck_and_no_edit_by_default()
    {
        var command = FloorCommand.Parse(["--seed", "1", "--out", "x.png"]);

        Assert.Null(command.Deck);
        Assert.Equal(-1, command.Edit);
    }

    [Fact]
    public void An_unknown_spell_in_the_deck_is_a_usage_error()
    {
        var command = FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--room", "0", "--deck", "spark-bolt,no-such-spell"]);

        var error = Assert.Throws<UsageException>(() => command.Run(TextWriter.Null));
        Assert.Contains("no-such-spell", error.Message, StringComparison.Ordinal);
    }
}
