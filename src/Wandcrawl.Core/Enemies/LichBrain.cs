using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Rime Lich's way: it hovers <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard and, between
/// rests, makes its attacks in turn (spiral, hail, spiral, call), each behind its own Telegraph. It channels
/// for <see cref="ChannelTicks"/> (the arms of the spiral to come drawn round it, the first at the Wizard) and
/// spins a spiral of Shots: <see cref="Arms"/> at once every <see cref="SpinEvery"/> ticks for
/// <see cref="SpinTicks"/>, each turn of it <see cref="Twist"/> on from the last, one way and the next spiral
/// the other; it raises its hands for <see cref="HailTicks"/> and lobs <see cref="HailCount"/> shards of ice
/// round the Wizard, freezing the floor where they land; it calls for <see cref="CallTicks"/> and summons its
/// adds (<see cref="Adds"/>, at most <see cref="MostAdds"/> in its Room). <see cref="Enemy.AimX"/> holds the
/// angle of the spiral's first arm, <see cref="Enemy.AimY"/> the way it turns (1 clockwise, -1 back).
/// </summary>
public sealed class LichBrain(IReadOnlyList<NamespacedId> adds) : EnemyBrain
{
    public const byte Drift = Start;
    public const byte Channel = 2;
    public const byte Spin = 3;
    public const byte Hail = 4;
    public const byte Call = 5;

    public int Near { get; init; } = 80;

    public int Far { get; init; } = 140;

    public int ChannelTicks { get; init; } = 50;

    public int Arms { get; init; } = 3;

    public int SpinEvery { get; init; } = 8;

    public int SpinTicks { get; init; } = 96;

    /// <summary>How far each turn of the spiral goes on from the last, in <see cref="Turns.Whole"/> units.</summary>
    public int Twist { get; init; } = Turns.Whole / 36;

    public int ShotSpeed { get; init; } = Position.SubCells * 3 / 4;

    public int HailTicks { get; init; } = 44;

    public int HailCount { get; init; } = 5;

    /// <summary>How far round the Wizard the shards after the first land, in Cells, how long they fly, and the Cells of ice each lays.</summary>
    public int HailSpread { get; init; } = 50;

    public int HailFlight { get; init; } = 40;

    public int HailIce { get; init; } = 60;

    public int CallTicks { get; init; } = 45;

    public int MostAdds { get; init; } = 3;

    public (int Least, int Most) Between { get; init; } = (50, 90);

    /// <summary>The kinds of its adds, one of each summoned at a time.</summary>
    public IReadOnlyList<NamespacedId> Adds => adds;

    public override (int Least, int Most) Opening => (40, 60);

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Channel => (ChannelTicks - self.Timer) * 256 / ChannelTicks,
        Spin => 256,
        Hail => (HailTicks - self.Timer) * 256 / HailTicks,
        Call => (CallTicks - self.Timer) * 256 / CallTicks,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase is Channel or Spin ? NextTurn(self) : null;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Channel:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Spin, SpinTicks);
                }

                return EnemyAct.Still;
            case Spin:
                RingOfShots? turn = self.Timer % SpinEvery == 0 ? NextTurn(self) : null;
                if (turn is not null)
                {
                    self.AimX = (self.AimX + (Twist * self.AimY) + Turns.Whole) % Turns.Whole;
                }

                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return EnemyAct.Still with { Ring = turn };
            case Hail:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Rest(ref self, sense);
                return EnemyAct.Still with { Lob = new Lobbing(HailCount, HailSpread, HailFlight, MaterialId.Ice, HailIce, 1) };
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

                // Every other attack a spiral, turning the other way each time.
                (self.Phase, self.Timer, self.AimX, self.AimY, self.Stuck) = (self.Round % 4) switch
                {
                    0 => (Channel, ChannelTicks, IntMath.Angle(sense.ToWizardX, sense.ToWizardY), 1, 0),
                    1 => (Hail, HailTicks, 0, 0, 0),
                    2 => (Channel, ChannelTicks, IntMath.Angle(sense.ToWizardX, sense.ToWizardY), -1, 0),
                    _ => (Call, CallTicks, 0, 0, 0),
                };
                self.Round++;
                return EnemyAct.Still with { Windup = true };
        }
    }

    /// <summary>The next turn of the spiral: its <see cref="Arms"/> evenly round, the first at its angle, no gap.</summary>
    private RingOfShots NextTurn(in Enemy self) => new(Arms, self.AimX, 0, 0, ShotSpeed, 1);

    private void Rest(ref Enemy self, in EnemySense sense) =>
        (self.Phase, self.Cooldown, self.AimX, self.AimY) = (Drift, sense.Rng.NextInt(Between.Least, Between.Most + 1), 0, 0);
}
