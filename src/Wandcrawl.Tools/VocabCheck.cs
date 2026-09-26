using System.Text.RegularExpressions;

namespace Wandcrawl.Tools;

/// <summary>A term CONTEXT.md lists under _Avoid_, split into lowercase words.</summary>
public sealed record AvoidedTerm(string Phrase, string GlossaryTerm, IReadOnlyList<string> Words);

/// <summary>
/// Allows the avoided terms inside <see cref="Words"/> in identifiers that contain those words,
/// optionally only under a path prefix. Other avoided terms in the same identifier still warn.
/// </summary>
public sealed record AllowEntry(string? PathPrefix, IReadOnlyList<string> Words);

public sealed record VocabFinding(string Path, int Line, string Identifier, AvoidedTerm Term)
{
    public override string ToString() =>
        $"{Path}({Line}): warning VOCAB: '{Identifier}' uses avoided term '{Term.Phrase}' (glossary: {Term.GlossaryTerm})";
}

/// <summary>
/// Warns when code identifiers use a term the glossary says to avoid (ADR 0004: warning only).
/// Identifiers are split into words (PascalCase, camelCase, snake_case) and compared whole-word,
/// allowing a plural suffix. Comments and string literals are ignored.
/// </summary>
public static partial class VocabCheck
{
    public const string AllowListPath = "tools/vocab-check/allowlist.txt";

    private static readonly string[] ScannedFolders = ["src", "tests"];

    private static readonly HashSet<string> Keywords =
    [
        .. ("abstract as base bool break byte case catch char checked class const continue decimal default delegate do "
            + "double else enum event explicit extern false finally fixed float for foreach goto if implicit in int "
            + "interface internal is lock long namespace new null object operator out override params private protected "
            + "public readonly ref return sbyte sealed short sizeof stackalloc static string struct switch this throw true "
            + "try typeof uint ulong unchecked unsafe ushort using virtual void volatile while").Split(' '),
    ];

    public static IReadOnlyList<AvoidedTerm> ParseAvoidedTerms(string glossary)
    {
        var terms = new List<AvoidedTerm>();
        var current = "";
        foreach (var line in glossary.Split('\n'))
        {
            var heading = TermHeading().Match(line);
            if (heading.Success)
            {
                current = heading.Groups[1].Value;
                continue;
            }

            if (!line.StartsWith("_Avoid_:", StringComparison.Ordinal))
            {
                continue;
            }

            var list = Parenthetical().Replace(line["_Avoid_:".Length..], "");
            foreach (var phrase in list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var words = phrase.ToLowerInvariant().Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries);
                terms.Add(new AvoidedTerm(phrase, current, words));
            }
        }

        return terms;
    }

    public static IEnumerable<VocabFinding> Scan(
        string path, string source, IReadOnlyList<AvoidedTerm> terms, IReadOnlyList<AllowEntry> allowed)
    {
        var lines = CodeOnly(source).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            foreach (Match id in Identifier().Matches(lines[i]))
            {
                if (Keywords.Contains(id.Value))
                {
                    continue;
                }

                var words = SplitWords(id.Value);
                var term = terms.FirstOrDefault(t => ContainsWords(words, t.Words) && !allowed.Any(a =>
                    (a.PathPrefix is null || path.StartsWith(a.PathPrefix, StringComparison.Ordinal))
                    && ContainsWords(words, a.Words)
                    && ContainsWords(a.Words, t.Words)));
                if (term is not null)
                {
                    yield return new VocabFinding(path, i + 1, id.Value, term);
                }
            }
        }
    }

    /// <summary><paramref name="source"/> with its comments and literals blanked out, its lines kept.</summary>
    public static string CodeOnly(string source) => CommentOrLiteral().Replace(source, m => NotNewline().Replace(m.Value, " "));

    public static IReadOnlyList<string> SplitWords(string identifier) =>
        [.. IdentifierWord().Matches(identifier).Select(m => m.Value.ToLowerInvariant())];

    /// <summary>One entry per line: <c>Identifier</c>, or <c>path/prefix/ Identifier</c> to scope it. <c>#</c> starts a comment.</summary>
    public static IReadOnlyList<AllowEntry> ParseAllowList(string text) =>
        [.. text.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split(' ', 2, StringSplitOptions.TrimEntries))
            .Select(p => p.Length == 2 ? new AllowEntry(p[0], SplitWords(p[1])) : new AllowEntry(null, SplitWords(p[0])))];

    /// <summary>Scans src/ and tests/ under <paramref name="root"/>. Always returns 0: findings are warnings.</summary>
    public static int Run(string root, TextWriter output)
    {
        var terms = ParseAvoidedTerms(File.ReadAllText(Path.Combine(root, "CONTEXT.md")));
        var allowPath = Path.Combine(root, AllowListPath);
        IReadOnlyList<AllowEntry> allowed = File.Exists(allowPath) ? ParseAllowList(File.ReadAllText(allowPath)) : [];
        var annotate = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";

        var files = ScannedFolders
            .Select(d => Path.Combine(root, d))
            .Where(Directory.Exists)
            .SelectMany(d => Directory.EnumerateFiles(d, "*.cs", SearchOption.AllDirectories))
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(f => !f.Contains("/bin/", StringComparison.Ordinal) && !f.Contains("/obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        var count = 0;
        foreach (var file in files)
        {
            foreach (var finding in Scan(file, File.ReadAllText(Path.Combine(root, file)), terms, allowed))
            {
                output.WriteLine(annotate ? $"::warning file={finding.Path},line={finding.Line}::{finding}" : finding.ToString());
                count++;
            }
        }

        output.WriteLine($"vocab-check: {count} warning(s). Rename, or add an entry with a reason to {AllowListPath}.");
        return 0;
    }

    private static bool ContainsWords(IReadOnlyList<string> words, IReadOnlyList<string> term)
    {
        for (var start = 0; start + term.Count <= words.Count; start++)
        {
            var match = true;
            for (var j = 0; j < term.Count && match; j++)
            {
                var word = words[start + j];
                var expected = term[j];
                var last = j == term.Count - 1;
                match = word == expected || (last && (word == expected + "s" || word == expected + "es"));
            }

            if (match)
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex(@"^\*\*(.+?)\*\*:")]
    private static partial Regex TermHeading();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthetical();

    // Raw, verbatim and regular strings, char literals, line and block comments.
    [GeneratedRegex(""""
        """[\s\S]*?"""|@"(?:[^"]|"")*"|"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+'|//[^\n]*|/\*[\s\S]*?\*/
        """")]
    private static partial Regex CommentOrLiteral();

    [GeneratedRegex("[^\n]")]
    private static partial Regex NotNewline();

    [GeneratedRegex(@"\b[A-Za-z_][A-Za-z0-9_]*\b")]
    private static partial Regex Identifier();

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+|[0-9]+")]
    private static partial Regex IdentifierWord();
}
