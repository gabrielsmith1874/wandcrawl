using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// The light of something that bursts or strikes: it flares in a tick, then fades like a cooling
/// fireball, fast at first and slower toward its end, its color running from white hot to its
/// own ember as it cools. Presentation only, worked out from its age alone.
/// </summary>
public static class LightFlash
{
    // The share of its life a flash takes to flare, and how fast it fades after.
    private const int RiseShare = 12;
    private const int Fade = 6;

    /// <summary>Strength out of 256 of a flash of <paramref name="peak"/> at <paramref name="age"/> of <paramref name="life"/> (any unit), none once its life is over.</summary>
    public static int Strength(long age, long life, int peak)
    {
        if (age < 0 || age >= life || life <= 0)
        {
            return 0;
        }

        var rise = Math.Max(1, life / RiseShare);
        if (age < rise)
        {
            return (int)(peak * (age + 1) / (rise + 1));
        }

        // An inverse square in the time since the flare, closed to nothing at the end of its life.
        var t = (double)(age - rise) / (life - rise);
        var fall = 1 / (1 + (Fade * t));
        return (int)(peak * fall * fall * (1 - t));
    }

    /// <summary>The color of a flash at <paramref name="age"/> of <paramref name="life"/>: white hot at first, then <paramref name="color"/>, then its darker ember.</summary>
    public static Rgba32 Color(long age, long life, Rgba32 color)
    {
        var t = life <= 0 ? 256 : (int)Math.Clamp(age * 256 / life, 0, 256);
        var hot = Rgba32.Lerp(Rgba32.White, color, Math.Min(256, t * 4));
        return Rgba32.Lerp(hot, Rgba32.Lerp(color, Rgba32.Black, 110), Math.Max(0, (t - 64) * 256 / 192));
    }
}
