using System.Globalization;

namespace Wandcrawl.Tools;

/// <summary>Parses <c>--name value</c> pairs. Every flag takes exactly one value.</summary>
public sealed class CliArgs
{
    private readonly Dictionary<string, string> _values = new(StringComparer.Ordinal);

    private CliArgs()
    {
    }

    public static CliArgs Parse(IReadOnlyList<string> args, params string[] allowed)
    {
        var result = new CliArgs();
        for (var i = 0; i < args.Count; i += 2)
        {
            var flag = args[i];
            if (!flag.StartsWith("--", StringComparison.Ordinal) || !allowed.Contains(flag[2..]))
            {
                throw new UsageException($"Unknown argument '{flag}'.");
            }

            if (i + 1 >= args.Count)
            {
                throw new UsageException($"Missing value for '{flag}'.");
            }

            if (!result._values.TryAdd(flag[2..], args[i + 1]))
            {
                throw new UsageException($"'{flag}' given more than once.");
            }
        }

        return result;
    }

    public string? Optional(string name) => _values.GetValueOrDefault(name);

    public string Required(string name) =>
        Optional(name) ?? throw new UsageException($"Missing required '--{name}'.");

    public ulong RequiredUInt64(string name) =>
        ulong.TryParse(Required(name), NumberStyles.None, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new UsageException($"'--{name}' must be a non-negative integer.");

    public int OptionalInt(string name, int fallback, int min)
    {
        var text = Optional(name);
        if (text is null)
        {
            return fallback;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= min
            ? value
            : throw new UsageException($"'--{name}' must be an integer >= {min}.");
    }
}
