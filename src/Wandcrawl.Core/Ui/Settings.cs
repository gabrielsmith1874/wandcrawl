using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Ui;

/// <summary>The most frames the shell draws per second: the display's refresh rate, a fixed rate, or as many as it can.</summary>
public enum FrameCap
{
    Display,
    Fps60,
    Fps120,
    Fps144,
    Fps240,
    Uncapped,
}

/// <summary>The player's Settings. Presentation only: never hashed, never read by the simulation. Volumes and the shake are percentages, 0 to 100.</summary>
public sealed record Settings
{
    /// <summary>Largest screen scale a Setting may ask for.</summary>
    public const int MaxScreenScale = 6;

    public int MasterVolume { get; init; } = 80;

    public int SfxVolume { get; init; } = 100;

    public int MusicVolume { get; init; } = 60;

    public bool Fullscreen { get; init; }

    /// <summary>The integer scale the world is drawn at, 1 to <see cref="MaxScreenScale"/>, or 0 for the largest that fits.</summary>
    public int ScreenScale { get; init; }

    /// <summary>Whether the optional, cosmetic GPU post is drawn.</summary>
    public bool Post { get; init; } = true;

    public FrameCap FrameCap { get; init; } = FrameCap.Display;

    /// <summary>Whether each frame waits for the display's refresh, so it never tears.</summary>
    public bool Vsync { get; init; } = true;

    /// <summary>How strongly the screen shakes.</summary>
    public int ShakePercent { get; init; } = 100;

    /// <summary>Whether hits and casts flash; off for players sensitive to flashing.</summary>
    public bool Flashes { get; init; } = true;

    /// <summary>How much of the lighting is drawn.</summary>
    public LightingDetail Lighting { get; init; }
}
