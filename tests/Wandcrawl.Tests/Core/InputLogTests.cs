using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tests.Core;

public class InputLogTests
{
    private static readonly TickInput Idle = new(0, 0, 0, 0, InputActions.None);
    private static readonly TickInput Right = new(127, 0, 0, 0, InputActions.None);
    private static readonly TickInput Grab = new(0, -127, -3, 269, InputActions.PointerPressed | InputActions.PointerHeld);

    [Fact]
    public void Text_round_trip_preserves_scene_seed_and_every_tick()
    {
        TickInput[] inputs = [Idle, Right, Right, Right, Grab, Grab.WithoutEdges(), Idle];
        var log = new InputLog("horde", ulong.MaxValue, inputs);

        var parsed = InputLog.Parse(log.ToString());

        Assert.Equal("horde", parsed.Scene);
        Assert.Equal(ulong.MaxValue, parsed.Seed);
        Assert.Equal(inputs, parsed.Inputs);
    }

    [Fact]
    public void Confirm_is_written_by_name_and_is_an_edge()
    {
        var confirm = new TickInput(0, 0, 5, 6, InputActions.Confirm | InputActions.PointerHeld);
        var text = new InputLog("run", 1, [confirm]).ToString();

        Assert.Contains("1 0 0 5 6 held+confirm 0", text, StringComparison.Ordinal);
        Assert.Equal([confirm], InputLog.Parse(text).Inputs);
        Assert.Equal(InputActions.PointerHeld, confirm.WithoutEdges().Actions);
    }

    [Fact]
    public void Repeated_inputs_are_written_as_one_line()
    {
        var log = new InputLog("horde", 1, [.. Enumerable.Repeat(Right, 500), Idle]);

        var body = log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries)[4..];

        Assert.Equal(["500 127 0 0 0 - 0", "1 0 0 0 0 - 0"], body);
    }

    [Fact]
    public void An_empty_log_round_trips()
    {
        var parsed = InputLog.Parse(new InputLog("test-pattern", 0, []).ToString());

        Assert.Empty(parsed.Inputs);
    }

    [Fact]
    public void Parse_skips_comments_and_blank_lines_and_combines_actions()
    {
        var log = InputLog.Parse("""
            # recorded by hand
            input-log 1

            scene horde
            seed 7
            2 0 0 10 20 press+held
            # release next
            1 0 0 10 20 release+confirm
            """);

        var held = new TickInput(0, 0, 10, 20, InputActions.PointerPressed | InputActions.PointerHeld);
        Assert.Equal(7UL, log.Seed);
        Assert.Equal([held, held, new TickInput(0, 0, 10, 20, InputActions.PointerReleased | InputActions.Confirm)], log.Inputs);
    }

    [Theory]
    [InlineData("input-log 3\nscene horde\nseed 1\n", 1)]
    [InlineData("input-log 2\nscene horde\nseed 1\n1 0 0 0 0 -\n", 4)]
    [InlineData("input-log 2\nscene horde\nseed 1\n1 0 0 0 0 - 4096\n", 4)]
    [InlineData("input-log 2\nscene horde\nseed 1\n1 0 0 0 0 - -1\n", 4)]
    [InlineData("input-log 1\nseed 1\n", 2)]
    [InlineData("input-log 1\nscene horde\nseed -1\n", 3)]
    [InlineData("input-log 1\nscene horde\nseed 1\n1 128 0 0 0 -\n", 4)]
    [InlineData("input-log 1\nscene horde\nseed 1\n1 0 -128 0 0 -\n", 4)]
    [InlineData("input-log 1\nscene horde\nseed 1\n0 0 0 0 0 -\n", 4)]
    [InlineData("input-log 1\nscene horde\nseed 1\n1 0 0 0 0 jump\n", 4)]
    [InlineData("input-log 1\nscene horde\nseed 1\n1 0 0 0 -\n", 4)]
    [InlineData("input-log 1\nscene horde\nseed 1\n1 0 0 99999 0 -\n", 4)]
    public void Parse_rejects_malformed_logs_naming_the_line(string text, int line)
    {
        var error = Assert.Throws<FormatException>(() => InputLog.Parse(text));

        Assert.StartsWith($"Input log line {line}:", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Aim_and_the_held_cast_round_trip_and_cast_is_not_an_edge()
    {
        var casting = new TickInput(0, 0, 300, 100, InputActions.Cast, 1024);
        var text = new InputLog("room", 1, [casting, casting with { Aim = 4095 }]).ToString();

        Assert.StartsWith(InputLog.Header, text, StringComparison.Ordinal);
        Assert.Contains("1 0 0 300 100 cast 1024", text, StringComparison.Ordinal);
        Assert.Equal([casting, casting with { Aim = 4095 }], InputLog.Parse(text).Inputs);
        Assert.Equal(casting, casting.WithoutEdges());
    }

    [Fact]
    public void Edit_round_trips_and_is_an_edge()
    {
        var edit = new TickInput(0, 0, 10, 20, InputActions.Edit | InputActions.Confirm);
        var text = new InputLog("floor", 1, [edit]).ToString();

        Assert.Contains("1 0 0 10 20 confirm+edit 0", text, StringComparison.Ordinal);
        Assert.Equal([edit], InputLog.Parse(text).Inputs);
        Assert.Equal(InputActions.None, edit.WithoutEdges().Actions);
    }

    [Fact]
    public void Map_round_trips_and_is_an_edge()
    {
        var map = new TickInput(0, 0, 0, 0, InputActions.Map | InputActions.Cast, 0);
        var text = new InputLog("floor", 1, [map]).ToString();

        Assert.Contains("1 0 0 0 0 cast+map 0", text, StringComparison.Ordinal);
        Assert.Equal([map], InputLog.Parse(text).Inputs);
        Assert.Equal(InputActions.Cast, map.WithoutEdges().Actions);
    }

    [Fact]
    public void Dodge_round_trips_and_is_an_edge()
    {
        var dodge = new TickInput(127, 0, 0, 0, InputActions.Dodge | InputActions.Cast, 1024);
        var text = new InputLog("floor", 1, [dodge]).ToString();

        Assert.Contains("1 127 0 0 0 cast+dodge 1024", text, StringComparison.Ordinal);
        Assert.Equal([dodge], InputLog.Parse(text).Inputs);
        Assert.Equal(InputActions.Cast, dodge.WithoutEdges().Actions);
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    public void Scene_names_must_be_single_words(string scene)
    {
        Assert.Throws<ArgumentException>(() => new InputLog(scene, 1, []));
    }

    [Fact]
    public void The_log_is_a_snapshot_of_the_inputs_given()
    {
        var inputs = new List<TickInput> { Right };
        var log = new InputLog("horde", 1, inputs);

        inputs.Add(Idle);

        Assert.Single(log.Inputs);
    }
}
