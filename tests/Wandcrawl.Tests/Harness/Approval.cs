namespace Wandcrawl.Tests.Harness;

/// <summary>
/// Set WANDCRAWL_APPROVE=1 to write the current output as the new golden instead of comparing.
/// Only do this after inspecting the received and diff images, and commit the goldens with a reason.
/// </summary>
public static class Approval
{
    public const string Variable = "WANDCRAWL_APPROVE";

    public static bool Enabled => Environment.GetEnvironmentVariable(Variable) == "1";

    public static string Hint => $"If the change is intended, rerun with {Variable}=1 and commit the updated golden.";
}
