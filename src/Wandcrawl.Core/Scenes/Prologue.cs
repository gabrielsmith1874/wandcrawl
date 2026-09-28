using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// The Prologue, beat by beat in ticks: the game's opening, played in the Hub before the player takes the Wizard. The
/// view fades in on the Hero stepping up the runner under its title. It charges up the aisle, raises its sword and
/// strikes the Wizard down before its throne: the world holds a moment on the blow, and the Wizard is thrown back to lie
/// at the throne's foot. The Hero drains the fallen Wizard's power, steps before the dais and plunders both hoards at
/// once, gold streaming into it from either side, walks down the aisle to the Trapdoor, hops in and drops out of sight,
/// and the lid slams shut. The view settles back on the throne; alone, the Wizard's eyes relight and it rises under its
/// own title. Where everything is drawn is a function of <c>t</c>, the
/// Prologue's own time in 1/<see cref="Motion.Full"/> ticks (<see cref="Clock"/>), which stands still through the hold
/// on the blow.
/// </summary>
public static class Prologue
{
    // The beats, on the Prologue's own clock.
    public const int Approach = 16;
    public const int Charge = 64;
    public const int Raise = 76;
    public const int Blow = 88;
    public const int Landed = Blow + 8;
    public const int ToWizard = 100;
    public const int Drain = 116;
    public const int ToLoot = Drain + Draining;
    public const int Loot = ToLoot + 14;
    public const int ToTrapdoor = Loot + Looting;
    public const int Down = ToTrapdoor + 90;
    public const int Slam = Down + TrapdoorDrop.Open + TrapdoorDrop.Hop + TrapdoorDrop.Drop + 6;
    public const int Wake = Slam + 60;
    public const int Rise = Wake + 14;
    public const int Risen = Rise + 28;
    public const int End = Risen + 52;

    /// <summary>Ticks the world holds on the blow before the Wizard is thrown.</summary>
    public const int Hold = 6;

    /// <summary>Ticks the Prologue plays before the player takes the Wizard: its beats and the hold.</summary>
    public const int Ticks = End + Hold;

    /// <summary>Ticks the hoards glitter away into the Hero, and the Wizard's power.</summary>
    public const int Looting = 48;

    public const int Draining = 40;

    /// <summary>The tick from which the bottom bar says how to skip.</summary>
    public const int SkipHint = 30;

    /// <summary>Ticks the view takes to fade in from black, and the bars' height in rows.</summary>
    public const int FadeIn = 24;

    public const int Bars = 18;

    /// <summary>Ticks each title takes to type out and back.</summary>
    public const int TitleFade = 14;

    /// <summary>Cells the Wizard flies back from where it stood, and how high its arc rises.</summary>
    public const int Knockback = 12;

    public const int Arc = 5;

    /// <summary>Cells the Hero covers in one frame of its walk, so its feet keep pace with the ground at any speed.</summary>
    public const int StepCells = 5;

    private const int Full = Motion.Full;

    // Where the Hero stands: coming up the runner, before the Wizard with room between them, beside it to drain it,
    // before the dais to plunder both hoards, and before the Trapdoor.
    private static readonly (int X, int Y) Below = (0, 30);
    private static readonly (int X, int Y) Start = (0, 6);
    private static readonly (int X, int Y) BeforeWizard = (0, -60);
    private static readonly (int X, int Y) ByWizard = (22, -84);
    private static readonly (int X, int Y) BeforeDais = (0, -58);
    private static readonly (int X, int Y) ByTrapdoor = (0, 74);

    private static readonly (int Beat, int End, (int X, int Y)[] Path)[] Walks =
    [
        (Approach, Charge - 4, [Below, Start]),
        (Charge, Raise, [Start, BeforeWizard]),
        (ToWizard, Drain, [BeforeWizard, ByWizard]),
        (ToLoot, Loot, [ByWizard, BeforeDais]),
        (ToTrapdoor, Down, [BeforeDais, ByTrapdoor]),
    ];

    /// <summary>
    /// Where the Hero stands and how: its position, its facing, whether it strides and how fast its steps come, whether
    /// it raises or swings its sword, how high it hops, how far it has dropped through the Trapdoor, and whether it is gone.
    /// </summary>
    public readonly record struct HeroPose(int X, int Y, WizardFacing Facing, bool Left, bool Striding, int StepTicks, bool Raised, bool Swung, int Lift, int Below, bool Gone);

    /// <summary>The Prologue's own time for real time <paramref name="at"/>: it stands still through the hold on the blow.</summary>
    public static long Clock(long at) => at < Blow * Full ? at : at < (Blow + Hold) * Full ? Blow * Full : at - (Hold * Full);

    /// <summary>Whether real time <paramref name="at"/> lies in the hold on the blow.</summary>
    public static bool Holding(long at) => at >= Blow * Full && at < (Blow + Hold) * Full;

    /// <summary>The Hero at time <paramref name="t"/>.</summary>
    public static HeroPose Hero(long t)
    {
        var tick = (int)(t / Full);
        foreach (var (beat, end, path) in Walks)
        {
            if (tick >= beat && tick < end)
            {
                return Walk(t, beat, end, path);
            }
        }

        return tick switch
        {
            < Approach => Stand(Below, WizardFacing.Up),
            < Charge => Stand(Start, WizardFacing.Up),
            < ToWizard => Stand(BeforeWizard, WizardFacing.Up) with { Raised = tick < Blow, Swung = tick >= Blow && tick < Blow + 12 },
            < ToLoot => Stand(ByWizard, WizardFacing.Side) with { Left = true },
            < ToTrapdoor => Stand(BeforeDais, WizardFacing.Up),
            _ => Through(t - ((long)Down * Full)),
        };
    }

    /// <summary>Where the Wizard is at time <paramref name="t"/>, flung from <paramref name="start"/>: its Cell, and how high over it in its flight.</summary>
    public static (int X, int Y, int Lift) Flung(long t, (int X, int Y) start)
    {
        var span = (Landed - Blow) * Full;
        var flown = (int)(Math.Clamp(t - ((long)Blow * Full), 0, span) * 256 / span);
        var arc = Arc * 4 * flown * (256 - flown) / (256 * 256);
        return (start.X, start.Y - (Knockback * Smooth(flown) / 256), arc);
    }

    /// <summary>Whether the Wizard lies struck down at time <paramref name="t"/>, and whether its eyes burn again.</summary>
    public static bool Fallen(long t) => t >= Blow * Full && t < Rise * Full;

    public static bool Waking(long t) => t >= Wake * Full;

    /// <summary>How far through its rise the Wizard is at time <paramref name="t"/>, out of 256.</summary>
    public static int Rising(long t) => (int)(256 * Math.Clamp(t - ((long)Rise * Full), 0, (Risen - Rise) * Full) / ((Risen - Rise) * Full));

    /// <summary>The Wizard's squash as it rises, across and up, out of <see cref="SpriteBatch.FullScale"/>: low and wide, stretched tall, then itself.</summary>
    public static (int X, int Y) RiseSquash(long t)
    {
        var r = Rising(t);
        const int S = SpriteBatch.FullScale;
        return r < 128 ? (S + (S / 4 * (128 - r) / 128), S - (S / 2 * (128 - r) / 128) + (S / 8 * r / 128))
            : (S - (S / 8 * (256 - r) / 128), S + (S / 8 * (256 - r) / 128));
    }

    /// <summary>The Trapdoor's frame at time <paramref name="t"/>: swinging up for the Hero, then slammed shut behind it.</summary>
    public static int Trapdoor(long t)
    {
        const int Last = SpriteNames.TrapdoorFrames - 1;
        if (t < Down * Full)
        {
            return 0;
        }

        var shut = t - ((long)Slam * Full);
        return shut < 0 ? TrapdoorDrop.Trapdoor(t - ((long)Down * Full)) : Last - (int)Math.Min(Last, shut * 3 / Full);
    }

    /// <summary>How much is left of the hoards, out of 256.</summary>
    public static int Left(long t) => 256 - (int)(256 * Math.Clamp(t - ((long)Loot * Full), 0, Looting * Full) / (Looting * Full));

    /// <summary>How much of the Wizard's power is left in it, out of 256.</summary>
    public static int Power(long t) => 256 - (int)(256 * Math.Clamp(t - ((long)Drain * Full), 0, Draining * Full) / (Draining * Full));

    /// <summary>How far the letterbox bars are in, out of 256: in from the start, out at the end.</summary>
    public static int Shown(long t) => (int)Math.Clamp(((long)End * Full - t) * 256 / (TitleFade * Full), 0, 256);

    /// <summary>How dark the view is as the game opens, 0 to 256.</summary>
    public static int Dark(long t) => 256 - (int)(256 * Math.Clamp(t, 0, FadeIn * Full) / (FadeIn * Full));

    /// <summary>How far typed out the title of the beat from <paramref name="from"/> to <paramref name="to"/> is, out of 256.</summary>
    public static int Title(long t, int from, int to) =>
        (int)Math.Clamp(Math.Min((t - ((long)from * Full)) * 256 / (TitleFade * Full), (((long)to * Full) - t) * 256 / (TitleFade * Full)), 0, 256);

    /// <summary>The Cell the view centers on at time <paramref name="t"/>: on the fight, down the aisle as the Hero leaves, back up as the Wizard rises.</summary>
    public static (int X, int Y) Focus(long t)
    {
        const int High = -64;
        const int Low = 14;
        var down = Smooth((int)(256 * Math.Clamp(t - ((long)ToTrapdoor * Full), 0, 60 * Full) / (60 * Full)));
        var up = Smooth((int)(256 * Math.Clamp(t - ((long)(Slam + 10) * Full), 0, 30 * Full) / (30 * Full)));
        return (0, High + ((Low - High) * down / 256) - ((Low - High) * up / 256));
    }

    /// <summary>Whether tick <paramref name="tick"/> of the clock lies in the beat starting at <paramref name="from"/> for <paramref name="span"/> ticks.</summary>
    public static bool Taking(int tick, int from, int span) => tick >= from && tick < from + span;

    /// <summary>The frame of the Hero's walk at time <paramref name="t"/>, 0 standing.</summary>
    public static int Frame(HeroPose hero, long t) => hero.Striding ? 1 + (int)(t / Full / hero.StepTicks % SpriteNames.WizardWalkFrames) : 0;

    private static HeroPose Stand((int X, int Y) at, WizardFacing facing) => new(at.X, at.Y, facing, false, false, 6, false, false, 0, 0, false);

    /// <summary>The Hero along <paramref name="path"/> from beat <paramref name="from"/> to <paramref name="to"/>: easing out of its stand and into its stop, at an even pace along the path's length.</summary>
    private static HeroPose Walk(long t, int from, int to, (int X, int Y)[] path)
    {
        var lengths = new int[path.Length - 1];
        var total = 0;
        for (var i = 0; i < lengths.Length; i++)
        {
            var (dx, dy) = (path[i + 1].X - path[i].X, path[i + 1].Y - path[i].Y);
            lengths[i] = Math.Max(1, (int)IntMath.Sqrt(((long)dx * dx) + ((long)dy * dy)));
            total += lengths[i];
        }

        var span = (long)(to - from) * Full;
        var along = (int)((long)total * Smooth((int)(Math.Clamp(t - ((long)from * Full), 0, span) * 256 / span)) / 256);
        var leg = 0;
        while (leg < lengths.Length - 1 && along > lengths[leg])
        {
            along -= lengths[leg++];
        }

        var (a, b) = (path[leg], path[leg + 1]);
        var (x, y) = (a.X + ((b.X - a.X) * along / lengths[leg]), a.Y + ((b.Y - a.Y) * along / lengths[leg]));
        var (ex, ey) = (b.X - a.X, b.Y - a.Y);
        var facing = Math.Abs(ex) > Math.Abs(ey) ? WizardFacing.Side : ey < 0 ? WizardFacing.Up : WizardFacing.Down;
        var step = Math.Clamp(StepCells * (to - from) / total, 3, 8);
        return new(x, y, facing, ex < 0 && facing == WizardFacing.Side, true, step, false, false, 0, 0, false);
    }

    /// <summary>The Hero at the Trapdoor: waiting as the lid swings up, hopping on, dropping through, gone.</summary>
    private static HeroPose Through(long t)
    {
        var (tx, ty) = ThroneRoomScript.Trapdoor;
        var hopped = TrapdoorDrop.Hopped(t);
        var (x, y) = (ByTrapdoor.X + ((tx - ByTrapdoor.X) * hopped / 256), ByTrapdoor.Y + ((ty - ByTrapdoor.Y) * hopped / 256));
        var below = TrapdoorDrop.Below(t);
        return new(x, y, WizardFacing.Down, false, hopped is > 0 and < 256, 4, false, false, TrapdoorDrop.HopLift(t), below, below >= TrapdoorDrop.Sunk);
    }

    /// <summary>Smoothstep on 0 to 256: slow out, quick through the middle, slow in.</summary>
    private static int Smooth(int t) => t * t * ((3 * 256) - (2 * t)) / (256 * 256);
}
