using System.Globalization;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Scenes;

namespace Wandcrawl.Game;

/// <summary>
/// Command-line options of the shell. <c>--scene name</c> plays a registered play scene (default
/// <see cref="HubScene.PrologueName"/>). <c>--smoke-ticks n</c> plays a fixed script for n frames with
/// throwaway Settings and exits, so a launch can be checked without a player; <c>--screenshot</c>
/// then saves its last window frame, post included, as a PNG.
/// </summary>
public sealed record ShellOptions(ulong Seed, int SmokeFrames, bool Post, bool Mute, string? Screenshot = null, string Scene = HubScene.PrologueName)
{
    public const string Usage = "Wandcrawl.Game [--scene <name>] [--seed <n>] [--smoke-ticks <frames> [--screenshot <png>]] [--no-post] [--mute]";

    public bool Smoke => SmokeFrames > 0;

    /// <exception cref="ArgumentException">An unknown option or a bad value.</exception>
    public static ShellOptions Parse(IReadOnlyList<string> args)
    {
        var options = new ShellOptions(1, 0, Post: true, Mute: false);
        for (var i = 0; i < args.Count; i++)
        {
            options = args[i] switch
            {
                "--scene" => options with { Scene = Known(Value(args, ++i)) },
                "--seed" => options with { Seed = ulong.Parse(Value(args, ++i), NumberStyles.None, CultureInfo.InvariantCulture) },
                "--smoke-ticks" => options with { SmokeFrames = Math.Max(1, int.Parse(Value(args, ++i), NumberStyles.None, CultureInfo.InvariantCulture)) },
                "--screenshot" => options with { Screenshot = Value(args, ++i) },
                "--no-post" => options with { Post = false },
                "--mute" => options with { Mute = true },
                _ => throw new ArgumentException($"Unknown option '{args[i]}'. Usage: {Usage}"),
            };
        }

        // Smoke runs are unattended (agents, CI), so they never play sound.
        return options.SmokeFrames > 0 ? options with { Mute = true } : options;
    }

    /// <summary><paramref name="name"/>, when it names a scene the shell can play (an <see cref="IPlayScene"/>).</summary>
    private static string Known(string name)
    {
        if (!Content.Base.IsScene(name))
        {
            throw new ArgumentException($"Unknown scene '{name}'. Known scenes: {string.Join(", ", Content.Base.SceneNames())}.");
        }

        var scene = Content.Base.CreateScene(name, 1);
        (scene as IDisposable)?.Dispose();
        return scene is IPlayScene ? name : throw new ArgumentException($"Scene '{name}' is not one the shell can play; render it with the Tools instead.");
    }

    private static string Value(IReadOnlyList<string> args, int i) =>
        i < args.Count ? args[i] : throw new ArgumentException($"'{args[i - 1]}' needs a value. Usage: {Usage}");
}
