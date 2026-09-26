using Wandcrawl.Art.Output;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Tests.Harness;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class ReplayCommandTests
{
    private static readonly string Folder = Path.Combine(RepoPaths.SnapshotFailures, "replay-command");

    [Fact]
    public void Parse_reads_flags_and_defaults_to_the_end_of_the_log()
    {
        var command = ReplayCommand.Parse(["--log", "run.log", "--out", "x.png"]);

        Assert.Equal(new ReplayCommand("run.log", null, "x.png", 1, null), command);
        Assert.Equal(40, ReplayCommand.Parse(["--log", "a", "--out", "b", "--tick", "40"]).Tick);
    }

    [Theory]
    [InlineData("--log")]
    [InlineData("--out")]
    public void Parse_requires_log_and_out(string flag)
    {
        string[] args = flag == "--log" ? ["--out", "x.png"] : ["--log", "run.log"];

        var error = Assert.Throws<UsageException>(() => ReplayCommand.Parse(args));
        Assert.Contains(flag, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_renders_the_chosen_tick_with_the_replayed_state_hash()
    {
        var log = WriteLog("scripted.log", new InputLog(RoomScene.Name, 2, ScriptedInput.Ticks(90)).ToString());
        var png = Path.Combine(Folder, "scripted.png");
        var dump = Path.Combine(Folder, "scripted.txt");

        new ReplayCommand(log, 45, png, 2, dump).Run(TextWriter.Null);

        var frame = PngFile.Read(png);
        Assert.Equal((960, 540), (frame.Width, frame.Height));
        using var expected = new SimulationHost(Content.Base.CreateScene(RoomScene.Name, 2));
        foreach (var input in ScriptedInput.Ticks(45))
        {
            expected.Step(input);
        }

        Assert.Equal(["scene: room", "seed: 2", "tick: 45", $"hash: 0x{expected.StateHash():X16}"], File.ReadAllLines(dump)[..4]);
    }

    [Theory]
    [InlineData("input-log 1\nscene room\nseed 1\n3 0 0 0 0 -\n", 4)] // past the end
    [InlineData("input-log 1\nscene nowhere\nseed 1\n", null)] // unknown scene
    [InlineData("input-log 1\nscene room\nseed x\n", null)] // malformed
    public void Run_reports_bad_logs_as_usage_errors(string text, int? tick)
    {
        var log = WriteLog("bad.log", text);

        Assert.Throws<UsageException>(() => new ReplayCommand(log, tick, Path.Combine(Folder, "bad.png"), 1, null).Run(TextWriter.Null));
    }

    [Fact]
    public void Run_reports_a_missing_log_as_a_usage_error()
    {
        Assert.Throws<UsageException>(() => new ReplayCommand(Path.Combine(Folder, "missing.log"), null, "x.png", 1, null).Run(TextWriter.Null));
    }

    private static string WriteLog(string name, string text)
    {
        Directory.CreateDirectory(Folder);
        var path = Path.Combine(Folder, name);
        File.WriteAllText(path, text);
        return path;
    }
}
