using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Wizard's frame (size, pivot, where the focus is held), its <see cref="Gait"/>, the rim light
/// and outline, the hit flash and the marker ring, run over its look (<see cref="EmberwrightScript"/>).
/// The Wizard faces down, up and to the side (left mirrors it at draw time), with two idle and four
/// walk frames each, and a Dodge Roll's frames: curled into a ball turning a quarter a frame, then
/// squashed wide as it lands. Every frame shares one size and pivot.
/// </summary>
internal static class WizardScript
{
    public const int Width = 17;
    public const int Height = 23;

    // The pivot sits between the feet.
    public const int PivotX = 8;
    public const int PivotY = 21;

    /// <summary>The held focus, the staff's head, sits 5 right of the pivot and 12 above it, where the scenes put its light.</summary>
    public const int FocusX = PivotX + 5;
    public const int FocusY = PivotY - 12;

    public const double Center = PivotX + 0.5;

    public static IEnumerable<Sprite> Draw()
    {
        foreach (var facing in Enum.GetValues<WizardFacing>())
        {
            for (var f = 0; f < SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames; f++)
            {
                var walking = f >= SpriteNames.WizardIdleFrames;
                var frame = walking ? f - SpriteNames.WizardIdleFrames : f;
                foreach (var sprite in Finished(SpriteNames.Wizard(facing, walking, frame), EmberwrightScript.Pose(facing, new Gait(walking, frame))))
                {
                    yield return sprite;
                }
            }
        }

        // The ball and the landing sit on the feet row, with a pixel spare round them for the outline.
        var side = EmberwrightScript.Pose(WizardFacing.Side, new Gait(false, 0));
        for (var r = 0; r < SpriteNames.WizardRollFrames; r++)
        {
            foreach (var sprite in Finished(SpriteNames.WizardRoll(r), Ball(side.Fitted(PivotX - 6, PivotY - 12, 13, 13, r))))
            {
                yield return sprite;
            }
        }

        foreach (var sprite in Finished(SpriteNames.WizardLand, side.Fitted(1, PivotY - 15, Width - 2, 16)))
        {
            yield return sprite;
        }

        // The view queues the marker two Cells behind the feet, so its pivot is two rows above its middle.
        yield return new Sprite(SpriteNames.WizardMarker, Marker(), 9, 1);
    }

    /// <summary>Rounds off the corners of the curled Wizard, a 13-pixel box standing on the feet row.</summary>
    private static Canvas Ball(Canvas c)
    {
        for (var y = PivotY - 12; y <= PivotY; y++)
        {
            for (var x = PivotX - 6; x <= PivotX + 6; x++)
            {
                var (dx, dy) = (x - PivotX, y - (PivotY - 6));
                if ((dx * dx) + (dy * dy) > 44)
                {
                    c.Erase(x, y);
                }
            }
        }

        return c;
    }

    /// <summary>A Wizard frame rim lit and outlined, and its hit flash.</summary>
    private static IEnumerable<Sprite> Finished(string name, Canvas c)
    {
        c.Rim(0.35);
        c.Outline(Palette.Outline);
        yield return new Sprite(name, c, PivotX, PivotY);
        yield return new Sprite(name + "-hit", c.Flash(Palette.Outline), PivotX, PivotY);
    }

    /// <summary>A glowing focus: a lit ball kept bright even in its shadow, brighter by <paramref name="glow"/>.</summary>
    public static void Glow(Canvas c, double x, double y, double radius, Ramp ramp, double glow) =>
        c.Ball(x, y, radius, radius, ramp, ambient: 0.55, bias: 0.25 + glow);

    /// <summary>A gold ring on the ground: solid in front, dim and dotted behind the Wizard.</summary>
    private static Canvas Marker()
    {
        var c = new Canvas(19, 7);
        for (var y = 0; y < c.Height; y++)
        {
            for (var x = 0; x < c.Width; x++)
            {
                var nx = (x + 0.5 - 9.5) / 9.0;
                var ny = (y + 0.5 - 3.5) / 3.4;
                var d = (nx * nx) + (ny * ny);
                var front = ny > 0.2;
                if (d is >= 0.6 and <= 1.0 && (front || (x + y) % 2 == 0))
                {
                    c.Set(x, y, !front ? Palette.Gold[1] : d > 0.85 ? Palette.Gold[2] : Palette.Gold[3]);
                }
            }
        }

        return c;
    }
}

/// <summary>
/// One frame's step. Walk: frames 0 and 2 plant a foot, 1 and 3 pass with the body a pixel higher.
/// Idle: frame 1 breathes out, swaying loose parts a pixel and brightening the focus.
/// </summary>
internal readonly record struct Gait(bool Walking, int Frame)
{
    public int Bob => Walking && Frame % 2 == 1 ? -1 : 0;

    /// <summary>Which foot leads: 1 the right, -1 the left, 0 passing or standing.</summary>
    public int Stride => !Walking ? 0 : Frame == 0 ? 1 : Frame == 2 ? -1 : 0;

    public int Sway => !Walking && Frame == 1 ? 1 : 0;

    public double Glow => Sway * 0.12;

    /// <summary>A quarter turn per frame through the walk, and the first or third quarter while idle, for things that circle or crackle.</summary>
    public int Phase => Walking ? Frame : Frame * 2;
}
