using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Scripts;

namespace Wandcrawl.Tools;

/// <summary>Writes the Contact Sheet: every Sprite at 4x with its name, and at 1x over a dark and a meadow swatch.</summary>
public sealed record SheetCommand(string Out, ulong Seed)
{
    public const string Usage = "sheet [--out <png>] [--seed <n>]";

    public static SheetCommand Parse(IReadOnlyList<string> args)
    {
        var cli = CliArgs.Parse(args, "out", "seed");
        return new SheetCommand(
            cli.Optional("out") ?? Path.Combine(ArtBake.DefaultFolder, ArtBake.SheetFile),
            cli.Optional("seed") is null ? ArtScripts.DefaultSeed : cli.RequiredUInt64("seed"));
    }

    public void Run(TextWriter log)
    {
        ArtBake.WriteSheet(Out, Seed);
        log.WriteLine($"wrote {Out}");
    }
}
