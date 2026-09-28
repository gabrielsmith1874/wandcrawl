using Wandcrawl.Core.Floors;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class FloorCommandTests
{
    [Fact]
    public void Parse_reads_the_deck_keys_in_order_and_the_place_to_edit()
    {
        var command = FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--room", "0", "--deck", "spark-bolt, projectile-plus,spark-bolt", "--edit", "2"]);

        Assert.Equal(["spark-bolt", "projectile-plus", "spark-bolt"], command.Deck);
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

    [Fact]
    public void A_walk_with_a_log_writes_the_input_log_of_the_whole_run_for_replay()
    {
        var start = new FloorChunks(1, Content.Base).Plan(1).Start;
        var (png, log) = (Path.Combine(Path.GetTempPath(), $"wandcrawl-floor-log-{Environment.ProcessId}.png"), Path.Combine(Path.GetTempPath(), $"wandcrawl-floor-log-{Environment.ProcessId}.log"));
        try
        {
            FloorCommand.Parse(["--seed", "1", "--out", png, "--room", $"{start}", "--log", log]).Run(TextWriter.Null);
            var written = InputLog.Parse(File.ReadAllText(log));

            Assert.Equal((FloorScene.Name, 1UL), (written.Scene, written.Seed));
            Assert.NotEmpty(written.Inputs);
        }
        finally
        {
            File.Delete(png);
            File.Delete(log);
        }
    }

    [Fact]
    public void A_log_with_a_deck_is_a_usage_error_since_the_log_replays_the_starting_deck() =>
        Assert.Throws<UsageException>(() => FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--room", "0", "--deck", "spark-bolt", "--log", "x.log"]));

    [Fact]
    public void A_log_without_a_room_is_a_usage_error_since_the_overview_plays_nothing() =>
        Assert.Throws<UsageException>(() => FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--log", "x.log"]));

    [Fact]
    public void A_depth_with_no_room_kinds_is_a_usage_error() =>
        Assert.Throws<UsageException>(() => FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--depth", $"{Content.Base.LastFloor + 1}"]));

    [Fact]
    public void A_depth_past_the_run_is_looked_at_but_never_logged()
    {
        var past = Content.Base.Floors.Last();
        Assert.True(past > Content.Base.LastFloor);
        Assert.Equal(past, FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--depth", $"{past}"]).Depth);
        Assert.Throws<UsageException>(() => FloorCommand.Parse(["--seed", "1", "--out", "x.png", "--depth", $"{past}", "--room", "0", "--log", "x.log"]));
    }

    [Fact]
    public void A_walk_on_a_deeper_floor_fights_down_to_it_first()
    {
        var start = new FloorChunks(1, Content.Base).Plan(2).Start;
        var png = Path.Combine(Path.GetTempPath(), $"wandcrawl-floor-depth-{Environment.ProcessId}.png");
        var log = new StringWriter();
        try
        {
            FloorCommand.Parse(["--seed", "1", "--out", png, "--depth", "2", "--room", $"{start}", "--mode", "fight", "--deck", string.Join(',', TestDecks.Fighting)]).Run(log);

            Assert.True(File.Exists(png));
            Assert.Contains($"reached Room {start} of Floor 2", log.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            File.Delete(png);
        }
    }
}
