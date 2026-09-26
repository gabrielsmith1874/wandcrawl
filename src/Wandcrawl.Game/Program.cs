using Wandcrawl.Game;

ShellOptions options;
try
{
    options = ShellOptions.Parse(args);
}
catch (Exception e) when (e is ArgumentException or FormatException or OverflowException)
{
    Console.Error.WriteLine(e.Message);
    return 2;
}

using var shell = new WandcrawlShell(options);
shell.Run();
if (options.Smoke)
{
    Console.WriteLine($"smoke: {options.SmokeFrames} frames, {shell.FinalTick} ticks, hash 0x{shell.FinalHash:X16}");
}

return 0;
