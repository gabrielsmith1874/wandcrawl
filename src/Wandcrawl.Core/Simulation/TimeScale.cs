namespace Wandcrawl.Core.Simulation;

/// <summary>
/// How many ticks run per real 60 Hz frame, in percent. Slowed time runs fewer ticks; every tick
/// is still a full, identical step (ADR 0006), so simulation code never scales by time.
/// </summary>
public readonly record struct TimeScale
{
    public const int FullPercent = 100;

    public TimeScale(int percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(percent);
        Percent = percent;
    }

    public static TimeScale Normal => new(FullPercent);

    /// <summary>Slow motion: one tick every four frames.</summary>
    public static TimeScale Slowed => new(25);

    public static TimeScale Paused => new(0);

    public int Percent { get; }

    public override string ToString() => $"{Percent}%";
}
