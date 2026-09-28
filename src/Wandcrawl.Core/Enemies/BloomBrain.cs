using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Carrion Bloom's way: rooted where it rose, it never moves, and between rests makes its attacks in turn
/// (petals, spores, lash, petals, seed), each behind its own Telegraph. It opens for <see cref="OpenTicks"/> (the
/// first ring drawn round it) and fires <see cref="Rings"/> rings of <see cref="Petals"/> Shots,
/// <see cref="RingEvery"/> ticks apart, each with <see cref="Gaps"/> lanes <see cref="GapWidth"/> wide, the
/// lanes turned <see cref="Twist"/> on from the last ring, so the Wizard walks round it with them; it heaves
/// for <see cref="HeaveTicks"/> and lobs <see cref="Pods"/> pods of spore gas round the Wizard; it draws its
/// roots toward the Wizard for <see cref="LashTicks"/> (three lines on the ground, following the Wizard until
/// the last <see cref="Lock"/>) and lashes a stream of Shots along each, one every <see cref="LashEvery"/>
/// ticks for <see cref="LashShots"/>; it calls for <see cref="SeedTicks"/> and plants its adds
/// (<see cref="Adds"/>, at most <see cref="MostAdds"/> in its Room). <see cref="Enemy.AimX"/> holds the angle
/// of its lanes, or of its lash.
/// </summary>
public sealed class BloomBrain(IReadOnlyList<NamespacedId> adds) : EnemyBrain
{
    public const byte Rest = Start;
    public const byte Open = 2;
    public const byte Petal = 3;
    public const byte Heave = 4;
    public const byte Draw = 5;
    public const byte Lash = 6;
    public const byte Seed = 7;

    public int OpenTicks { get; init; } = 50;

    public int Rings { get; init; } = 3;

    public int RingEvery { get; init; } = 24;

    public int Petals { get; init; } = 20;

    public int Gaps { get; init; } = 3;

    /// <summary>How wide each lane through a ring is, in <see cref="Turns.Whole"/> units: three Shots left out.</summary>
    public int GapWidth { get; init; } = Turns.Whole * 3 / 20;

    /// <summary>How far each ring's lanes turn on from the last, in <see cref="Turns.Whole"/> units.</summary>
    public int Twist { get; init; } = Turns.Whole / 18;

    public int PetalSpeed { get; init; } = Position.SubCells * 4 / 5;

    public int HeaveTicks { get; init; } = 44;

    public int Pods { get; init; } = 6;

    /// <summary>How far round the Wizard the pods after the first land, in Cells, how long they fly, and the Cells of gas each lays.</summary>
    public int PodSpread { get; init; } = 90;

    public int PodFlight { get; init; } = 44;

    public int PodGas { get; init; } = 70;

    public int LashTicks { get; init; } = 40;

    public int Lock { get; init; } = 12;

    public int LashEvery { get; init; } = 3;

    public int LashShots { get; init; } = 8;

    public int LashSpeed { get; init; } = Position.SubCells * 2;

    /// <summary>The angle between its three lines of roots, in <see cref="Turns.Whole"/> units.</summary>
    public int LashSpread { get; init; } = Turns.Whole / 12;

    public int SeedTicks { get; init; } = 45;

    public int MostAdds { get; init; } = 4;

    public (int Least, int Most) Between { get; init; } = (50, 90);

    /// <summary>The kinds of its adds, one of each planted at a time.</summary>
    public IReadOnlyList<NamespacedId> Adds => adds;

    public override (int Least, int Most) Opening => (40, 60);

    public override bool Rooted(in Enemy self) => true;

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Open => (OpenTicks - self.Timer) * 256 / OpenTicks,
        Heave => (HeaveTicks - self.Timer) * 256 / HeaveTicks,
        Draw => (LashTicks - self.Timer) * 256 / LashTicks,
        Seed => (SeedTicks - self.Timer) * 256 / SeedTicks,
        Petal or Lash => 256,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase switch
    {
        Open or Petal => Ring(self),
        Draw or Lash => Roots(self),
        _ => null,
    };

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Open:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Petal, Rings * RingEvery);
                }

                return EnemyAct.Still;
            case Petal:
                RingOfShots? ring = self.Timer % RingEvery == 0 ? Ring(self) : null;
                if (ring is not null)
                {
                    self.AimX = (self.AimX + Twist) % Turns.Whole;
                }

                if (--self.Timer <= 0)
                {
                    Settle(ref self, sense);
                }

                return EnemyAct.Still with { Ring = ring };
            case Heave:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Settle(ref self, sense);
                return EnemyAct.Still with { Lob = new Lobbing(Pods, PodSpread, PodFlight, MaterialId.Gas, PodGas, 1) };
            case Draw:
                if (self.Timer > Lock)
                {
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Lash, LashShots * LashEvery);
                }

                return EnemyAct.Still;
            case Lash:
                RingOfShots? lash = self.Timer % LashEvery == 0 ? Roots(self) : null;
                if (--self.Timer <= 0)
                {
                    Settle(ref self, sense);
                }

                return EnemyAct.Still with { Ring = lash };
            case Seed:
                if (--self.Timer > 0)
                {
                    return EnemyAct.Still;
                }

                Settle(ref self, sense);
                return EnemyAct.Still with { Summon = new Summoning(adds, MostAdds) };
            default:
                if (--self.Cooldown > 0)
                {
                    return EnemyAct.Still;
                }

                // Petals every other attack, the first lane of the first ring opening away from the Wizard.
                var toward = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
                (self.Phase, self.Timer, self.AimX) = (self.Round % 5) switch
                {
                    0 or 3 => (Open, OpenTicks, (toward + (Turns.Whole / 2)) % Turns.Whole),
                    1 => (Heave, HeaveTicks, 0),
                    2 => (Draw, LashTicks, toward),
                    _ => (Seed, SeedTicks, 0),
                };
                self.Round++;
                return EnemyAct.Still with { Windup = true };
        }
    }

    /// <summary>The next ring of petals: its lanes from its angle, evenly round.</summary>
    private RingOfShots Ring(in Enemy self) => new(Petals, self.AimX + (Turns.Whole / Petals / 2), self.AimX, GapWidth, PetalSpeed, 1, Gaps);

    /// <summary>One Shot down each of its three lines of roots, the middle one along its angle: three spokes of a ring of 12, a gap taking the rest.</summary>
    private RingOfShots Roots(in Enemy self)
    {
        var spokes = Turns.Whole / LashSpread;
        return new(spokes, self.AimX - LashSpread, self.AimX + (Turns.Whole / 2), Turns.Whole - (3 * LashSpread), LashSpeed, 1);
    }

    private void Settle(ref Enemy self, in EnemySense sense) =>
        (self.Phase, self.Cooldown, self.AimX) = (Rest, sense.Rng.NextInt(Between.Least, Between.Most + 1), 0);
}
