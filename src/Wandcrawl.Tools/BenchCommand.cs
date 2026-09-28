using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using Arch.Core;
using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tools;

/// <summary>
/// Times the <c>stress</c> scene against the performance budget (ADR 0007): milliseconds per tick of
/// simulation, per world render of a new tick, and per world render of a display frame between two
/// ticks (which reuses the shaded Cells). The game renders at display refresh,
/// <see cref="FramesPerTick"/> frames per tick at 144 Hz: one of a new tick and the rest between
/// ticks, so one tick must hold the simulation and those renders. <c>--out</c> writes the last frame,
/// to see what was timed. <c>--scene stress-heavy</c> times the lighting's worst case instead
/// (explosions and drifting lights all over), as information only; <c>--scene room</c> the test
/// Room as the shell plays it, the Wizard walking a square. <c>--lighting</c> sets the lighting
/// quality, so its share of a render can be read against <c>off</c>.
/// </summary>
public sealed record BenchCommand(ulong Seed, int Warmup, int Ticks, int Workers, string? Out = null, string Scene = StressScene.Name, LightingDetail Lighting = LightingDetail.High)
{
    public const string Usage = "bench [--seed <n>] [--warmup <n>] [--ticks <n>] [--workers <n>] [--out <png>] [--scene stress|stress-heavy|room|floor] [--lighting high|low|off]";

    /// <summary>Ticks the Wizard walks each side of its square in the Room.</summary>
    public const int SideTicks = 60;

    /// <summary>One tick: the simulation plus <see cref="FramesPerTick"/> world renders must fit in it.</summary>
    public const double TickBudgetMs = 1000.0 / SimulationHost.TicksPerSecond;

    /// <summary>Display frames per tick at the 144 Hz the budget holds.</summary>
    public const double FramesPerTick = 144.0 / SimulationHost.TicksPerSecond;

    /// <summary>The frame check (ADR 0010): the p95 simulation plus the p95 render of a new tick, 80% of a 144 Hz frame (6.94 ms).</summary>
    public const double FrameBudgetMs = 5.5;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy>();
    private static readonly QueryDescription Projectiles = new QueryDescription().WithAll<Projectile>();
    private static readonly QueryDescription Shots = new QueryDescription().WithAll<Shot>();

    private static readonly string[] Scenes = [StressScene.Name, StressScene.HeavyName, RoomScene.Name, FloorScene.Name];
    private static readonly string[] LightingNames = ["high", "low", "off"];

    public static BenchCommand Parse(IReadOnlyList<string> args)
    {
        var cli = CliArgs.Parse(args, "seed", "warmup", "ticks", "workers", "out", "scene", "lighting");
        var scene = cli.Optional("scene") ?? StressScene.Name;
        if (!Scenes.Contains(scene))
        {
            throw new UsageException($"'--scene' must be one of {string.Join(", ", Scenes)}.");
        }

        var lighting = Array.IndexOf(LightingNames, cli.Optional("lighting") ?? "high");
        if (lighting < 0)
        {
            throw new UsageException($"'--lighting' must be one of {string.Join(", ", LightingNames)}.");
        }

        return new BenchCommand(
            cli.Optional("seed") is null ? 1 : cli.RequiredUInt64("seed"),
            cli.OptionalInt("warmup", fallback: StressScene.FillTicks, min: 0),
            cli.OptionalInt("ticks", fallback: 600, min: 1),
            cli.OptionalInt("workers", fallback: MaterialLayerOptions.PlayWorkers, min: 1),
            cli.Optional("out"),
            scene,
            (LightingDetail)lighting);
    }

    /// <summary>Runs the bench, writes the report and returns the exit code: 0 within budget, 1 over it.</summary>
    public int Run(TextWriter log) => Scene switch
    {
        RoomScene.Name => RunRoom(log),
        FloorScene.Name => RunFloor(log),
        StressScene.HeavyName => RunStress(log, StressLoad.Heavy),
        _ => RunStress(log, StressLoad.Budgeted),
    };

    private int RunStress(TextWriter log, StressLoad load)
    {
        using var host = new SimulationHost(new StressScene(Seed, Content.Base, ArtBake.Atlas(), Workers, load) { Lighting = Lighting });
        var scene = (StressScene)host.Scene;
        var frame = Framebuffer.CreateWorld();
        for (var i = 0; i < Warmup; i++)
        {
            host.Step();
            host.Render(frame);
        }

        var sim = new double[Ticks];
        var render = new double[Ticks];
        var between = new double[Ticks];
        long awake = 0, lights = 0;
        for (var i = 0; i < Ticks; i++)
        {
            var start = Stopwatch.GetTimestamp();
            host.Step();
            var stepped = Stopwatch.GetTimestamp();
            scene.Render(frame, Motion.Full / 2);
            var rendered = Stopwatch.GetTimestamp();
            scene.Render(frame);
            sim[i] = Stopwatch.GetElapsedTime(start, stepped).TotalMilliseconds;
            render[i] = Stopwatch.GetElapsedTime(stepped, rendered).TotalMilliseconds;
            between[i] = Stopwatch.GetElapsedTime(rendered).TotalMilliseconds;
            awake += scene.AwakeChunks;
            lights += scene.Lights;
        }

        var report = new BenchReport(Timing.Of(sim), Timing.Of(render), Timing.Of(between), (double)awake / Ticks, scene.ActiveChunks, (double)lights / Ticks)
        {
            Budgeted = load == StressLoad.Budgeted,
        };
        Finish(log, frame, $"scene {load.Name} seed {Seed}, {Warmup} warmup + {Ticks} timed ticks, {Workers} chunk worker(s), lighting {LightingNames[(int)Lighting]}, {Configuration}");
        report.Write(log);
        return report.WithinBudget ? 0 : 1;
    }

    private int RunRoom(TextWriter log)
    {
        var play = new RoomScene(Seed, Content.Base, ArtBake.Atlas(), Workers) { Settings = new() { Lighting = Lighting } };
        return RunPlay(log, play, play.Layer, () => play.Lights, Square);
    }

    /// <summary>Times the Floor as the shell plays it, the Wizard fighting its way from the start Room to the exit stairs, Floor after Floor.</summary>
    private int RunFloor(TextWriter log)
    {
        var play = new FloorScene(Seed, Content.Base, ArtBake.Atlas(), Workers) { Settings = new() { Lighting = Lighting } };
        var pilot = new FloorPilot(kinds: Content.Base.Enemies);
        var (enemies, projectiles, shots) = (0, 0, 0);
        var result = RunPlay(log, play, play.Layer, () => play.Lights, _ =>
        {
            enemies = Math.Max(enemies, play.World.CountEntities(Enemies));
            projectiles = Math.Max(projectiles, play.World.CountEntities(Projectiles));
            shots = Math.Max(shots, play.World.CountEntities(Shots));
            // Spark Bolt, highlighted as the Spell Choice opens.
            return play.Choice.IsOpen ? TickInput.Idle with { Actions = InputActions.Confirm } : pilot.Next(play.Floor, play.World, play.WizardPosition);
        });
        log.WriteLine($"most at once: {enemies} enemies, {projectiles} Projectiles, {shots} Shots; reached Floor {play.Floor.Depth}, {play.Slain} slain{(play.Won ? ", Victory" : play.Over ? ", Game Over" : "")}");
        return result;
    }

    /// <summary>The Wizard walking a square, <see cref="SideTicks"/> a side, <paramref name="tick"/> ticks in, and casting all the while, the Aim sweeping round.</summary>
    private static TickInput Square(int tick)
    {
        var turn = tick / SideTicks % 4;
        return new TickInput((sbyte)(turn == 0 ? TickInput.MoveMax : turn == 2 ? -TickInput.MoveMax : 0), (sbyte)(turn == 1 ? TickInput.MoveMax : turn == 3 ? -TickInput.MoveMax : 0), TickInput.Idle.PointerX, TickInput.Idle.PointerY, InputActions.Cast, (short)(tick * 11 % Turns.Whole));
    }

    /// <summary>Times a play scene as the shell plays it, frames drawn as the shell presents them, the Wizard moved by <paramref name="walk"/> of the tick.</summary>
    private int RunPlay<TScene>(TextWriter log, TScene play, MaterialLayer layer, Func<int> lights, Func<int, TickInput> walk)
        where TScene : IPlayScene, IDisposable
    {
        using var host = new SimulationHost(play);
        var frame = Framebuffer.CreateWorld();
        var sim = new double[Ticks];
        var render = new double[Ticks];
        var between = new double[Ticks];
        long awake = 0, lit = 0;
        for (var i = -Warmup; i < Ticks; i++)
        {
            var input = walk(i + Warmup);
            var start = Stopwatch.GetTimestamp();
            host.Step(input);
            var stepped = Stopwatch.GetTimestamp();
            play.Present(frame, 0, 0, Motion.Full / 2);
            var rendered = Stopwatch.GetTimestamp();
            play.Present(frame, 0, 0, Motion.Full);
            if (i >= 0)
            {
                sim[i] = Stopwatch.GetElapsedTime(start, stepped).TotalMilliseconds;
                render[i] = Stopwatch.GetElapsedTime(stepped, rendered).TotalMilliseconds;
                between[i] = Stopwatch.GetElapsedTime(rendered).TotalMilliseconds;
                awake += layer.AwakeChunkCount;
                lit += lights();
            }
        }

        var report = new BenchReport(Timing.Of(sim), Timing.Of(render), Timing.Of(between), (double)awake / Ticks, layer.ActiveChunkCount, (double)lit / Ticks);
        Finish(log, frame, $"scene {Scene} seed {Seed}, {Warmup} warmup + {Ticks} timed ticks, {Workers} chunk worker(s), lighting {LightingNames[(int)Lighting]}, {Configuration}");
        report.Write(log);
        return report.WithinBudget ? 0 : 1;
    }

    private void Finish(TextWriter log, Framebuffer frame, string header)
    {
        if (Out is not null)
        {
            PngFile.Write(frame, Out);
            log.WriteLine($"wrote {Out}");
        }

        log.WriteLine($"bench: {header}");
    }

    private static string Configuration =>
        typeof(BenchCommand).Assembly.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled == true
            ? "Debug build (not representative: run with -c Release)"
            : "Release build";
}

/// <summary>Mean, 95th and 99th percentiles and worst of a set of timings, in milliseconds.</summary>
public readonly record struct Timing(double Mean, double P95, double P99, double Max)
{
    public static Timing Of(IReadOnlyList<double> samples)
    {
        ArgumentOutOfRangeException.ThrowIfZero(samples.Count);
        var sorted = samples.Order().ToArray();
        double At(double share) => sorted[Math.Max(0, (int)Math.Ceiling(sorted.Length * share) - 1)];
        return new Timing(sorted.Average(), At(0.95), At(0.99), sorted[^1]);
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"mean {Mean,6:F2}  p95 {P95,6:F2}  p99 {P99,6:F2}  max {Max,6:F2}");
}

/// <summary>What one bench run measured, and whether it held the budget. Budgets are checked on the 95th percentile, so rare spikes do not fail it but steady stutter does; a stall that recurs in 1% of ticks or more, such as one each time the Wizard crosses a chunk, fails the slow-tick check on the 99th.</summary>
/// <param name="Render">World renders of a new tick, the first frame after it.</param>
/// <param name="Between">World renders of the frames after that until the next tick, reusing the shaded Cells.</param>
/// <param name="Lights">Lights queued per frame, on average.</param>
public sealed record BenchReport(Timing Sim, Timing Render, Timing Between, double AwakeChunks, int ActiveChunks, double Lights)
{
    /// <summary>Whether the load is within the budget, so the timings are held to it; past it (the heavy load) they are information only.</summary>
    public bool Budgeted { get; init; } = true;

    /// <summary>What one tick costs at 144 Hz: the p95 simulation, one p95 render of the new tick and the rest of <see cref="BenchCommand.FramesPerTick"/> p95 renders between ticks.</summary>
    public double TickP95 => Sim.P95 + Render.P95 + ((BenchCommand.FramesPerTick - 1) * Between.P95);

    public bool TickWithinBudget => TickP95 <= BenchCommand.TickBudgetMs;

    /// <summary>What a slow tick costs: the p99 simulation with the same p95 renders.</summary>
    public double SlowTick => Sim.P99 + Render.P95 + ((BenchCommand.FramesPerTick - 1) * Between.P95);

    public bool SlowTickWithinBudget => SlowTick <= BenchCommand.TickBudgetMs;

    /// <summary>What the frame of a new tick costs: the p95 simulation plus the p95 render of the new tick.</summary>
    public double FrameP95 => Sim.P95 + Render.P95;

    public bool FrameWithinBudget => FrameP95 <= BenchCommand.FrameBudgetMs;

    public bool WithinBudget => !Budgeted || (TickWithinBudget && SlowTickWithinBudget && FrameWithinBudget);

    public void Write(TextWriter log)
    {
        var inv = CultureInfo.InvariantCulture;
        log.WriteLine(string.Create(inv, $"load:   lights {Lights:F0}  awake chunks {AwakeChunks:F0}/{ActiveChunks}"));
        log.WriteLine($"sim:    {Sim}  ms per tick");
        log.WriteLine(string.Create(inv, $"render: {Render}  ms per frame of a new tick"));
        log.WriteLine($"between: {Between}  ms per frame between ticks");
        log.WriteLine(string.Create(inv, $"frame:  p95 sim + render of a new tick {FrameP95,6:F2} ms (budget {BenchCommand.FrameBudgetMs:F2})  {Verdict(FrameWithinBudget)}"));
        log.WriteLine(string.Create(inv, $"tick:   p95 sim + render + {BenchCommand.FramesPerTick - 1:F1} between {TickP95,6:F2} ms (budget {BenchCommand.TickBudgetMs:F2}), {TickP95 / BenchCommand.FramesPerTick:F2} ms per 144 Hz frame  {Verdict(TickWithinBudget)}"));
        log.WriteLine(string.Create(inv, $"slow:   p99 sim + the same renders {SlowTick,6:F2} ms (budget {BenchCommand.TickBudgetMs:F2})  {Verdict(SlowTickWithinBudget)}"));
        log.WriteLine(!WithinBudget ? "result: OVER BUDGET" : Budgeted ? "result: within budget" : "result: past the budget by design, so the timings are information only");
    }

    private static string Verdict(bool ok) => ok ? "ok" : "FAIL";
}
