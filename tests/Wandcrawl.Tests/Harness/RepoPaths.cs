namespace Wandcrawl.Tests.Harness;

public static class RepoPaths
{
    public static string Root { get; } = FindRoot();

    public static string Golden => Path.Combine(Root, "tests", "Snapshots", "Golden");

    /// <summary>Received and diff images from failed snapshot tests. Gitignored.</summary>
    public static string SnapshotFailures => Path.Combine(Root, "artifacts", "snapshots");

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Wandcrawl.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root (Wandcrawl.slnx) not found above the test output folder.");
    }
}
