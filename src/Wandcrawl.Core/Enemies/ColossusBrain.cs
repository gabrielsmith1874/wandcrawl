using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Cinder Colossus's way: it stalks <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard and,
/// between rests, makes its attacks in turn (charge, fan, charge, stoke), each behind its own Telegraph. It
/// braces for <see cref="BraceTicks"/> (following the Wizard until the last <see cref="Lock"/>, the line it
/// will charge along drawn before it) and charges along that line at <see cref="ChargeSpeed"/> until a wall
/// stops it, or for at most <see cref="ChargeTicks"/>; slamming into a wall it bursts a ring of
/// <see cref="ImpactShots"/> Shots and stands stunned for <see cref="StaggerTicks"/>, open to the Wizard.
/// It rears for <see cref="RearTicks"/> (the spokes of its fan drawn toward the Wizard, held for the last
/// <see cref="Lock"/>) and fires <see cref="Waves"/> fans of Shots, <see cref="WaveTicks"/> apart, every
/// other one turned half a spoke; it stokes for <see cref="StokeTicks"/> and lobs <see cref="LobCount"/>
/// globs of burning pitch round the Wizard. <see cref="Enemy.AimX"/> and <see cref="Enemy.AimY"/> hold its
/// charge's step; while it rears, <see cref="Enemy.AimX"/> holds the angle of its fan.
/// </summary>
public sealed class ColossusBrain : EnemyBrain
{
    public const byte Stalk = Start;
    public const byte Brace = 2;
    public const byte Charge = 3;
    public const byte Stagger = 4;
    public const byte Rear = 5;
    public const byte Burst = 6;
    public const byte Stoke = 7;

    public int Near { get; init; } = 50;

    public int Far { get; init; } = 110;

    public int BraceTicks { get; init; } = 50;

    public int Lock { get; init; } = 14;

    public int ChargeSpeed { get; init; } = Position.SubCells * 2;

    public int ChargeTicks { get; init; } = 150;

    public int StaggerTicks { get; init; } = 110;

    /// <summary>Shots in the ring it bursts as it slams into a wall, and how fast they fly.</summary>
    public int ImpactShots { get; init; } = 14;

    public int ImpactSpeed { get; init; } = Position.SubCells * 3 / 4;

    public int RearTicks { get; init; } = 40;

    public int Waves { get; init; } = 3;

    public int WaveTicks { get; init; } = 20;

    /// <summary>The spokes a whole ring would have, and how many of them the fan fires, round its aim.</summary>
    public int Spokes { get; init; } = 32;

    public int FanShots { get; init; } = 7;

    public int ShotSpeed { get; init; } = Position.SubCells * 5 / 4;

    public int StokeTicks { get; init; } = 44;

    public int LobCount { get; init; } = 4;

    /// <summary>How far round the Wizard the Lobs after the first land, in Cells, and how long they fly.</summary>
    public int LobSpread { get; init; } = 44;

    public int LobFlight { get; init; } = 44;

    /// <summary>Cells of pitch (oil) each Lob splashes, and every how many of them land alight.</summary>
    public int LobPitch { get; init; } = 80;

    public int LobAlight { get; init; } = 6;

    public (int Least, int Most) Between { get; init; } = (50, 90);

    public override (int Least, int Most) Opening => (40, 60);

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Brace => (BraceTicks - self.Timer) * 256 / BraceTicks,
        Rear => (RearTicks - self.Timer) * 256 / RearTicks,
        Burst => 256,
        Stoke => (StokeTicks - self.Timer) * 256 / StokeTicks,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase is Rear or Burst ? Fan(self, 0) : null;

    public override bool Rushing(in Enemy self) => self.Phase == Charge;

    public override bool Stunned(in Enemy self) => self.Phase == Stagger;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Brace:
                if (self.Timer > Lock)
                {
                    (self.AimX, self.AimY) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, ChargeSpeed);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Charge, ChargeTicks);
                }

                return EnemyAct.Still;
            case Charge:
                if (self.Stuck > 0)
                {
                    (self.Phase, self.Timer, self.AimX, self.AimY) = (Stagger, StaggerTicks, 0, 0);
                    return EnemyAct.Still with { Impact = true, Ring = new RingOfShots(ImpactShots, sense.Rng.NextInt(Turns.Whole), 0, 0, ImpactSpeed, 1) };
                }

                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                    return EnemyAct.Still;
                }

                return new(self.AimX, self.AimY);
            case Stagger:
                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return EnemyAct.Still;
            case Rear:
                if (self.Timer > Lock)
                {
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Burst, Waves * WaveTicks);
                }

                return EnemyAct.Still;
            case Burst:
                var wave = self.Timer % WaveTicks == 0 ? Waves - (self.Timer / WaveTicks) : -1;
                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return wave >= 0 ? EnemyAct.Still with { Ring = Fan(self, wave) } : EnemyAct.Still;
            case Stoke:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Rest(ref self, sense);
                return EnemyAct.Still with { Lob = new Lobbing(LobCount, LobSpread, LobFlight, MaterialId.Oil, LobPitch, 1, LobAlight) };
            default:
                if (--self.Cooldown > 0)
                {
                    return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
                }

                // Charges come every other attack: the Colossus's signature, and its opening.
                (self.Phase, self.Timer, self.AimX, self.AimY, self.Stuck) = (self.Round % 4) switch
                {
                    0 or 2 => (Brace, BraceTicks, 0, 0, 0),
                    1 => (Rear, RearTicks, IntMath.Angle(sense.ToWizardX, sense.ToWizardY), 0, 0),
                    _ => (Stoke, StokeTicks, 0, 0, 0),
                };
                self.Round++;
                return EnemyAct.Still with { Windup = true };
        }
    }

    /// <summary>
    /// Wave <paramref name="wave"/> of the fan it rears for: <see cref="FanShots"/> of a ring of <see cref="Spokes"/>
    /// round its aim, every other wave turned half a spoke; the rest of the ring is left out as its gap.
    /// </summary>
    private RingOfShots Fan(in Enemy self, int wave)
    {
        const int Whole = Turns.Whole;
        return new(Spokes, self.AimX + (wave % 2 * Whole / Spokes / 2), self.AimX + (Whole / 2), Whole - (FanShots * Whole / Spokes), ShotSpeed, 1);
    }

    private void Rest(ref Enemy self, in EnemySense sense) =>
        (self.Phase, self.Cooldown, self.AimX, self.AimY) = (Stalk, sense.Rng.NextInt(Between.Least, Between.Most + 1), 0, 0);
}
