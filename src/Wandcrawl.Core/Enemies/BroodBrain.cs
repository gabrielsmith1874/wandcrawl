using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Brood Mother's way: it crawls slowly, keeping <see cref="Near"/> to <see cref="Far"/> Cells from
/// the Wizard, and between rests makes its three attacks in turn, each behind its own Telegraph. It rears
/// for <see cref="RearTicks"/> (the spokes of the ring to come drawn round it, the gap among them) and
/// bursts <see cref="Waves"/> rings of Shots, <see cref="WaveTicks"/> apart, every other one turned half a
/// spoke; it shudders for <see cref="ShudderTicks"/> and calls up its brood (<see cref="Adds"/>, at most
/// <see cref="MostAdds"/> in its Room); it heaves for <see cref="HeaveTicks"/> and lobs <see cref="LobCount"/>
/// globs of oil round the Wizard. <see cref="Enemy.AimX"/> holds the angle of the ring's gap.
/// </summary>
public sealed class BroodBrain(IReadOnlyList<NamespacedId> adds) : EnemyBrain
{
    public const byte Crawl = Start;
    public const byte Rear = 2;
    public const byte Burst = 3;
    public const byte Shudder = 4;
    public const byte Heave = 5;

    public int Near { get; init; } = 56;

    public int Far { get; init; } = 100;

    public int RearTicks { get; init; } = 54;

    public int Waves { get; init; } = 3;

    public int WaveTicks { get; init; } = 26;

    /// <summary>Shots in a whole ring, before the gap leaves some out, and how wide the gap is, in Shots.</summary>
    public int RingShots { get; init; } = 20;

    public int GapShots { get; init; } = 3;

    public int ShotSpeed { get; init; } = Position.SubCells;

    public int ShudderTicks { get; init; } = 45;

    public int MostAdds { get; init; } = 4;

    public int HeaveTicks { get; init; } = 40;

    public int LobCount { get; init; } = 3;

    /// <summary>How far round the Wizard the Lobs after the first land, in Cells, and how long they fly.</summary>
    public int LobSpread { get; init; } = 40;

    public int LobFlight { get; init; } = 48;

    /// <summary>Cells of oil each Lob splashes.</summary>
    public int LobOil { get; init; } = 110;

    public (int Least, int Most) Between { get; init; } = (60, 100);

    /// <summary>The kinds of its brood, one of each summoned at a time.</summary>
    public IReadOnlyList<NamespacedId> Adds => adds;

    public override (int Least, int Most) Opening => (40, 60);

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Rear => (RearTicks - self.Timer) * 256 / RearTicks,
        Burst => 256,
        Shudder => (ShudderTicks - self.Timer) * 256 / ShudderTicks,
        Heave => (HeaveTicks - self.Timer) * 256 / HeaveTicks,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase is Rear or Burst ? Ring(self, 0) : null;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Rear:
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

                return wave >= 0 ? EnemyAct.Still with { Ring = Ring(self, wave) } : EnemyAct.Still;
            case Shudder:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Rest(ref self, sense);
                return EnemyAct.Still with { Summon = new Summoning(adds, MostAdds) };
            case Heave:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Rest(ref self, sense);
                return EnemyAct.Still with { Lob = new Lobbing(LobCount, LobSpread, LobFlight, MaterialId.Oil, LobOil, 1) };
            default:
                if (--self.Cooldown > 0)
                {
                    return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
                }

                (self.Phase, self.Timer, self.AimX, self.AimY, self.Stuck) = (self.Round % 3) switch
                {
                    0 => (Rear, RearTicks, sense.Rng.NextInt(Turns.Whole), 0, 0),
                    1 => (Shudder, ShudderTicks, 0, 0, 0),
                    _ => (Heave, HeaveTicks, 0, 0, 0),
                };
                self.Round++;
                return EnemyAct.Still with { Windup = true };
        }
    }

    /// <summary>Wave <paramref name="wave"/> of the ring it rears for: every other one turned half a Shot, the gap where it chose.</summary>
    private RingOfShots Ring(in Enemy self, int wave) =>
        new(RingShots, wave % 2 * Turns.Whole / RingShots / 2, self.AimX, GapShots * Turns.Whole / RingShots, ShotSpeed, 1);

    private void Rest(ref Enemy self, in EnemySense sense) =>
        (self.Phase, self.Cooldown) = (Crawl, sense.Rng.NextInt(Between.Least, Between.Most + 1));
}
