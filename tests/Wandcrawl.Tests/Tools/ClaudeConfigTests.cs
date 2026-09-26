using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Wandcrawl.Tests.Harness;

namespace Wandcrawl.Tests.Tools;

/// <summary>The Claude config in the repo is real: what AGENTS.md lists exists, and the edit guard blocks generated output.</summary>
public partial class ClaudeConfigTests
{
    private static readonly string Claude = Path.Combine(RepoPaths.Root, ".claude");

    public static TheoryData<string> Blocked =>
    [
        "artifacts/bake/atlas.png",
        "artifacts/render/frame.png",
        "src/Wandcrawl.Core/obj/Debug/x.cs",
        "src/Wandcrawl.Tools/bin/Release/x.dll",
        "tests/Snapshots/Golden/room-seed1-t120.png",
        "TestResults/run.trx",
    ];

    public static TheoryData<string> Allowed =>
    [
        "src/Wandcrawl.Core/Scenes/RoomScene.cs",
        "docs/design/vision.md",
        "tests/Wandcrawl.Tests/Core/GoldenTests.cs",
        "src/Wandcrawl.Art/Scripts/UiScripts.cs",
    ];

    [Fact]
    public void Every_agent_and_skill_is_listed_in_agents_md_and_named_after_its_file()
    {
        var agentsMd = File.ReadAllText(Path.Combine(RepoPaths.Root, "AGENTS.md"));
        var agents = Directory.GetFiles(Path.Combine(Claude, "agents"), "*.md").Select(f => (Name: Path.GetFileNameWithoutExtension(f), File: f));
        var skills = Directory.GetDirectories(Path.Combine(Claude, "skills")).Select(d => (Name: Path.GetFileName(d), File: Path.Combine(d, "SKILL.md")));

        Assert.All(agents.Concat(skills), entry =>
        {
            Assert.True(File.Exists(entry.File), $"{entry.File} is missing");
            Assert.Equal(entry.Name, FrontmatterName().Match(File.ReadAllText(entry.File)).Groups[1].Value.Trim());
            Assert.Contains($"`{entry.Name}`", agentsMd, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Every_hook_command_runs_a_script_that_exists()
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(Claude, "settings.json")));
        var commands = settings.RootElement.GetProperty("hooks").EnumerateObject()
            .SelectMany(e => e.Value.EnumerateArray())
            .SelectMany(m => m.GetProperty("hooks").EnumerateArray())
            .Select(h => h.GetProperty("command").GetString()!)
            .ToList();

        Assert.NotEmpty(commands);
        Assert.All(commands, command =>
        {
            var script = HookScript().Match(command);
            Assert.True(script.Success, $"'{command}' runs no script in .claude/hooks");
            Assert.True(File.Exists(Path.Combine(Claude, "hooks", script.Groups[1].Value)), command);
        });
    }

    [Theory]
    [MemberData(nameof(Blocked))]
    public void The_edit_guard_blocks_baked_build_and_golden_output(string path)
    {
        Assert.Equal(2, Guard(Path.Combine(RepoPaths.Root, path)));
        Assert.Equal(2, Guard(path));
    }

    [Theory]
    [MemberData(nameof(Allowed))]
    public void The_edit_guard_allows_source_and_docs(string path)
    {
        Assert.Equal(0, Guard(Path.Combine(RepoPaths.Root, path)));
    }

    [Fact]
    public void The_edit_guard_ignores_files_outside_the_repo()
    {
        Assert.Equal(0, Guard(Path.Combine(Path.GetTempPath(), "artifacts", "x.png")));
    }

    /// <summary>Runs the PreToolUse guard on a Write of <paramref name="path"/> and returns its exit code.</summary>
    private static int Guard(string path)
    {
        var bash = FindBash();
        if (bash is null)
        {
            Assert.Skip("No POSIX bash found to run the hook scripts.");
        }

        var input = JsonSerializer.Serialize(new { tool_name = "Write", tool_input = new { file_path = path, content = "x" } });
        var start = new ProcessStartInfo(bash, [Path.Combine(Claude, "hooks", "guard-generated.sh")])
        {
            RedirectStandardInput = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            WorkingDirectory = RepoPaths.Root,
        };
        start.Environment["CLAUDE_PROJECT_DIR"] = RepoPaths.Root;
        using var process = Process.Start(start)!;
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        process.StandardOutput.ReadToEnd();
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode;
    }

    // On Windows only Git's bash will do: bash.exe on the PATH may be WSL, which cannot see this checkout the same way.
    private static string? FindBash()
    {
        if (!OperatingSystem.IsWindows())
        {
            return File.Exists("/bin/bash") ? "/bin/bash" : null;
        }

        var git = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "bin", "bash.exe");
        return File.Exists(git) ? git : null;
    }

    [GeneratedRegex(@"^---\s*\nname:\s*(.+)$", RegexOptions.Multiline)]
    private static partial Regex FrontmatterName();

    [GeneratedRegex(@"\.claude/hooks/([\w-]+\.sh)")]
    private static partial Regex HookScript();
}
