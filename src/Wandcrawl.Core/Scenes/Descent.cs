using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Wizard's way down, beat by beat in ticks. In its throne hall it walks up to the Trapdoor's rim as the lid swings
/// up, crouches, hops onto the hole and drops through out of sight, and the view fades to black. Every Floor begins with the Wizard falling in from above
/// onto the middle of its start Room and landing in a squash and a puff of dust. The Wizard is held throughout both.
/// What is drawn is a function of <c>at</c>, the time since the beats began in 1/<see cref="Motion.Full"/> ticks, so
/// frames between ticks move smoothly.
/// </summary>
public static class Descent
{
    // In the throne hall.
    public const int Open = 16;
    public const int Hop = 14;
    public const int Drop = 12;
    public const int Fade = 24;

    /// <summary>Ticks from reaching the Trapdoor to the run.</summary>
    public const int Ticks = Open + Hop + Drop + Fade;

    /// <summary>Cells the hop onto the Trapdoor rises at its height, and the Wizard's feet fall below the roof through it.</summary>
    public const int HopHeight = 10;

    public const int Sunk = 30;

    /// <summary>Rows below the Trapdoor's middle where a Wizard dropping through it stops showing.</summary>
    public const int Rim = 5;

    /// <summary>Cells before the Trapdoor's middle where the Wizard stands to hop.</summary>
    public const int Edge = 8;

    // Entering a Floor.
    public const int Fall = 30;
    public const int Land = 14;
    public const int FadeIn = 12;

    /// <summary>Ticks from the start of a Floor until the Wizard, landed, is free.</summary>
    public const int ArrivalTicks = Fall + Land;

    /// <summary>Cells above the floor the Wizard falls from, out of the top of the view.</summary>
    public const int FallHeight = 190;

    private const int Full = Motion.Full;
    private const int Scale = SpriteBatch.FullScale;

    /// <summary>The Trapdoor's frame: swinging up from shut, then open.</summary>
    public static int Trapdoor(long at) => (int)((SpriteNames.TrapdoorFrames - 1) * Math.Clamp(at, 0, Open * Full) / (Open * Full));

    /// <summary>How far through the hop onto the Trapdoor the Wizard is, out of 256.</summary>
    public static int Hopped(long at) => (int)(256 * Math.Clamp(at - (Open * Full), 0, Hop * Full) / (Hop * Full));

    /// <summary>Cells the Wizard's feet are above the roof in its hop: an arc.</summary>
    public static int HopLift(long at)
    {
        var t = Hopped(at);
        return HopHeight * 4 * t * (256 - t) / (256 * 256);
    }

    /// <summary>Cells below the roof the Wizard's feet have fallen through the Trapdoor, quicker as it goes.</summary>
    public static int Below(long at)
    {
        var t = Math.Clamp(at - ((Open + Hop) * Full), 0, Drop * Full);
        return (int)(Sunk * t * t / ((long)Drop * Full * Drop * Full));
    }

    /// <summary>How dark the view is as the Wizard leaves, 0 to 256.</summary>
    public static int Dark(long at) => (int)(256 * Math.Clamp(at - ((Open + Hop + Drop) * Full), 0, Fade * Full) / (Fade * Full));

    /// <summary>Cells above the floor the Wizard's feet are as it falls into a Floor, quicker as it goes.</summary>
    public static int Lift(long at)
    {
        // Falling from rest: the height left goes as the square of the time left.
        var gone = Math.Clamp(at, 0, Fall * Full);
        const long Whole = (long)Fall * Full * Fall * Full;
        return (int)(FallHeight * (Whole - (gone * gone)) / Whole);
    }

    /// <summary>How dark the view is as a Floor begins, 0 to 256.</summary>
    public static int ArrivalDark(long at) => 256 - (int)(256 * Math.Clamp(at, 0, FadeIn * Full) / (FadeIn * Full));

    /// <summary>The Wizard's stretch as it falls and squash as it lands, across and up, out of <see cref="SpriteBatch.FullScale"/>.</summary>
    public static (int X, int Y) Squash(long at)
    {
        if (at < Fall * Full)
        {
            return (Scale * 7 / 8, Scale * 9 / 8);
        }

        // Held flat for three ticks, springing up past itself, then settling.
        (long At, int X, int Y)[] keys = [(0, Scale * 118 / 100, Scale * 80 / 100), (3, Scale * 118 / 100, Scale * 80 / 100), (8, Scale * 92 / 100, Scale * 110 / 100), (Land, Scale, Scale)];
        return Keyed(at - (Fall * Full), keys);
    }

    /// <summary>How far the Wizard has walked from where it came up to the Trapdoor to the hole's rim, out of 256, as the lid swings up.</summary>
    public static int Approach(long at) => (int)(256 * Math.Clamp(at, 0, Open * Full) / (Open * Full));

    /// <summary>The Wizard's squash through the hop: crouched as it springs, stretched in the air, crouched again as it lands on the hole.</summary>
    public static (int X, int Y) HopSquash(long at)
    {
        (long At, int X, int Y)[] keys =
        [
            (Open - 3, Scale, Scale), (Open, Scale * 112 / 100, Scale * 82 / 100), (Open + 3, Scale * 90 / 100, Scale * 115 / 100),
            (Open + Hop - 2, Scale * 95 / 100, Scale * 108 / 100), (Open + Hop, Scale * 110 / 100, Scale * 86 / 100), (Open + Hop + 3, Scale, Scale),
        ];
        return Keyed(at, keys);
    }

    /// <summary>A scale between key ticks, eased straight: before the first key, the first; after the last, the last.</summary>
    private static (int X, int Y) Keyed(long at, (long At, int X, int Y)[] keys)
    {
        for (var i = 1; i < keys.Length; i++)
        {
            var (from, to) = (keys[i - 1], keys[i]);
            if (at < to.At * Full)
            {
                var span = Math.Max(1, (to.At - from.At) * Full);
                var t = Math.Clamp(at - (from.At * Full), 0, span);
                return (from.X + (int)((to.X - from.X) * t / span), from.Y + (int)((to.Y - from.Y) * t / span));
            }
        }

        return (keys[^1].X, keys[^1].Y);
    }
}
