using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;
using Wandcrawl.Tools;

try
{
    return args switch
    {
        ["render", .. var rest] => Render(rest),
        ["replay", .. var rest] => RunReplay(rest),
        ["bake", .. var rest] => Bake(rest),
        ["sheet", .. var rest] => Sheet(rest),
        ["bench", .. var rest] => BenchCommand.Parse(rest).Run(Console.Out),
        ["floor", .. var rest] => Floor(rest),
        ["vocab-check", .. var rest] => VocabCheck.Run(
            CliArgs.Parse(rest, "root").Optional("root") ?? Directory.GetCurrentDirectory(), Console.Out),
        _ => throw new UsageException("Unknown or missing command."),
    };
}
catch (UsageException e)
{
    Console.Error.WriteLine(e.Message);
    Console.Error.WriteLine($"""
        usage: dotnet run --project src/Wandcrawl.Tools -- <command> [options]

        commands:
          {RenderCommand.Usage}
          {ReplayCommand.Usage}
          {BakeCommand.Usage}
          {SheetCommand.Usage}
          {BenchCommand.Usage}
          {FloorCommand.Usage}
          vocab-check [--root <repo>]

        scenes: {string.Join(", ", Content.Base.SceneNames())}
        """);
    return 2;
}

static int Render(string[] args)
{
    RenderCommand.Parse(args).Run(Console.Out);
    return 0;
}

static int RunReplay(string[] args)
{
    ReplayCommand.Parse(args).Run(Console.Out);
    return 0;
}

static int Bake(string[] args)
{
    BakeCommand.Parse(args).Run(Console.Out);
    return 0;
}

static int Floor(string[] args)
{
    FloorCommand.Parse(args).Run(Console.Out);
    return 0;
}

static int Sheet(string[] args)
{
    SheetCommand.Parse(args).Run(Console.Out);
    return 0;
}
