using System.Globalization;
using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Ui;

namespace Wandcrawl.Tools;

/// <summary>
/// Runs a scene headless for a number of ticks and writes the world framebuffer as a PNG, optionally
/// with a page of the Pause Menu drawn over it at the default Settings.
/// </summary>
public sealed record RenderCommand(string Scene, ulong Seed, int Ticks, string Out, int Scale, string? Dump, string? Menu = null)
{
    public const string Usage =
        "render --scene <name> --seed <n> --ticks <n> --out <png> [--scale <k>] [--dump <txt|->] [--menu <page>]";

    /// <summary>The Pause Menu pages <c>--menu</c> can show.</summary>
    public static readonly (string Name, MenuPage Page)[] MenuPages =
    [
        ("pause", MenuPage.Main),
        ("settings", MenuPage.Settings),
        ("controls", MenuPage.Controls),
        ("restart", MenuPage.ConfirmRestart),
    ];

    public static RenderCommand Parse(IReadOnlyList<string> args)
    {
        var cli = CliArgs.Parse(args, "scene", "seed", "ticks", "out", "scale", "dump", "menu");
        var scene = cli.Required("scene");
        if (!Content.Base.IsScene(scene))
        {
            throw new UsageException($"Unknown scene '{scene}'. Known scenes: {string.Join(", ", Content.Base.SceneNames())}.");
        }

        var ticks = cli.OptionalInt("ticks", fallback: -1, min: 0);
        if (ticks < 0)
        {
            throw new UsageException("Missing required '--ticks'.");
        }

        var menu = cli.Optional("menu");
        if (menu is not null && !Array.Exists(MenuPages, p => p.Name == menu))
        {
            throw new UsageException($"Unknown menu page '{menu}'. Known pages: {string.Join(", ", MenuPages.Select(p => p.Name))}.");
        }

        return new RenderCommand(
            scene,
            cli.RequiredUInt64("seed"),
            ticks,
            cli.Required("out"),
            cli.OptionalInt("scale", fallback: 1, min: 1),
            cli.Optional("dump"),
            menu);
    }

    public static void WriteDump(string scene, ulong seed, SimulationHost host, TextWriter writer)
    {
        writer.WriteLine($"scene: {scene}");
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"seed: {seed}"));
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"tick: {host.Tick}"));
        writer.WriteLine($"hash: 0x{host.StateHash():X16}");
        host.Scene.DumpState(writer);
    }

    public void Run(TextWriter log)
    {
        var atlas = ArtBake.Atlas();
        using var host = new SimulationHost(Content.Base.CreateScene(Scene, Seed, atlas));
        if (Ticks > 0 && host.Scene is FloorScene { Choice.IsOpen: true })
        {
            // Spark Bolt, highlighted as the Spell Choice opens, so the run plays; replay an Input Log to see the choice.
            host.Step(TickInput.Idle with { Actions = InputActions.Confirm });
        }

        host.Run(Ticks - (int)host.Tick);

        var frame = Framebuffer.CreateWorld();
        host.Render(frame);
        if (Menu is not null)
        {
            var (_, page) = Array.Find(MenuPages, p => p.Name == Menu);
            PauseMenu.DrawOver(frame, new UiArt(atlas), page);
        }

        PngFile.Write(Scale == 1 ? frame : frame.Scaled(Scale), Out);
        log.WriteLine($"wrote {Out}");

        if (Dump == "-")
        {
            WriteDump(Scene, Seed, host, log);
        }
        else if (Dump is not null)
        {
            using var writer = new StreamWriter(Dump) { NewLine = "\n" };
            WriteDump(Scene, Seed, host, writer);
            log.WriteLine($"wrote {Dump}");
        }
    }
}
