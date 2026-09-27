using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Movement;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// Swims under the sand at <see cref="SwimSpeed"/>, out of reach, only its wake showing, toward the Wizard;
/// sand and ash are all it can swim through, so anything else (glass, stone, water) stops it. Within
/// <see cref="Strike"/> Cells of the Wizard, or blocked <see cref="Blocked"/> ticks, it surfaces for
/// <see cref="Windup"/> ticks (its Telegraph: it tracks the Wizard until the last <see cref="Lock"/>), lunges
/// along that line at <see cref="LungeSpeed"/> for <see cref="LungeTicks"/> ticks, then crawls at its kind's
/// Speed for <see cref="ExposedTicks"/>, open to the Wizard's Spells, and dives again once it stands on sand,
/// taking <see cref="DiveTicks"/> to sink. Off the sand it crawls at the Wizard and lunges from where it is.
/// </summary>
public sealed class BurrowBrain : EnemyBrain
{
    public const byte Crawl = Start;
    public const byte Dive = 2;
    public const byte Swim = 3;
    public const byte Rise = 4;
    public const byte Lunge = 5;

    public int SwimSpeed { get; init; } = Position.SubCells;

    public int Strike { get; init; } = 28;

    /// <summary>How near the Wizard must be, in Cells, for it to lunge from where it crawls off the sand.</summary>
    public int Reach { get; init; } = 60;

    public int Blocked { get; init; } = 20;

    public int Windup { get; init; } = 36;

    public int Lock { get; init; } = 10;

    public int LungeSpeed { get; init; } = Position.SubCells * 7 / 4;

    public int LungeTicks { get; init; } = 14;

    public int ExposedTicks { get; init; } = 90;

    public int DiveTicks { get; init; } = 20;

    public override (int Least, int Most) Opening => (10, 40);

    public override int Telegraph(in Enemy self) => self.Phase == Rise ? (Windup - self.Timer) * 256 / Windup : -1;

    public override bool Rushing(in Enemy self) => self.Phase == Lunge;

    public override bool Untouchable(in Enemy self) => self.Phase == Swim;

    public override bool Buried(in Enemy self) => self.Phase == Swim;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Dive:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Stuck) = (Swim, 0);
                }

                return EnemyAct.Still;
            case Swim:
                if (sense.Distance <= Strike * Position.SubCells || self.Stuck >= Blocked || !sense.OnSand)
                {
                    Surface(ref self, sense);
                    return EnemyAct.Still with { Surface = true, Windup = true };
                }

                var (x, y) = Steering.Toward(sense.ToWizardX, sense.ToWizardY, SwimSpeed);
                return new(x, y);
            case Rise:
                if (self.Timer > Lock)
                {
                    (self.AimX, self.AimY) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, LungeSpeed);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Lunge, LungeTicks);
                }

                return EnemyAct.Still;
            case Lunge:
                if (--self.Timer <= 0 || self.Stuck > 0)
                {
                    (self.Phase, self.Timer) = (Crawl, ExposedTicks);
                    return EnemyAct.Still;
                }

                return new(self.AimX, self.AimY);
            default:
                self.Timer = Math.Max(0, self.Timer - 1);
                if (self.Timer == 0 && sense.OnSand)
                {
                    (self.Phase, self.Timer) = (Dive, DiveTicks);
                    return EnemyAct.Still;
                }

                if (self.Timer == 0 && sense.Distance <= Reach * Position.SubCells && --self.Cooldown <= 0)
                {
                    Surface(ref self, sense);
                    return EnemyAct.Still with { Windup = true };
                }

                return Walk(ref self, sense, sense.ToWizardX, sense.ToWizardY, sense.Kind.Speed);
        }
    }

    private void Surface(ref Enemy self, in EnemySense sense)
    {
        (self.Phase, self.Timer, self.Stuck, self.Cooldown) = (Rise, Windup, 0, Windup * 2);
        (self.AimX, self.AimY) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, LungeSpeed);
    }
}
