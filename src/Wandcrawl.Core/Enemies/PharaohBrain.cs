using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Hollow Pharaoh, Floor 4's Boss. It stalks <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard
/// and, <see cref="Between"/> ticks apart, takes its attacks in turn (walls, sink, walls, entomb), each behind its
/// Telegraph: raising its crook <see cref="RaiseTicks"/> ticks with the line of its first Wall drawn, it fires
/// <see cref="Walls"/> Walls of <see cref="WallShots"/> Shots <see cref="WallEvery"/> ticks apart, the gap shifting
/// from one to the next; it sinks into the floor over <see cref="SinkTicks"/> ticks, swims under the sand toward
/// the Wizard for <see cref="SwimTicks"/> ticks, out of reach, and <see cref="Lock"/> before the end moves to the
/// sand nearest the Wizard, where its ring of cracks shows, then erupts in a ring of <see cref="EruptShots"/>
/// Shots; it calls one of each of <paramref name="adds"/> over <see cref="CallTicks"/> ticks. At half its Health
/// it is Unbound: it rears <see cref="UnbindTicks"/> ticks out of reach, and from then on attacks
/// <see cref="Unbound"/> ticks apart, erupts twice each time it sinks and fires one Wall more.
/// <see cref="Enemy.AimX"/> holds the angle of its Walls, <see cref="Enemy.AimY"/> the gap of the next;
/// <see cref="Enemy.Side"/> counts the eruptions left in a sinking.
/// </summary>
public sealed class PharaohBrain(IReadOnlyList<NamespacedId> adds) : EnemyBrain
{
    public const byte Stalk = Start;
    public const byte Raise = 2;
    public const byte Fire = 3;
    public const byte Sink = 4;
    public const byte Swim = 5;
    public const byte Call = 6;
    public const byte Unbind = 7;

    public int Near { get; init; } = 70;

    public int Far { get; init; } = 130;

    public int RaiseTicks { get; init; } = 50;

    public int Walls { get; init; } = 2;

    public int WallEvery { get; init; } = 40;

    public int WallShots { get; init; } = 11;

    public int WallSpacing { get; init; } = 8;

    public int WallGap { get; init; } = 3;

    public int WallSpeed { get; init; } = Position.SubCells * 3 / 5;

    public int SinkTicks { get; init; } = 20;

    public int SwimTicks { get; init; } = 50;

    public int SwimSpeed { get; init; } = Position.SubCells * 5 / 4;

    public int Lock { get; init; } = 16;

    public int EruptShots { get; init; } = 12;

    public int EruptSpeed { get; init; } = Position.SubCells;

    public int CallTicks { get; init; } = 45;

    public int MostAdds { get; init; } = 2;

    public int UnbindTicks { get; init; } = 60;

    public (int Least, int Most) Between { get; init; } = (60, 100);

    public (int Least, int Most) Unbound { get; init; } = (45, 70);

    /// <summary>The kinds of its adds, one of each summoned at a time.</summary>
    public IReadOnlyList<NamespacedId> Adds => adds;

    public override (int Least, int Most) Opening => (40, 60);

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Raise => (RaiseTicks - self.Timer) * 256 / RaiseTicks,
        Fire => 256,
        Swim when self.Timer <= Lock => (Lock - self.Timer) * 256 / Lock,
        Call => (CallTicks - self.Timer) * 256 / CallTicks,
        Unbind => 256,
        _ => -1,
    };

    public override WallOfShots? WallAhead(in Enemy self) => self.Phase is Raise or Fire ? Wall(self) : null;

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase == Swim && self.Timer <= Lock ? Ring(self) : null;

    public override bool Untouchable(in Enemy self) => self.Phase is Swim or Unbind;

    public override bool Buried(in Enemy self) => self.Phase == Swim;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Stage == 0 && self.Phase is Stalk or Raise or Call && sense.Health.Points * 2 <= sense.Health.Max)
        {
            (self.Phase, self.Timer, self.Stage) = (Unbind, UnbindTicks, 1);
            return EnemyAct.Still with { Windup = true };
        }

        switch (self.Phase)
        {
            case Unbind:
                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return EnemyAct.Still;
            case Raise:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Fire, WallEvery * (Walls + self.Stage));
                }

                return EnemyAct.Still;
            case Fire:
                WallOfShots? wall = null;
                if (self.Timer % WallEvery == 0)
                {
                    // Each Wall at the Wizard as it stands, its gap shifted from the last.
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
                    wall = Wall(self);
                    self.AimY = (self.AimY + 2 + sense.Rng.NextInt(WallShots - WallGap - 3)) % (WallShots - WallGap + 1);
                }

                if (--self.Timer <= 0)
                {
                    Rest(ref self, sense);
                }

                return EnemyAct.Still with { Wall = wall };
            case Sink:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer, self.Stuck) = (Swim, SwimTicks, 0);
                    return EnemyAct.Still with { Vanish = true };
                }

                return EnemyAct.Still;
            case Swim:
                if (self.Timer == Lock)
                {
                    --self.Timer;
                    return EnemyAct.Still with { Relocate = new Relocation(0, int.MaxValue / 2, Sand: true, Nearest: true), Windup = true };
                }

                if (--self.Timer > 0)
                {
                    if (self.Timer < Lock)
                    {
                        return EnemyAct.Still;
                    }

                    var (x, y) = Steering.Toward(sense.ToWizardX, sense.ToWizardY, SwimSpeed);
                    return new(x, y);
                }

                var ring = Ring(self);
                if (--self.Side > 0)
                {
                    (self.Phase, self.Timer) = (Swim, SwimTicks);
                }
                else
                {
                    Rest(ref self, sense);
                }

                return EnemyAct.Still with { Ring = ring, Surface = true };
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

                (self.Phase, self.Timer, self.Stuck) = (self.Round % 4) switch
                {
                    0 or 2 => (Raise, RaiseTicks, 0),
                    1 => (Sink, SinkTicks, 0),
                    _ => (Call, CallTicks, 0),
                };
                (self.AimX, self.AimY, self.Side) = (IntMath.Angle(sense.ToWizardX, sense.ToWizardY), sense.Rng.NextInt(WallShots - WallGap + 1), 1 + self.Stage);
                self.Round++;
                return EnemyAct.Still with { Windup = true };
        }
    }

    /// <summary>Its next Wall: <see cref="WallShots"/> across its aim, the gap at <see cref="Enemy.AimY"/>.</summary>
    private WallOfShots Wall(in Enemy self) => new(WallShots, WallSpacing, self.AimX, self.AimY, WallGap, WallSpeed, 1);

    // No gap: an eruption flies all round.
    private RingOfShots Ring(in Enemy self) => new(EruptShots, self.Round * Turns.Whole / 64, 0, 0, EruptSpeed, 1);

    private void Rest(ref Enemy self, in EnemySense sense)
    {
        var (least, most) = self.Stage == 0 ? Between : Unbound;
        (self.Phase, self.Cooldown) = (Stalk, sense.Rng.NextInt(least, most + 1));
    }
}
