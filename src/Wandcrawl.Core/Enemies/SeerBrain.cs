using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// Keeps <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard, and when it may, channels for
/// <see cref="Windup"/> ticks (its Telegraph: the line of its Wall drawn, turned to follow the Wizard until the
/// last <see cref="Lock"/>) and fires a Wall of <see cref="Shots"/> Shots with a gap of <see cref="GapWidth"/>
/// slots at random. Then it fades for <see cref="FadeTicks"/> ticks, vanishes in a puff of dust and is gone
/// <see cref="GoneTicks"/> ticks, out of reach, reappearing <see cref="BlinkNear"/> to <see cref="BlinkFar"/>
/// Cells from the Wizard. <see cref="Enemy.AimX"/> holds the Wall's angle, <see cref="Enemy.AimY"/> its gap.
/// </summary>
public sealed class SeerBrain : EnemyBrain
{
    public const byte Hover = Start;
    public const byte Channel = 2;
    public const byte Fade = 3;
    public const byte Gone = 4;

    public int Near { get; init; } = 90;

    public int Far { get; init; } = 150;

    /// <summary>How near the Wizard must be, in Cells, for it to channel.</summary>
    public int Reach { get; init; } = 200;

    public int Windup { get; init; } = 40;

    public int Lock { get; init; } = 10;

    public (int Least, int Most) Between { get; init; } = (120, 180);

    public int Shots { get; init; } = 7;

    /// <summary>Cells between the Shots of its Wall.</summary>
    public int Spacing { get; init; } = 8;

    public int GapWidth { get; init; } = 2;

    public int ShotSpeed { get; init; } = Position.SubCells * 3 / 4;

    public int FadeTicks { get; init; } = 12;

    public int GoneTicks { get; init; } = 20;

    public int BlinkNear { get; init; } = 70;

    public int BlinkFar { get; init; } = 130;

    public override int Telegraph(in Enemy self) => self.Phase == Channel ? (Windup - self.Timer) * 256 / Windup : -1;

    public override WallOfShots? WallAhead(in Enemy self) => self.Phase == Channel ? Wall(self) : null;

    public override bool Untouchable(in Enemy self) => self.Phase == Gone;

    public override bool Hidden(in Enemy self) => self.Phase == Gone;

    public override int Fading(in Enemy self) => self.Phase == Fade ? (FadeTicks - self.Timer) * 256 / FadeTicks : 0;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Channel:
                if (self.Timer > Lock)
                {
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
                }

                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                (self.Phase, self.Timer) = (Fade, FadeTicks);
                return EnemyAct.Still with { Wall = Wall(self) };
            case Fade:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                (self.Phase, self.Timer) = (Gone, GoneTicks);
                return EnemyAct.Still with { Vanish = true, Relocate = new Relocation(BlinkNear, BlinkFar) };
            case Gone:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                (self.Phase, self.Cooldown) = (Hover, sense.Rng.NextInt(Between.Least, Between.Most + 1));
                return EnemyAct.Still with { Vanish = true };
            default:
                if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
                {
                    (self.Phase, self.Timer, self.AimX, self.AimY) = (Channel, Windup, IntMath.Angle(sense.ToWizardX, sense.ToWizardY), sense.Rng.NextInt(Shots - GapWidth + 1));
                    return EnemyAct.Still with { Windup = true };
                }

                return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
        }
    }

    private WallOfShots Wall(in Enemy self) => new(Shots, Spacing, self.AimX, self.AimY, GapWidth, ShotSpeed, 1);
}
