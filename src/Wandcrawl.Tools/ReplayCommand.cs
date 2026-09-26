using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Tools;

/// <summary>Re-simulates an Input Log from its scene and seed and writes the world framebuffer at a chosen tick.</summary>
public sealed record ReplayCommand(string Log, int? Tick, string Out, int Scale, string? Dump)
{
    public const string Usage =
        "replay --log <input log> --out <png> [--tick <n>] [--scale <k>] [--dump <txt|->]";

    public static ReplayCommand Parse(IReadOnlyList<string> args)
    {
        var cli = CliArgs.Parse(args, "log", "tick", "out", "scale", "dump");
        var tick = cli.OptionalInt("tick", fallback: -1, min: 0);
        return new ReplayCommand(
            cli.Required("log"),
            tick < 0 ? null : tick,
            cli.Required("out"),
            cli.OptionalInt("scale", fallback: 1, min: 1),
            cli.Optional("dump"));
    }

    public void Run(TextWriter log)
    {
        if (!File.Exists(Log))
        {
            throw new UsageException($"Input log '{Log}' not found.");
        }

        InputLog input;
        try
        {
            using var reader = new StreamReader(Log);
            input = InputLog.Parse(reader);
        }
        catch (FormatException e)
        {
            throw new UsageException($"{Log}: {e.Message}");
        }

        if (!Content.Base.IsScene(input.Scene))
        {
            throw new UsageException($"{Log}: unknown scene '{input.Scene}'. Known scenes: {string.Join(", ", Content.Base.SceneNames())}.");
        }

        var ticks = Tick ?? input.Inputs.Count;
        if (ticks > input.Inputs.Count)
        {
            throw new UsageException($"'--tick {ticks}' is past the end of the log ({input.Inputs.Count} ticks).");
        }

        using var host = Replay.Simulate(Content.Base, input, ticks, ArtBake.Atlas());
        var frame = Framebuffer.CreateWorld();
        host.Render(frame);
        PngFile.Write(Scale == 1 ? frame : frame.Scaled(Scale), Out);
        log.WriteLine($"wrote {Out}");

        if (Dump == "-")
        {
            RenderCommand.WriteDump(input.Scene, input.Seed, host, log);
        }
        else if (Dump is not null)
        {
            using var writer = new StreamWriter(Dump) { NewLine = "\n" };
            RenderCommand.WriteDump(input.Scene, input.Seed, host, writer);
            log.WriteLine($"wrote {Dump}");
        }
    }
}
