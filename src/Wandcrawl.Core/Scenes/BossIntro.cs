using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The beats of a Boss Intro, played over a Boss's rise and counted in the ticks <c>left</c> of it, so
/// a rise of any length ends the same way. Over the first <see cref="Lead"/> ticks the bars slide in and
/// the view settles on the Room; a Boss that descends then drops on its thread until it snaps at
/// <see cref="Snap"/>, lands at <see cref="Land"/> and roars at <see cref="Roar"/>; its name shows from
/// <see cref="Title"/> and fades just before the last <see cref="Outro"/>, over which the bars slide out
/// and the Health bar fills. A skip jumps to the tick before <see cref="Land"/>. Presentation only, but for the
/// skip's tick, which the simulation keeps.
/// </summary>
internal static class BossIntro
{
    public const int Lead = 30;
    public const int Snap = 80;
    public const int Land = 70;
    public const int Roar = 62;
    public const int Title = 130;
    public const int Outro = 25;

    /// <summary>Rows of each letterbox bar at full.</summary>
    public const int Bars = 24;

    /// <summary>How high a descending Boss hangs at the start of its drop, in Cells: above the top of the view.</summary>
    public const int DropHeight = 200;

    // How high it hangs when its thread snaps.
    private const int SnapHeight = 30;

    /// <summary>
    /// How far in the intro is, out of 256, drawn <paramref name="blend"/>/<see cref="Motion.Full"/> of the
    /// way from the tick before to the latest: easing in over the <see cref="Lead"/>, out over the <see cref="Outro"/>.
    /// </summary>
    public static int Shown(int rise, int left, int blend = Motion.Full)
    {
        long at = ((long)left * Motion.Full) + Motion.Full - blend, whole = (long)rise * Motion.Full;
        return (int)Math.Clamp(Math.Min((whole - at) * 256 / (Lead * Motion.Full), at * 256 / (Outro * Motion.Full)), 0, 256);
    }

    /// <summary>How high above its ground a descending Boss hangs with <paramref name="left"/> ticks of a rise of <paramref name="rise"/> left, in Cells.</summary>
    public static int Height(int rise, int left)
    {
        var elapsed = rise - left;
        if (elapsed <= Lead)
        {
            return DropHeight;
        }

        if (left > Snap)
        {
            // Lowered slowly, slower still as it nears the ground.
            long span = Math.Max(1, rise - Lead - Snap), rest = left - Snap;
            return SnapHeight + (int)((DropHeight - SnapHeight) * rest * rest / (span * span));
        }

        if (left > Land)
        {
            // Falls the last stretch, faster and faster.
            long fell = Snap - left, span = Snap - Land;
            return SnapHeight - (int)(SnapHeight * fell * fell / (span * span));
        }

        return 0;
    }

    /// <summary>How high a descending Boss hangs drawn <paramref name="blend"/>/<see cref="Motion.Full"/> of the way from the tick before to the latest, in Cells.</summary>
    public static int Height(int rise, int left, int blend)
    {
        var before = Height(rise, left + 1);
        return before + ((Height(rise, left) - before) * blend / Motion.Full);
    }

    /// <summary>How opaque the Boss's name is, out of 256: fading in from <see cref="Title"/>, and out just before the <see cref="Outro"/>, so it is gone as the Health bar fills.</summary>
    public static int TitleShown(int left) => Math.Clamp(Math.Min((Title - left) * 256 / TitleFade, (left - Outro) * 256 / TitleFade), 0, 256);

    // Ticks the name takes to fade in or out.
    private const int TitleFade = 15;
}
