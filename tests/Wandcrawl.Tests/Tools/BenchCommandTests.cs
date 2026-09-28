using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Tools;

public class BenchCommandTests
{
    private static readonly Timing Fast = new(1, 1, 1, 1);
    private static readonly string[] ReportLines = ["load:", "sim:", "render:", "between:", "frame:", "tick:", "slow:", "result:"];

    [Fact]
    public void Parse_defaults_to_seed_one_a_full_warmup_and_the_workers_the_game_plays_with()
    {
        Assert.Equal(new BenchCommand(1, StressScene.FillTicks, 600, MaterialLayerOptions.PlayWorkers), BenchCommand.Parse([]));
        Assert.Equal(new BenchCommand(9, 0, 5, 3, "f.png"), BenchCommand.Parse(["--seed", "9", "--warmup", "0", "--ticks", "5", "--workers", "3", "--out", "f.png"]));
    }

    [Theory]
    [InlineData("--ticks", "0")]
    [InlineData("--workers", "0")]
    [InlineData("--seed", "x")]
    [InlineData("--scene", "horde")]
    [InlineData("--lighting", "dim")]
    public void Parse_rejects_bad_values_and_unknown_flags(string flag, string value)
    {
        Assert.Throws<UsageException>(() => BenchCommand.Parse([flag, value]));
    }

    [Fact]
    public void Timing_takes_the_mean_the_95th_and_99th_percentiles_and_the_worst_sample()
    {
        var samples = Enumerable.Range(1, 200).Select(i => (double)i).Reverse().ToArray();

        Assert.Equal(new Timing(100.5, 190, 198, 200), Timing.Of(samples));
        Assert.Equal(new Timing(3, 3, 3, 3), Timing.Of([3.0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => Timing.Of([]));
    }

    [Fact]
    public void A_run_inside_both_budgets_passes()
    {
        Assert.True(Report(Fast, Fast).WithinBudget);
    }

    [Theory]
    [InlineData(1, 4.51, 1)]
    [InlineData(3, 2.51, 1)]
    [InlineData(11, 2.4, 2.4)]
    [InlineData(12, 2.4, 1.7)]
    public void A_95th_percentile_over_the_frame_or_tick_budget_fails(double simP95, double renderP95, double betweenP95)
    {
        // A tick holds the simulation, one render of it and 1.4 renders between ticks: 16.76 and 16.78 ms pass the 16.67 ms tick.
        var report = Report(new Timing(1, simP95, simP95, 30), new Timing(1, renderP95, renderP95, 30), new Timing(1, betweenP95, betweenP95, 30));

        Assert.False(report.WithinBudget);
        var text = new StringWriter();
        report.Write(text);
        Assert.Contains("OVER BUDGET", text.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Rare_spikes_above_the_budget_do_not_fail_it()
    {
        Assert.True(Report(new Timing(1, 1.5, 4, 40), new Timing(2, 2.4, 3, 12), new Timing(1, 3, 3.5, 9)).WithinBudget);
    }

    [Fact]
    public void A_render_past_the_old_2_5_ms_cap_passes_while_the_frame_fits()
    {
        // ADR 0010: a 3.5 ms render with a 1.5 ms simulation is a 5 ms frame, inside 5.5 ms.
        var report = Report(new Timing(1, 1.5, 1.5, 3), new Timing(3, 3.5, 3.5, 4), new Timing(1, 1, 1, 2));

        Assert.True(report.FrameWithinBudget);
        Assert.True(report.WithinBudget);
    }

    [Fact]
    public void A_stall_in_one_tick_of_a_hundred_fails_the_slow_tick_check()
    {
        // A cheap tick at p95, but at p99 12 ms of simulation, one 2.4 ms render and 1.4 renders of 2 ms: 17.2 ms.
        var report = Report(new Timing(0.2, 0.3, 12, 16), new Timing(2, 2.4, 2.4, 3), new Timing(1.5, 2, 2, 3));

        Assert.True(report.TickWithinBudget);
        Assert.False(report.WithinBudget);
    }

    [Fact]
    public void A_load_past_the_budget_is_information_only()
    {
        var slow = Report(new Timing(1, 20, 20, 30), new Timing(1, 9, 9, 30)) with { Budgeted = false };
        var text = new StringWriter();
        slow.Write(text);

        Assert.True(slow.WithinBudget);
        Assert.Contains("information only", text.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(StressScene.Name)]
    [InlineData(RoomScene.Name)]
    [InlineData(FloorScene.Name)]
    public void Run_times_the_scene_and_reports_every_measure(string scene)
    {
        var log = new StringWriter();

        var code = new BenchCommand(1, Warmup: 0, Ticks: 2, Workers: 1, Scene: scene).Run(log);

        Assert.InRange(code, 0, 1);
        foreach (var line in ReportLines)
        {
            Assert.Contains(line, log.ToString(), StringComparison.Ordinal);
        }
    }

    private static BenchReport Report(Timing sim, Timing render, Timing? between = null) =>
        new(sim, render, between ?? render, 10, 20, 100);
}
