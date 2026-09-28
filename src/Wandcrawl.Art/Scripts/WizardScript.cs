using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Art.Scripts;

/// <summary>
/// The Wizard's frame (size and pivot), its <see cref="Gait"/>, the rim light
/// and outline, the hit flash and the marker ring, run over its look (<see cref="DreadlordScript"/>).
/// The Wizard faces down, up and to the side (left mirrors it at draw time), with two idle and four
/// walk frames each. Every frame shares one size and pivot.
/// </summary>
internal static class WizardScript
{
    public const int Width = 17;
    public const int Height = 23;

    // The pivot sits between the feet.
    public const int PivotX = 8;
    public const int PivotY = 21;

    public const double Center = PivotX + 0.5;

    public static IEnumerable<Sprite> Draw()
    {
        foreach (var facing in Enum.GetValues<WizardFacing>())
        {
            for (var f = 0; f < SpriteNames.WizardIdleFrames + SpriteNames.WizardWalkFrames; f++)
            {
                var walking = f >= SpriteNames.WizardIdleFrames;
                var frame = walking ? f - SpriteNames.WizardIdleFrames : f;
                foreach (var sprite in Finished(SpriteNames.Wizard(facing, walking, frame), DreadlordScript.Pose(facing, new Gait(walking, frame))))
                {
                    yield return sprite;
                }
            }
        }

        foreach (var waking in (bool[])[false, true])
        {
            var fallen = DreadlordScript.Fallen(waking);
            fallen.Rim(0.35);
            fallen.Outline(Palette.Outline);
            yield return new Sprite(waking ? SpriteNames.WizardWaking : SpriteNames.WizardFallen, fallen, 14, 12);
        }

        var kneeling = DreadlordScript.Kneeling();
        kneeling.Rim(0.35);
        kneeling.Outline(Palette.Outline);
        yield return new Sprite(SpriteNames.WizardKneeling, kneeling, PivotX, PivotY);

        // The view queues the marker two Cells behind the feet, so its pivot is two rows above its middle.
        yield return new Sprite(SpriteNames.WizardMarker, Marker(), 9, 1);
    }

    /// <summary>A Wizard frame rim lit and outlined, and its hit flash.</summary>
    private static IEnumerable<Sprite> Finished(string name, Canvas c)
    {
        c.Rim(0.35);
        c.Outline(Palette.Outline);
        yield return new Sprite(name, c, PivotX, PivotY);
        yield return new Sprite(name + "-hit", c.Flash(Palette.Outline), PivotX, PivotY);
    }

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
/// Idle: frame 1 breathes out, swaying loose parts a pixel.
/// </summary>
internal readonly record struct Gait(bool Walking, int Frame)
{
    public int Bob => Walking && Frame % 2 == 1 ? -1 : 0;

    /// <summary>Which foot leads: 1 the right, -1 the left, 0 passing or standing.</summary>
    public int Stride => !Walking ? 0 : Frame == 0 ? 1 : Frame == 2 ? -1 : 0;

    public int Sway => !Walking && Frame == 1 ? 1 : 0;

    /// <summary>A quarter turn per frame through the walk, and the first or third quarter while idle, for things that circle or crackle.</summary>
    public int Phase => Walking ? Frame : Frame * 2;
}
