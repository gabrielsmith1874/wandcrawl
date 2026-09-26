using System.Globalization;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class RenderCommandTests
{
    private static readonly string[] Valid =
        ["--scene", TestPatternScene.Name, "--seed", "7", "--ticks", "30", "--out", "x.png"];

    [Fact]
    public void Parse_reads_required_flags_and_defaults_scale_to_one()
    {
        var command = RenderCommand.Parse(Valid);

        Assert.Equal(new RenderCommand(TestPatternScene.Name, 7, 30, "x.png", 1, null), command);
    }

    [Theory]
    [InlineData("--seed")]
    [InlineData("--ticks")]
    [InlineData("--out")]
    [InlineData("--scene")]
    public void Parse_requires_each_mandatory_flag(string flag)
    {
        var args = Without(flag);

        var error = Assert.Throws<UsageException>(() => RenderCommand.Parse(args));
        Assert.Contains(flag, error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("--seed", "-1")]
    [InlineData("--seed", "abc")]
    [InlineData("--ticks", "-5")]
    [InlineData("--scale", "0")]
    [InlineData("--scene", "nope")]
    [InlineData("--menu", "nope")]
    public void Parse_rejects_bad_values(string flag, string value)
    {
        var args = Without(flag).Concat([flag, value]).ToArray();

        Assert.Throws<UsageException>(() => RenderCommand.Parse(args));
    }

    [Theory]
    [InlineData("--bogus", "1")]
    [InlineData("stray", "1")]
    [InlineData("--seed", "8")]
    public void Parse_rejects_unknown_stray_or_repeated_flags(string flag, string value)
    {
        Assert.Throws<UsageException>(() => RenderCommand.Parse([.. Valid, flag, value]));
    }

    [Fact]
    public void Parse_rejects_a_flag_without_a_value()
    {
        Assert.Throws<UsageException>(() => RenderCommand.Parse([.. Valid, "--scale"]));
    }

    [Fact]
    public void Run_writes_a_scaled_png_and_a_state_dump()
    {
        var folder = Path.Combine(RepoPaths.SnapshotFailures, "render-command");
        var png = Path.Combine(folder, "frame.png");
        var dump = Path.Combine(folder, "frame.txt");

        new RenderCommand(TestPatternScene.Name, 3, 12, png, 2, dump).Run(TextWriter.Null);

        var frame = PngFile.Read(png);
        Assert.Equal((960, 540), (frame.Width, frame.Height));

        var host = new SimulationHost(Content.Base.CreateScene(TestPatternScene.Name, 3));
        host.Run(12);
        var lines = File.ReadAllLines(dump);
        Assert.Equal(["scene: test-pattern", "seed: 3", "tick: 12", $"hash: 0x{host.StateHash():X16}"], lines[..4]);
    }

    [Fact]
    public void A_menu_page_is_drawn_over_the_scene()
    {
        var folder = Path.Combine(RepoPaths.SnapshotFailures, "render-command");
        var plain = Path.Combine(folder, "plain.png");
        var paused = Path.Combine(folder, "paused.png");

        Assert.Equal("settings", RenderCommand.Parse([.. Valid, "--menu", "settings"]).Menu);
        new RenderCommand(TestPatternScene.Name, 3, 12, plain, 1, null).Run(TextWriter.Null);
        new RenderCommand(TestPatternScene.Name, 3, 12, paused, 1, null, "pause").Run(TextWriter.Null);

        Assert.False(PngFile.Read(plain).PixelsEqual(PngFile.Read(paused)));
    }

    private static string[] Without(string flag)
    {
        var index = Array.IndexOf(Valid, flag);
        return index < 0 ? Valid : [.. Valid[..index], .. Valid[(index + 2)..]];
    }
}
