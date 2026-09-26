using Wandcrawl.Art.Bake;
using Wandcrawl.Art.Scripts;

namespace Wandcrawl.Tools;

/// <summary>Runs every Art Script and Sound Script and writes the atlas, its manifest and the WAVs; with <c>--sheet</c>, the Contact Sheet too.</summary>
public sealed record BakeCommand(string Out, ulong Seed, bool Sheet)
{
    public const string Usage = "bake [--out <folder>] [--seed <n>] [--sheet]";

    public static BakeCommand Parse(IReadOnlyList<string> args)
    {
        var sheet = args.Contains("--sheet");
        var cli = CliArgs.Parse([.. args.Where(a => a != "--sheet")], "out", "seed");
        return new BakeCommand(cli.Optional("out") ?? ArtBake.DefaultFolder, cli.Optional("seed") is null ? ArtScripts.DefaultSeed : cli.RequiredUInt64("seed"), sheet);
    }

    public void Run(TextWriter log)
    {
        var written = ArtBake.Write(Out, Seed);
        log.WriteLine($"wrote {written.Count} files to {Out}");
        if (Sheet)
        {
            new SheetCommand(Path.Combine(Out, ArtBake.SheetFile), Seed).Run(log);
        }
    }
}
