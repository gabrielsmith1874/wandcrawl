using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Tempest Engine's way: it stalks <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard and, between
/// rests, makes its attacks in turn (wheel, strike, overload, call), each behind its own Telegraph. It spins up for
/// <see cref="SpinUpTicks"/> (its two arms drawn, the first at the Wizard) and wheels two streams of Shots, one
/// each way, every <see cref="WheelEvery"/> ticks for <see cref="WheelTicks"/>, turning <see cref="WheelArc"/>
/// over them; it raises its coils for <see cref="StrikeTicks"/> and calls down <see cref="Strikes"/> bolts of
/// lightning round the Wizard, each setting Sparks where it lands; it charges for <see cref="OverloadTicks"/>,
/// dragging the Wizard toward it over the last <see cref="PullTicks"/>, and bursts <see cref="Rings"/> rings of
/// Shots <see cref="RingGap"/> ticks apart with Sparks round its feet; it calls for <see cref="CallTicks"/> and
/// summons its adds (<see cref="Adds"/>, at most <see cref="MostAdds"/> in its Room). <see cref="Enemy.AimX"/>
/// holds the angle the wheel's first arm starts at and <see cref="Enemy.AimY"/> the way it turns (1 or -1).
/// </summary>
public sealed class EngineBrain(IReadOnlyList<NamespacedId> adds) : EnemyBrain
{
    public const byte Stalk = Start;
    public const byte SpinUp = 2;
    public const byte Wheel = 3;
    public const byte Raise = 4;
    public const byte Overload = 5;
    public const byte Burst = 6;
    public const byte Call = 7;

    public int Near { get; init; } = 70;

    public int Far { get; init; } = 130;

    public int SpinUpTicks { get; init; } = 50;

    public int WheelTicks { get; init; } = 120;

    public int WheelEvery { get; init; } = 5;

    /// <summary>How far the wheel turns over its ticks, in <see cref="Turns.Whole"/> units.</summary>
    public int WheelArc { get; init; } = Turns.Whole / 4;

    public int ShotSpeed { get; init; } = Position.SubCells * 5 / 4;

    public int StrikeTicks { get; init; } = 40;

    public int Strikes { get; init; } = 6;

    /// <summary>How far round the Wizard the bolts after the first land, in Cells, how long they take to fall, and the Cells of Sparks each sets.</summary>
    public int StrikeSpread { get; init; } = 60;

    public int StrikeFall { get; init; } = 36;

    public int StrikeSparks { get; init; } = 40;

    public int OverloadTicks { get; init; } = 70;

    public int PullTicks { get; init; } = 50;

    public int PullSpeed { get; init; } = Position.SubCells * 2 / 5;

    public int Rings { get; init; } = 3;

    public int RingShots { get; init; } = 16;

    public int RingGap { get; init; } = 18;

    public int RingSpeed { get; init; } = Position.SubCells;

    public int SparkRadius { get; init; } = 16;

    public int CallTicks { get; init; } = 45;

    public int MostAdds { get; init; } = 3;

    public (int Least, int Most) Between { get; init; } = (50, 90);

    /// <summary>The kinds of its adds, one of each summoned at a time.</summary>
    public IReadOnlyList<NamespacedId> Adds => adds;

    public override (int Least, int Most) Opening => (40, 60);

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        SpinUp => (SpinUpTicks - self.Timer) * 256 / SpinUpTicks,
        Raise => (StrikeTicks - self.Timer) * 256 / StrikeTicks,
        Overload => (OverloadTicks - self.Timer) * 256 / OverloadTicks,
        Call => (CallTicks - self.Timer) * 256 / CallTicks,
        Wheel or Burst => 256,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase switch
    {
        SpinUp => Arms(self.AimX),
        Wheel => Arms(ArmAt(self)),
        _ => null,
    };

    public override bool Pulling(in Enemy self) => self.Phase == Overload && self.Timer <= PullTicks;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case SpinUp:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Wheel, WheelTicks);
                }

                return EnemyAct.Still;
            case Wheel:
                RingOfShots? arms = (WheelTicks - self.Timer) % WheelEvery == 0 ? Arms(ArmAt(self)) : null;
                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return EnemyAct.Still with { Ring = arms };
            case Raise:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Rest(ref self, sense);
                return EnemyAct.Still with { Lob = new Lobbing(Strikes, StrikeSpread, StrikeFall, MaterialId.Spark, StrikeSparks, 1) };
            case Overload:
                var pull = Pulling(self) ? PullSpeed : 0;
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Burst, Rings * RingGap);
                }

                return EnemyAct.Still with { Pull = pull };
            case Burst:
                var ring = (Rings * RingGap) - self.Timer;
                var act = EnemyAct.Still;
                if (ring % RingGap == 0)
                {
                    // Every other ring turned half a spoke, so no lane stays open through all of them.
                    var offset = IntMath.Angle(sense.ToWizardX, sense.ToWizardY) + (ring / RingGap % 2 * Turns.Whole / RingShots / 2);
                    act = act with { Ring = new RingOfShots(RingShots, offset, 0, 0, RingSpeed, 1), Sparks = ring == 0 ? SparkRadius : 0 };
                }

                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return act;
            case Call:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Rest(ref self, sense);
                return EnemyAct.Still with { Summon = new Summoning(adds, MostAdds) };
            default:
                if (--self.Cooldown > 0)
                {
                    return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
                }

                (self.Phase, self.Timer, self.AimX, self.AimY, self.Stuck) = (self.Round % 4) switch
                {
                    0 => (SpinUp, SpinUpTicks, IntMath.Angle(sense.ToWizardX, sense.ToWizardY), sense.Rng.NextBool() ? 1 : -1, 0),
                    1 => (Raise, StrikeTicks, 0, 0, 0),
                    2 => (Overload, OverloadTicks, 0, 0, 0),
                    _ => (Call, CallTicks, 0, 0, 0),
                };
                self.Round++;
                return EnemyAct.Still with { Windup = true };
        }
    }

    /// <summary>Where the wheel's first arm points now, its second opposite it.</summary>
    private int ArmAt(in Enemy self) => self.AimX + (self.AimY * WheelArc * (WheelTicks - self.Timer) / WheelTicks);

    /// <summary>The wheel's two arms, the first at <paramref name="angle"/>.</summary>
    private RingOfShots Arms(int angle) => new(2, ((angle % Turns.Whole) + Turns.Whole) % Turns.Whole, 0, 0, ShotSpeed, 1);

    private void Rest(ref Enemy self, in EnemySense sense) =>
        (self.Phase, self.Cooldown, self.AimX, self.AimY) = (Stalk, sense.Rng.NextInt(Between.Least, Between.Most + 1), 0, 0);
}
