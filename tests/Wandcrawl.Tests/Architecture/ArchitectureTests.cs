using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NetArchTest.Rules;
using Wandcrawl.Art.Output;
using Wandcrawl.Core.Raster;
using Wandcrawl.Tests.Harness;
using Wandcrawl.Tools;

namespace Wandcrawl.Tests.Architecture;

/// <summary>
/// Layering and dependency rules from AGENTS.md. Changing an allow-list here is an architecture
/// change and needs an accepted ADR (ADR 0004).
/// </summary>
public partial class ArchitectureTests
{
    private static readonly Assembly Core = typeof(Framebuffer).Assembly;
    private static readonly Assembly Art = typeof(PngFile).Assembly;
    private static readonly Assembly ToolsAssembly = typeof(RenderCommand).Assembly;

    public static TheoryData<string, string[], string[]> AllowedReferences => new()
    {
        { "src/Wandcrawl.Core", [], ["Arch", "Microsoft.CodeAnalysis.BannedApiAnalyzers"] },
        { "src/Wandcrawl.Art", ["Wandcrawl.Core"], ["StbImageSharp", "StbImageWriteSharp", "Microsoft.CodeAnalysis.BannedApiAnalyzers"] },
        { "src/Wandcrawl.Game", ["Wandcrawl.Core", "Wandcrawl.Art"], ["MonoGame.Framework.DesktopGL"] },
        { "src/Wandcrawl.Tools", ["Wandcrawl.Core", "Wandcrawl.Art"], [] },
    };

    public static TheoryData<string> ProjectFolders =>
        [.. Directory.GetDirectories(Path.Combine(RepoPaths.Root, "src"))
            .Concat(Directory.GetDirectories(Path.Combine(RepoPaths.Root, "tests")))
            .Where(d => Directory.EnumerateFiles(d, "*.csproj").Any())
            .Select(d => Path.GetRelativePath(RepoPaths.Root, d).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)];

    [Fact]
    public void Core_never_references_MonoGame_or_outer_projects()
    {
        AssertNoDependency(Core, "Microsoft.Xna", "MonoGame", "Wandcrawl.Art", "Wandcrawl.Game", "Wandcrawl.Tools");
        Assert.DoesNotContain(
            Core.GetReferencedAssemblies(),
            a => a.Name!.StartsWith("MonoGame", StringComparison.Ordinal));
    }

    [Fact]
    public void Art_depends_only_inward()
    {
        AssertNoDependency(Art, "Microsoft.Xna", "MonoGame", "Wandcrawl.Game", "Wandcrawl.Tools");
    }

    [Fact]
    public void Tools_never_reference_MonoGame_or_the_shell()
    {
        AssertNoDependency(ToolsAssembly, "Microsoft.Xna", "MonoGame", "Wandcrawl.Game");
    }

    [Theory]
    [MemberData(nameof(AllowedReferences))]
    public void Projects_declare_only_allowed_references(string folder, string[] projects, string[] packages)
    {
        var csproj = LoadProject(folder);
        var declaredProjects = csproj.Descendants("ProjectReference")
            .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value));
        var declaredPackages = csproj.Descendants("PackageReference").Select(e => e.Attribute("Include")!.Value);

        Assert.Empty(declaredProjects.Except(projects));
        Assert.Empty(declaredPackages.Except(packages));
    }

    // ADR 0002: every machine runs the same runtime and JIT, so nothing rolls forward onto another.
    [Theory]
    [MemberData(nameof(ProjectFolders))]
    public void Projects_never_roll_forward_to_another_runtime(string folder)
    {
        Assert.Empty(LoadProject(folder).Descendants("RollForward"));
    }

    [Theory]
    [InlineData("src/Wandcrawl.Core")]
    [InlineData("src/Wandcrawl.Art")]
    public void Deterministic_projects_apply_the_banned_api_list(string folder)
    {
        var csproj = LoadProject(folder);

        Assert.Contains(csproj.Descendants("PackageReference"), e => e.Attribute("Include")?.Value == "Microsoft.CodeAnalysis.BannedApiAnalyzers");
        Assert.Contains(csproj.Descendants("AdditionalFiles"), e => e.Attribute("Include")!.Value.EndsWith("BannedSymbols.txt", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("T:System.Random")]
    [InlineData("P:System.DateTime.Now")]
    [InlineData("P:System.DateTime.UtcNow")]
    [InlineData("P:System.Environment.TickCount")]
    [InlineData("P:System.Environment.TickCount64")]
    [InlineData("T:System.Diagnostics.Stopwatch")]
    [InlineData("T:System.Threading.Tasks.Parallel")]
    [InlineData("M:System.Threading.Tasks.Task.Run(System.Action)")]
    [InlineData("M:System.Guid.NewGuid")]
    [InlineData("T:System.HashCode")]
    public void Banned_api_list_keeps_the_determinism_bans(string symbol)
    {
        var banned = File.ReadAllLines(Path.Combine(RepoPaths.Root, "BannedSymbols.txt")).Select(l => l.Split(';')[0]);

        Assert.Contains(symbol, banned);
    }

    // Math.Sqrt is correctly rounded everywhere; trigonometric and exponential calls go to the
    // platform libm and may differ across operating systems, which would change the baked atlas,
    // headless renders and the State Hash. Only Audio and Rendering, which feed neither, may call it.
    [Fact]
    public void Art_scripts_and_core_use_no_platform_math()
    {
        var calls = Sources("src/Wandcrawl.Art/Scripts")
            .Concat(Sources("src/Wandcrawl.Core").Where(s => !s.Path.StartsWith("src/Wandcrawl.Core/Audio/", StringComparison.Ordinal)
                && !s.Path.StartsWith("src/Wandcrawl.Core/Rendering/", StringComparison.Ordinal)))
            .SelectMany(s => PlatformMath().Matches(VocabCheck.CodeOnly(s.Text)).Select(m => $"{s.Path}: {m.Value}"))
            .ToList();

        Assert.Empty(calls);
    }

    // ADR 0002: no floating point where the simulation, or hit-testing on ticks, computes state,
    // so every machine agrees bit for bit and mod authors get a rule a test can check.
    [Fact]
    public void Simulation_uses_no_floating_point()
    {
        var found = Sources("src/Wandcrawl.Core")
            .Where(s => IsSimulation(s.Path))
            .SelectMany(s => FloatingPoint().Matches(VocabCheck.CodeOnly(s.Text)).Select(m => $"{s.Path}: {m.Value}"))
            .Distinct()
            .ToList();

        Assert.True(found.Count == 0, "Floating point in simulation code:\n" + string.Join('\n', found));
    }

    private static readonly string[] SimulationFolders =
        ["Determinism", "Enemies", "Entities", "Floors", "Generation", "Materials", "Mods", "Movement", "Simulation", "Ui", "Wands"];

    // Compute nothing that feeds state (ADR 0002), so they may keep floats.
    private static readonly string[] PresentationFolders = ["Audio", "Raster", "Rendering"];

    // A new Core folder must be put on one side, so simulation code cannot slip out of the float ban unnoticed.
    [Fact]
    public void Every_core_folder_is_simulation_presentation_or_scenes()
    {
        var core = Path.Combine(RepoPaths.Root, "src/Wandcrawl.Core");
        var unsorted = Directory.GetDirectories(core).Select(d => Path.GetFileName(d))
            .Where(f => f is not ("bin" or "obj" or "Scenes") && !f.StartsWith('.') && !SimulationFolders.Contains(f) && !PresentationFolders.Contains(f))
            .Concat(Directory.GetFiles(core, "*.cs").Select(f => Path.GetFileName(f)))
            .ToList();

        Assert.True(unsorted.Count == 0, "Core folders or files neither simulation nor presentation:\n" + string.Join('\n', unsorted));
    }

    // Scenes run on ticks, apart from the views, which only draw.
    private static bool IsSimulation(string path)
    {
        var relative = path["src/Wandcrawl.Core/".Length..];
        var folder = relative.Split('/')[0];
        var name = Path.GetFileName(relative);
        return SimulationFolders.Contains(folder)
            || (folder == "Scenes" && !name.EndsWith("View.cs", StringComparison.Ordinal));
    }

    private static IEnumerable<(string Path, string Text)> Sources(string folder) =>
        Directory.EnumerateFiles(Path.Combine(RepoPaths.Root, folder), "*.cs", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(RepoPaths.Root, f).Replace('\\', '/'))
            .Where(p => !p.Contains("/bin/", StringComparison.Ordinal) && !p.Contains("/obj/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .Select(p => (p, File.ReadAllText(Path.Combine(RepoPaths.Root, p))));

    [Theory]
    [MemberData(nameof(ProjectFolders))]
    public void Every_project_has_a_readme(string folder)
    {
        Assert.True(File.Exists(Path.Combine(RepoPaths.Root, folder, "README.md")), $"{folder} has no README.md");
    }

    [Theory]
    [MemberData(nameof(ProjectFolders))]
    public void Namespaces_match_folders(string folder)
    {
        var root = Path.Combine(RepoPaths.Root, folder);
        var rootNamespace = Path.GetFileName(root);
        var mismatches = new List<string>();
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(root, file).Replace('\\', '/');
            if (relative.StartsWith("bin/", StringComparison.Ordinal) || relative.StartsWith("obj/", StringComparison.Ordinal))
            {
                continue;
            }

            var declared = NamespaceDeclaration().Match(File.ReadAllText(file));
            if (!declared.Success)
            {
                continue; // top-level Program.cs
            }

            var directory = Path.GetDirectoryName(relative)!.Replace('/', '.').Replace('\\', '.');
            var expected = directory.Length == 0 ? rootNamespace : $"{rootNamespace}.{directory}";
            if (declared.Groups[1].Value != expected)
            {
                mismatches.Add($"{relative}: namespace {declared.Groups[1].Value}, expected {expected}");
            }
        }

        Assert.Empty(mismatches);
    }

    private static void AssertNoDependency(Assembly assembly, params string[] forbidden)
    {
        var result = Types.InAssembly(assembly).ShouldNot().HaveDependencyOnAny(forbidden).GetResult();

        Assert.True(
            result.IsSuccessful,
            $"{assembly.GetName().Name} types depend on {string.Join(", ", forbidden)}: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }

    private static XDocument LoadProject(string folder)
    {
        var name = Path.GetFileName(folder);
        return XDocument.Load(Path.Combine(RepoPaths.Root, folder, name + ".csproj"));
    }

    [GeneratedRegex(@"^namespace\s+([\w.]+)\s*;", RegexOptions.Multiline)]
    private static partial Regex NamespaceDeclaration();

    [GeneratedRegex(@"\bMathF?\.(Sin|Cos|Tan|Asin|Acos|Atan|Atan2|Sinh|Cosh|Tanh|SinCos|Exp|Log|Log2|Log10|Pow|Cbrt)\b")]
    private static partial Regex PlatformMath();

    // Floating types and literals, the Math members that take or give them, System.Numerics vectors,
    // Rng.NextFloat and the double Turns, which is for presentation.
    [GeneratedRegex(@"\b(float|double|decimal|MathF|NextFloat|Vector[234]?|Quaternion|Matrix3x2|Matrix4x4)\b|\bMath\.(Sqrt|Round|Floor|Ceiling|Truncate|PI|E|Tau)\b|\bTurns\.(SinCos|Around)\b|\b\d+\.\d+([eE][+-]?\d+)?[fFdDmM]?\b|\b\d+([eE][+-]?\d+)?[fFdDmM]\b")]
    private static partial Regex FloatingPoint();
}
