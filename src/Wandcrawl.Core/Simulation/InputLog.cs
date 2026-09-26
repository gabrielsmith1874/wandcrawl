using System.Globalization;

namespace Wandcrawl.Core.Simulation;

/// <summary>
/// The Tick Input of every tick of a scene run, with the scene and seed it ran from: everything a
/// Replay needs. The text form is run-length encoded, diffable and easy to write by hand:
/// <code>
/// input-log 1
/// scene room
/// seed 1
/// # ticks moveX moveY pointerX pointerY actions
/// 120 127 0 0 0 -
/// 1 0 0 240 135 press+held
/// </code>
/// </summary>
public sealed class InputLog
{
    public const string Header = "input-log 1";

    private static readonly (InputActions Action, string Name)[] ActionNames =
    [
        (InputActions.PointerPressed, "press"),
        (InputActions.PointerReleased, "release"),
        (InputActions.PointerHeld, "held"),
        (InputActions.Confirm, "confirm"),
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

        if (Next() != Header)
        {
            throw Error($"expected '{Header}'.");
        }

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
            if (parts.Length != 6)
            {
                throw Error("expected 'ticks moveX moveY pointerX pointerY actions'.");
            }

            var count = Int(parts[0], 1, int.MaxValue, "ticks");
            var input = new TickInput(
                (sbyte)Int(parts[1], -TickInput.MoveMax, TickInput.MoveMax, "moveX"),
                (sbyte)Int(parts[2], -TickInput.MoveMax, TickInput.MoveMax, "moveY"),
                (short)Int(parts[3], short.MinValue, short.MaxValue, "pointerX"),
                (short)Int(parts[4], short.MinValue, short.MaxValue, "pointerY"),
                Actions(parts[5]));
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
        writer.WriteLine("# ticks moveX moveY pointerX pointerY actions");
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
                $"{run} {input.MoveX} {input.MoveY} {input.PointerX} {input.PointerY} {Format(input.Actions)}"));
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
