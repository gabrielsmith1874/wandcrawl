using System.Globalization;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Simulation;

/// <summary>
/// The Tick Input of every tick of a scene run, with the scene and seed it ran from: everything a
/// Replay needs. The text form is run-length encoded, diffable and easy to write by hand:
/// <code>
/// input-log 2
/// scene room
/// seed 1
/// # ticks moveX moveY pointerX pointerY actions aim
/// 120 127 0 0 0 - 0
/// 30 0 0 300 135 cast 1024
/// </code>
/// Version 1 logs, written before the aim, have no aim column and read with the aim straight up.
/// </summary>
public sealed class InputLog
{
    public const string Header = "input-log 2";

    private const string HeaderV1 = "input-log 1";

    private static readonly (InputActions Action, string Name)[] ActionNames =
    [
        (InputActions.PointerPressed, "press"),
        (InputActions.PointerReleased, "release"),
        (InputActions.PointerHeld, "held"),
        (InputActions.Confirm, "confirm"),
        (InputActions.Cast, "cast"),
        (InputActions.Edit, "edit"),
        (InputActions.Dodge, "dodge"),
        (InputActions.Map, "map"),
    ];

    public InputLog(string scene, ulong seed, IEnumerable<TickInput> inputs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scene);
        if (scene.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException($"Scene name '{scene}' must not contain whitespace.", nameof(scene));
        }

        Scene = scene;
        Seed = seed;
        Inputs = [.. inputs];
    }

    public string Scene { get; }

    public ulong Seed { get; }

    /// <summary>One entry per tick; index i is the input of tick i.</summary>
    public IReadOnlyList<TickInput> Inputs { get; }

    public static InputLog Parse(TextReader reader)
    {
        var lineNumber = 0;
        string? Next()
        {
            string? line;
            do
            {
                line = reader.ReadLine();
                lineNumber++;
            }
            while (line is not null && (line.Trim().Length == 0 || line.TrimStart().StartsWith('#')));

            return line?.Trim();
        }

        FormatException Error(string message) => new($"Input log line {lineNumber}: {message}");

        var header = Next();
        if (header != Header && header != HeaderV1)
        {
            throw Error($"expected '{Header}' or '{HeaderV1}'.");
        }

        var fields = header == Header ? 7 : 6;

        var scene = Field(Next(), "scene") ?? throw Error("expected 'scene <name>'.");
        var seedText = Field(Next(), "seed") ?? throw Error("expected 'seed <n>'.");
        if (!ulong.TryParse(seedText, NumberStyles.None, CultureInfo.InvariantCulture, out var seed))
        {
            throw Error($"seed '{seedText}' must be a non-negative integer.");
        }

        var inputs = new List<TickInput>();
        for (var line = Next(); line is not null; line = Next())
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != fields)
            {
                throw Error(fields == 7 ? "expected 'ticks moveX moveY pointerX pointerY actions aim'." : "expected 'ticks moveX moveY pointerX pointerY actions'.");
            }

            var count = Int(parts[0], 1, int.MaxValue, "ticks");
            var input = new TickInput(
                (sbyte)Int(parts[1], -TickInput.MoveMax, TickInput.MoveMax, "moveX"),
                (sbyte)Int(parts[2], -TickInput.MoveMax, TickInput.MoveMax, "moveY"),
                (short)Int(parts[3], short.MinValue, short.MaxValue, "pointerX"),
                (short)Int(parts[4], short.MinValue, short.MaxValue, "pointerY"),
                Actions(parts[5]),
                (short)(fields == 7 ? Int(parts[6], 0, Turns.Whole - 1, "aim") : 0));
            inputs.AddRange(Enumerable.Repeat(input, count));
        }

        return new InputLog(scene, seed, inputs);

        int Int(string text, int min, int max, string name) =>
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
                && value >= min && value <= max
                ? value
                : throw Error($"{name} '{text}' must be an integer in [{min}, {max}].");

        InputActions Actions(string text)
        {
            if (text == "-")
            {
                return InputActions.None;
            }

            var result = InputActions.None;
            foreach (var name in text.Split('+'))
            {
                var index = Array.FindIndex(ActionNames, a => a.Name == name);
                result |= index >= 0
                    ? ActionNames[index].Action
                    : throw Error($"unknown action '{name}'. Known: {string.Join(", ", ActionNames.Select(a => a.Name))}.");
            }

            return result;
        }
    }

    public static InputLog Parse(string text)
    {
        using var reader = new StringReader(text);
        return Parse(reader);
    }

    public void Write(TextWriter writer)
    {
        writer.WriteLine(Header);
        writer.WriteLine($"scene {Scene}");
        writer.WriteLine(string.Create(CultureInfo.InvariantCulture, $"seed {Seed}"));
        writer.WriteLine("# ticks moveX moveY pointerX pointerY actions aim");
        for (var i = 0; i < Inputs.Count;)
        {
            var input = Inputs[i];
            var run = 1;
            while (i + run < Inputs.Count && Inputs[i + run] == input)
            {
                run++;
            }

            writer.WriteLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{run} {input.MoveX} {input.MoveY} {input.PointerX} {input.PointerY} {Format(input.Actions)} {input.Aim}"));
            i += run;
        }
    }

    public override string ToString()
    {
        using var writer = new StringWriter(CultureInfo.InvariantCulture) { NewLine = "\n" };
        Write(writer);
        return writer.ToString();
    }

    private static string Format(InputActions actions)
    {
        var names = ActionNames.Where(a => (actions & a.Action) != 0).Select(a => a.Name).ToArray();
        return names.Length == 0 ? "-" : string.Join('+', names);
    }

    private static string? Field(string? line, string name) =>
        line is not null && line.StartsWith(name + " ", StringComparison.Ordinal) && line.Length > name.Length + 1
            ? line[(name.Length + 1)..].Trim()
            : null;
}
