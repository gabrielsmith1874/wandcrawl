namespace Wandcrawl.Tools;

/// <summary>Bad command-line input. Reported with usage text and exit code 2.</summary>
public sealed class UsageException(string message) : Exception(message);
