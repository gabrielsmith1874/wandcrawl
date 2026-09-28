using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// What an enemy knows on a tick: where it and the Wizard stand, its kind, and the enemies' Rng; the
/// Material under its feet (<see cref="Underfoot"/>) and its <see cref="Health"/>.
/// </summary>
public readonly record struct EnemySense(Position At, Position Wizard, EnemyKind Kind, Rng Rng)
{
    public MaterialId Underfoot { get; init; }

    public Health Health { get; init; }

    /// <summary>Whether it stands on ground it can burrow through: sand or ash.</summary>
    public bool OnSand => EnemyBrain.Burrowable(Underfoot);

    public int ToWizardX => Wizard.X - At.X;

    public int ToWizardY => Wizard.Y - At.Y;

    /// <summary>How far off the Wizard is, in sub-Cells.</summary>
    public int Distance => Steering.Length(ToWizardX, ToWizardY);
}

/// <summary>
/// What an enemy does on a tick: its step, in sub-Cells before its Footing slows it, the Shot it fires,
/// if any, and greater acts: a ring or a Wall of Shots, adds summoned, Lobs thrown, a move elsewhere in its
/// Room. <see cref="Windup"/> marks the tick an attack's Telegraph starts, <see cref="Impact"/> the tick a
/// charging body slams into a wall, <see cref="Surface"/> the tick a buried body bursts up out of the sand and
/// <see cref="Vanish"/> the tick a body vanishes in a puff of dust, <see cref="Burst"/> the tick it bursts in
/// its own attack and dies. <see cref="Pull"/> drags the Wizard toward it by that many sub-Cells, and <see cref="Sparks"/> sets
/// Sparks on the open floor that many Cells round its feet, charging the water there.
/// </summary>
public readonly record struct EnemyAct(int MoveX, int MoveY, Shot? Fire = null)
{
    public static EnemyAct Still => default;

    public RingOfShots? Ring { get; init; }

    public Summoning? Summon { get; init; }

    public Lobbing? Lob { get; init; }

    public WallOfShots? Wall { get; init; }

    public Relocation? Relocate { get; init; }

    public bool Windup { get; init; }

    public bool Impact { get; init; }

    public bool Surface { get; init; }

    public bool Vanish { get; init; }

    public bool Burst { get; init; }

    public int Pull { get; init; }

    public int Sparks { get; init; }
}

/// <summary>
/// <paramref name="Count"/> Shots fired all round at once, evenly spaced from angle <paramref name="Offset"/>
/// (in <see cref="Turns.Whole"/> units, 0 straight up, clockwise), leaving out those within half of
/// <paramref name="GapWidth"/> of angle <paramref name="Gap"/>, so a lane stays open to slip through; with
/// <paramref name="Gaps"/> above 1, that many lanes evenly round, the first at <paramref name="Gap"/>.
/// </summary>
public readonly record struct RingOfShots(int Count, int Offset, int Gap, int GapWidth, int Speed, int Damage, int Gaps = 1)
{
    /// <summary>The angle of each Shot of the ring, the gaps left out.</summary>
    public IEnumerable<int> Angles()
    {
        const int Whole = Turns.Whole;
        for (var i = 0; i < Count; i++)
        {
            var angle = (((Offset + (i * Whole / Count)) % Whole) + Whole) % Whole;
            var open = true;
            for (var g = 0; g < Gaps && open; g++)
            {
                var off = Math.Abs(angle - ((((Gap + (g * Whole / Gaps)) % Whole) + Whole) % Whole));
                open = Math.Min(off, Whole - off) * 2 >= GapWidth;
            }

            if (open)
            {
                yield return angle;
            }
        }
    }
}

/// <summary>
/// Adds of <paramref name="Kinds"/> (one each) rising round the summoner behind the spawn Telegraph, as
/// many as fit while its Room holds at most <paramref name="Most"/> enemies besides Bosses.
/// </summary>
public readonly record struct Summoning(IReadOnlyList<NamespacedId> Kinds, int Most);

/// <summary>
/// <paramref name="Count"/> Lobs thrown at once: the first at the Wizard's feet, the rest up to
/// <paramref name="Spread"/> Cells round it, each landing after <paramref name="Flight"/> ticks; with
/// <paramref name="AlightEvery"/> above 0, every that many Cells of its splash land alight.
/// </summary>
public readonly record struct Lobbing(int Count, int Spread, int Flight, MaterialId Material, int Amount, int Damage, int AlightEvery = 0);

/// <summary>
/// A Wall: <paramref name="Count"/> Shots side by side, <paramref name="Spacing"/> Cells apart, square to angle
/// <paramref name="Angle"/> (in <see cref="Turns.Whole"/> units) and all flying along it, leaving out the
/// <paramref name="GapWidth"/> slots from slot <paramref name="Gap"/>, so a lane stays open to slip through.
/// </summary>
public readonly record struct WallOfShots(int Count, int Spacing, int Angle, int Gap, int GapWidth, int Speed, int Damage)
{
    /// <summary>How far across the Wall each of its Shots stands from its middle, in Cells, the gap left out.</summary>
    public IEnumerable<int> Offsets()
    {
        for (var i = 0; i < Count; i++)
        {
            if (i < Gap || i >= Gap + GapWidth)
            {
                yield return ((2 * i) - (Count - 1)) * Spacing / 2;
            }
        }
    }
}

/// <summary>
/// A move to another open Cell of the enemy's Room a walker can reach from its middle: between
/// <paramref name="Near"/> and <paramref name="Far"/> Cells of the Wizard, picked at random, or with
/// <paramref name="Nearest"/> the one nearest the Wizard; with <paramref name="Sand"/>, on sand or ash where one is.
/// </summary>
public readonly record struct Relocation(int Near, int Far, bool Sand = false, bool Nearest = false);

/// <summary>
/// How an Enemy Kind fights: each tick it reads its <see cref="EnemySense"/>, moves its <see cref="Enemy"/>
/// through its own phases (from <see cref="Start"/>) and says what it does. A brain holds only the numbers
/// it fights by; everything that changes lives on the Enemy, so the State Hash covers it.
/// </summary>
public abstract class EnemyBrain
{
    /// <summary>The first phase after the spawn Telegraph.</summary>
    public const byte Start = 1;

    private const int Sub = Position.SubCells;

    // Ticks blocked before an enemy steps aside, and how long it steps aside.
    private const int StuckTicks = 12;
    private const int DetourTicks = 30;

    /// <summary>The Cooldown an enemy starts with once spawned.</summary>
    public virtual (int Least, int Most) Opening => (30, 90);

    public abstract EnemyAct Think(ref Enemy self, in EnemySense sense);

    /// <summary>How far through its attack's Telegraph <paramref name="self"/> is, out of 256; -1 when it is not winding up.</summary>
    public virtual int Telegraph(in Enemy self) => -1;

    /// <summary>The ring of Shots <paramref name="self"/> is winding up to fire, if any, for its Telegraph.</summary>
    public virtual RingOfShots? RingAhead(in Enemy self) => null;

    /// <summary>Whether <paramref name="self"/> is rushing along its aim.</summary>
    public virtual bool Rushing(in Enemy self) => false;

    /// <summary>Whether <paramref name="self"/> stands stunned, open to the Wizard.</summary>
    public virtual bool Stunned(in Enemy self) => false;

    /// <summary>Whether <paramref name="self"/> is out of reach of the Wizard's Spells, and its touch hurts no one: buried, vanished or fallen.</summary>
    public virtual bool Untouchable(in Enemy self) => false;

    /// <summary>Whether <paramref name="self"/> swims under the sand, which it never leaves until it surfaces; only its wake shows.</summary>
    public virtual bool Buried(in Enemy self) => false;

    /// <summary>Whether <paramref name="self"/> is gone from sight, as between a vanishing and its return.</summary>
    public virtual bool Hidden(in Enemy self) => false;

    /// <summary>How far <paramref name="self"/> has faded from sight, out of 256, as before it vanishes; 0 while it shows whole.</summary>
    public virtual int Fading(in Enemy self) => 0;

    /// <summary>Whether <paramref name="self"/> lies fallen, to rise again unless fire takes it first.</summary>
    public virtual bool Downed(in Enemy self) => false;

    /// <summary>The Wall of Shots <paramref name="self"/> is winding up to fire, if any, for its Telegraph.</summary>
    public virtual WallOfShots? WallAhead(in Enemy self) => null;

    /// <summary>
    /// Called as <paramref name="self"/> runs out of Health: the Health it lies down to rise again with, having
    /// moved itself into its fallen phase, or 0 when it is slain.
    /// </summary>
    public virtual int Fall(ref Enemy self, in Health health) => 0;

    /// <summary>Whether a buried body may swim through a Cell of <paramref name="material"/>: sand or ash.</summary>
    public static bool Burrowable(MaterialId material) => material is MaterialId.Sand or MaterialId.Ash;
    /// <summary>Whether <paramref name="self"/> is rooted where it stands: it neither walks nor is pushed by the enemies crowding it.</summary>
    public virtual bool Rooted(in Enemy self) => false;

    /// <summary>Whether <paramref name="self"/> is dragging the Wizard toward it.</summary>
    public virtual bool Pulling(in Enemy self) => false;

    /// <summary>The Shot's velocity at <paramref name="angle"/> (in <see cref="Turns.Whole"/> units, 0 straight up, clockwise) and <paramref name="speed"/>.</summary>
    protected static (int X, int Y) Along(int angle, int speed)
    {
        var (sin, cos) = IntMath.SinCos(((angle % Turns.Whole) + Turns.Whole) % Turns.Whole);
        return ((int)IntMath.Scale(speed, sin), -(int)IntMath.Scale(speed, cos));
    }

    /// <summary>The ring of <paramref name="spokes"/> Shots round, left only with those within half of <paramref name="arc"/> of <paramref name="middle"/>: a fan to draw as a Telegraph.</summary>
    protected static RingOfShots Fan(int middle, int arc, int spokes, int speed) =>
        new(spokes, middle, middle + (Turns.Whole / 2), Turns.Whole - arc, speed, 1);

    /// <summary>A step of <paramref name="speed"/> along (dx, dy); blocked a while, a step aside, round the wall in the way.</summary>
    protected static EnemyAct Walk(ref Enemy self, in EnemySense sense, long dx, long dy, int speed)
    {
        if (self.Stuck >= StuckTicks && self.Detour == 0)
        {
            self.Detour = DetourTicks;
            self.Side = sense.Rng.NextBool() ? 1 : -1;
        }

        if (self.Detour > 0)
        {
            self.Detour--;

            // Mostly sideways, a little on: along the wall rather than into it.
            (dx, dy) = ((dx / 3) - (dy * self.Side), (dy / 3) + (dx * self.Side));
        }

        var (x, y) = Steering.Toward(dx, dy, speed);
        return new(x, y);
    }

    /// <summary>
    /// A step of <paramref name="speed"/> that keeps the Wizard between <paramref name="near"/> and
    /// <paramref name="far"/> Cells away: closing in, backing off, or circling it between.
    /// </summary>
    protected static EnemyAct Keep(ref Enemy self, in EnemySense sense, int near, int far, int speed)
    {
        var (dx, dy) = ((long)sense.ToWizardX, (long)sense.ToWizardY);
        var distance = sense.Distance;
        if (distance > far * Sub)
        {
            return Walk(ref self, sense, dx, dy, speed);
        }

        if (distance < near * Sub)
        {
            return Walk(ref self, sense, -dx, -dy, speed);
        }

        if (self.Side == 0 || sense.Rng.NextInt(120) == 0)
        {
            self.Side = sense.Rng.NextBool() ? 1 : -1;
        }

        return Walk(ref self, sense, -dy * self.Side, dx * self.Side, speed * 2 / 3);
    }
}

/// <summary>Walks straight at the Wizard.</summary>
public sealed class ChaseBrain : EnemyBrain
{
    public override EnemyAct Think(ref Enemy self, in EnemySense sense) =>
        Walk(ref self, sense, sense.ToWizardX, sense.ToWizardY, sense.Kind.Speed);
}

/// <summary>
/// Circles the Wizard at <see cref="Near"/> to <see cref="Far"/> Cells, then crouches for
/// <see cref="Windup"/> ticks (its Telegraph: it tracks the Wizard until the last <see cref="Lock"/>
/// ticks, then holds its line), dashes along that line at <see cref="DashSpeed"/> for up to
/// <see cref="DashTicks"/> ticks or until a wall stops it, and rests <see cref="RestTicks"/>.
/// </summary>
public sealed class DashBrain : EnemyBrain
{
    public const byte Stalk = Start;
    public const byte Crouch = 2;
    public const byte Dash = 3;
    public const byte Rest = 4;

    public int Near { get; init; } = 50;

    public int Far { get; init; } = 90;

    /// <summary>How near the Wizard must be, in Cells, for it to crouch.</summary>
    public int Reach { get; init; } = 130;

    public int Windup { get; init; } = 40;

    public int Lock { get; init; } = 14;

    public int DashSpeed { get; init; } = Position.SubCells * 9 / 4;

    public int DashTicks { get; init; } = 28;

    public int RestTicks { get; init; } = 50;

    public (int Least, int Most) Between { get; init; } = (60, 130);

    public override int Telegraph(in Enemy self) => self.Phase == Crouch ? (Windup - self.Timer) * 256 / Windup : -1;

    public override bool Rushing(in Enemy self) => self.Phase == Dash;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Crouch:
                if (self.Timer > Lock)
                {
                    (self.AimX, self.AimY) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, DashSpeed);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Dash, DashTicks);
                }

                return EnemyAct.Still;
            case Dash:
                if (--self.Timer <= 0 || self.Stuck > 0)
                {
                    (self.Phase, self.Timer) = (Rest, RestTicks);
                    return EnemyAct.Still;
                }

                return new(self.AimX, self.AimY);
            case Rest:
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Cooldown) = (Stalk, sense.Rng.NextInt(Between.Least, Between.Most + 1));
                }

                return EnemyAct.Still;
            default:
                if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
                {
                    (self.Phase, self.Timer, self.Stuck) = (Crouch, Windup, 0);
                    return EnemyAct.Still;
                }

                return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
        }
    }
}

/// <summary>
/// Keeps <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard, and when it may, swells for
/// <see cref="Windup"/> ticks (its Telegraph: it tracks the Wizard until the last <see cref="Lock"/>
/// ticks, then holds its aim), then fires a Shot along that aim.
/// </summary>
public sealed class KeepBrain : EnemyBrain
{
    public const byte Wander = Start;
    public const byte Swell = 2;

    public int Near { get; init; } = 70;

    public int Far { get; init; } = 140;

    /// <summary>How near the Wizard must be, in Cells, for it to fire.</summary>
    public int Reach { get; init; } = 220;

    public int Windup { get; init; } = 34;

    public int Lock { get; init; } = 8;

    public (int Least, int Most) Between { get; init; } = (80, 150);

    /// <summary>How fast its Shots fly, in sub-Cells per tick.</summary>
    public int ShotSpeed { get; init; } = Position.SubCells * 5 / 4;

    public int ShotDamage { get; init; } = 1;

    public override int Telegraph(in Enemy self) => self.Phase == Swell ? (Windup - self.Timer) * 256 / Windup : -1;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Phase == Swell)
        {
            if (self.Timer > Lock)
            {
                (self.AimX, self.AimY) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, ShotSpeed);
            }

            if (--self.Timer > 0)
            {
                return EnemyAct.Still;
            }

            (self.Phase, self.Cooldown) = (Wander, sense.Rng.NextInt(Between.Least, Between.Most + 1));
            return new(0, 0, new Shot(self.AimX, self.AimY, ShotDamage));
        }

        if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
        {
            (self.Phase, self.Timer) = (Swell, Windup);
            return EnemyAct.Still;
        }

        return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
    }
}

/// <summary>
/// Scuttles at the Wizard weaving from side to side, a full weave every <see cref="Beat"/> ticks, leaning
/// aside at most <see cref="Lean"/> out of 256 of its step, and runs straight in over the last
/// <see cref="Straight"/> Cells. <see cref="Enemy.Timer"/> counts through the beat.
/// </summary>
public sealed class WeaveBrain : EnemyBrain
{
    public int Beat { get; init; } = 48;

    public int Lean { get; init; } = 220;

    public int Straight { get; init; } = 36;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        var (dx, dy) = ((long)sense.ToWizardX, (long)sense.ToWizardY);
        if (sense.Distance <= Straight * Position.SubCells)
        {
            return Walk(ref self, sense, dx, dy, sense.Kind.Speed);
        }

        // A triangle wave from -Lean to Lean over one beat, turned across the way to the Wizard.
        self.Timer = (self.Timer + 1) % Beat;
        var lean = Math.Abs((self.Timer * 4 * Lean / Beat) - (2 * Lean)) - Lean;
        return Walk(ref self, sense, (dx * 256) - (dy * lean), (dy * 256) + (dx * lean), sense.Kind.Speed);
    }
}

/// <summary>
/// Keeps <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard, and when it may, heaves for
/// <see cref="Windup"/> ticks (its Telegraph) and lobs <see cref="Count"/> globs of <see cref="Material"/>:
/// the first at the Wizard's feet, the rest up to <see cref="Spread"/> Cells round it, landing after
/// <see cref="Flight"/> ticks.
/// </summary>
public sealed class LobBrain : EnemyBrain
{
    public const byte Lumber = Start;
    public const byte Heave = 2;

    public int Near { get; init; } = 80;

    public int Far { get; init; } = 150;

    /// <summary>How near the Wizard must be, in Cells, for it to lob.</summary>
    public int Reach { get; init; } = 200;

    public int Windup { get; init; } = 40;

    public (int Least, int Most) Between { get; init; } = (110, 180);

    public int Count { get; init; } = 2;

    public int Spread { get; init; } = 30;

    public int Flight { get; init; } = 44;

    public MaterialId Material { get; init; } = MaterialId.Fire;

    /// <summary>Cells of <see cref="Material"/> each glob splashes.</summary>
    public int Amount { get; init; } = 40;

    public int Damage { get; init; } = 1;

    public override int Telegraph(in Enemy self) => self.Phase == Heave ? (Windup - self.Timer) * 256 / Windup : -1;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Phase == Heave)
        {
            if (--self.Timer > 0)
            {
                return EnemyAct.Still;
            }

            (self.Phase, self.Cooldown) = (Lumber, sense.Rng.NextInt(Between.Least, Between.Most + 1));
            return EnemyAct.Still with { Lob = new Lobbing(Count, Spread, Flight, Material, Amount, Damage) };
        }

        if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
        {
            (self.Phase, self.Timer) = (Heave, Windup);
            return EnemyAct.Still;
        }

        return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
    }
}

/// <summary>
/// Drifts <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard, and when it may, flares for
/// <see cref="Windup"/> ticks (its Telegraph: the spokes of its ring drawn round it, turned to follow the
/// Wizard until the last <see cref="Lock"/>), then bursts a ring of <see cref="Shots"/> Shots all round, one
/// of them flying at where the Wizard stood. <see cref="Enemy.AimX"/> holds the angle of that Shot.
/// </summary>
public sealed class PulseBrain : EnemyBrain
{
    public const byte Drift = Start;
    public const byte Flare = 2;

    public int Near { get; init; } = 60;

    public int Far { get; init; } = 120;

    /// <summary>How near the Wizard must be, in Cells, for it to flare.</summary>
    public int Reach { get; init; } = 180;

    public int Windup { get; init; } = 42;

    public int Lock { get; init; } = 10;

    public (int Least, int Most) Between { get; init; } = (110, 180);

    public int Shots { get; init; } = 8;

    public int ShotSpeed { get; init; } = Position.SubCells * 7 / 8;

    public int ShotDamage { get; init; } = 1;

    public override int Telegraph(in Enemy self) => self.Phase == Flare ? (Windup - self.Timer) * 256 / Windup : -1;

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase == Flare ? Ring(self) : null;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Phase == Flare)
        {
            if (self.Timer > Lock)
            {
                self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
            }

            if (--self.Timer > 0)
            {
                return EnemyAct.Still;
            }

            (self.Phase, self.Cooldown) = (Drift, sense.Rng.NextInt(Between.Least, Between.Most + 1));
            return EnemyAct.Still with { Ring = Ring(self) };
        }

        if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
        {
            (self.Phase, self.Timer, self.AimX) = (Flare, Windup, IntMath.Angle(sense.ToWizardX, sense.ToWizardY));
            return EnemyAct.Still;
        }

        return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
    }

    // No gap: every Shot of the ring flies.
    private RingOfShots Ring(in Enemy self) => new(Shots, self.AimX, 0, 0, ShotSpeed, ShotDamage);
}

/// <summary>
/// Skates at the Wizard on its momentum: each tick it pushes toward the Wizard by one <see cref="Drag"/>th of
/// its kind's <see cref="EnemyKind.Speed"/> and loses one <see cref="Drag"/>th of its velocity, so it runs up to
/// about its Speed, overshoots the Wizard and curves back; a wall throws it back at half its speed.
/// <see cref="Enemy.AimX"/> and <see cref="Enemy.AimY"/> hold its velocity.
/// </summary>
public sealed class GlideBrain : EnemyBrain
{
    public int Drag { get; init; } = 40;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Stuck > 0)
        {
            (self.AimX, self.AimY, self.Stuck) = (-self.AimX / 2, -self.AimY / 2, 0);
        }

        var (px, py) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, sense.Kind.Speed / Drag);
        (self.AimX, self.AimY) = (self.AimX - (self.AimX / Drag) + px, self.AimY - (self.AimY / Drag) + py);
        return new(self.AimX, self.AimY);
    }
}

/// <summary>
/// Circles the Wizard <see cref="Orbit"/> Cells off, leaning in or out as it strays from that ring, and when
/// it may, stops and glows for <see cref="Windup"/> ticks (its Telegraph: it tracks the Wizard until the last
/// <see cref="Lock"/>, then holds its aim) and fires <see cref="Shots"/> Shots one after another along that aim,
/// <see cref="Gap"/> ticks apart.
/// </summary>
public sealed class OrbitBrain : EnemyBrain
{
    public const byte Circle = Start;
    public const byte Glow = 2;
    public const byte Fire = 3;

    public int Orbit { get; init; } = 56;

    /// <summary>How near the Wizard must be, in Cells, for it to glow.</summary>
    public int Reach { get; init; } = 160;

    public int Windup { get; init; } = 30;

    public int Lock { get; init; } = 8;

    public int Shots { get; init; } = 3;

    public int Gap { get; init; } = 7;

    public (int Least, int Most) Between { get; init; } = (90, 150);

    public int ShotSpeed { get; init; } = Position.SubCells * 11 / 10;

    public int ShotDamage { get; init; } = 1;

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Glow => (Windup - self.Timer) * 256 / Windup,
        Fire => 256,
        _ => -1,
    };

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Glow:
                if (self.Timer > Lock)
                {
                    (self.AimX, self.AimY) = Steering.Toward((long)sense.ToWizardX * 64, (long)sense.ToWizardY * 64, ShotSpeed);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Fire, Shots * Gap);
                }

                return EnemyAct.Still;
            case Fire:
                Shot? shot = self.Timer % Gap == 0 ? new Shot(self.AimX, self.AimY, ShotDamage) : null;
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Cooldown) = (Circle, sense.Rng.NextInt(Between.Least, Between.Most + 1));
                }

                return new(0, 0, shot);
            default:
                if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
                {
                    (self.Phase, self.Timer) = (Glow, Windup);
                    return EnemyAct.Still;
                }

                if (self.Side == 0)
                {
                    self.Side = sense.Rng.NextBool() ? 1 : -1;
                }

                // Round the Wizard, and in toward its ring (or out) by how far off it the wisp has strayed, all in 24 Cells off.
                var (dx, dy) = ((long)sense.ToWizardX, (long)sense.ToWizardY);
                var lean = Math.Clamp((sense.Distance - (Orbit * Position.SubCells)) * 256L / (24 * Position.SubCells), -256, 256);
                return Walk(ref self, sense, (-dy * self.Side * 256) + (dx * lean), (dx * self.Side * 256) + (dy * lean), sense.Kind.Speed);
        }
    }
}

/// <summary>
/// Hops at the Wizard like a forking bolt: it crackles in place <see cref="Between"/> ticks, then crouches
/// <see cref="Windup"/> ticks (its Telegraph: the line of its hop drawn, following the Wizard until the last
/// <see cref="Lock"/>) and hops <see cref="HopSpeed"/> a tick for <see cref="HopTicks"/> ticks, or until a wall
/// stops it, an eighth of a turn to one side of the Wizard and the next hop to the other, straight at it once
/// within <see cref="Straight"/> Cells; it trails Sparks as it hops. <see cref="Enemy.Side"/> is the side of
/// its next hop, <see cref="Enemy.AimX"/> and <see cref="Enemy.AimY"/> the hop's velocity.
/// </summary>
public sealed class HopBrain : EnemyBrain
{
    public const byte Crackle = Start;
    public const byte Crouch = 2;
    public const byte Hop = 3;

    /// <summary>How near the Wizard must be, in Cells, for it to hop.</summary>
    public int Reach { get; init; } = 220;

    public int Windup { get; init; } = 16;

    public int Lock { get; init; } = 6;

    public int HopSpeed { get; init; } = Position.SubCells * 3;

    public int HopTicks { get; init; } = 12;

    public int Straight { get; init; } = 40;

    public (int Least, int Most) Between { get; init; } = (40, 70);

    public override (int Least, int Most) Opening => (30, 70);

    public override int Telegraph(in Enemy self) => self.Phase == Crouch ? (Windup - self.Timer) * 256 / Windup : -1;

    public override bool Rushing(in Enemy self) => self.Phase == Hop;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Crouch:
                if (self.Timer > Lock)
                {
                    var aside = sense.Distance <= Straight * Position.SubCells ? 0 : self.Side * Turns.Whole / 8;
                    (self.AimX, self.AimY) = Along(IntMath.Angle(sense.ToWizardX, sense.ToWizardY) + aside, HopSpeed);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer, self.Stuck, self.Side) = (Hop, HopTicks, 0, -self.Side);
                }

                return EnemyAct.Still;
            case Hop:
                if (--self.Timer <= 0 || self.Stuck > 0)
                {
                    (self.Phase, self.Cooldown) = (Crackle, sense.Rng.NextInt(Between.Least, Between.Most + 1));
                    return EnemyAct.Still;
                }

                return new EnemyAct(self.AimX, self.AimY) { Sparks = 1 };
            default:
                if (self.Side == 0)
                {
                    self.Side = sense.Rng.NextBool() ? 1 : -1;
                }

                if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
                {
                    (self.Phase, self.Timer) = (Crouch, Windup);
                }

                return EnemyAct.Still;
        }
    }
}

/// <summary>
/// Keeps <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard, and when it may, charges for
/// <see cref="Windup"/> ticks (its Telegraph: the fan of its sweep drawn, <see cref="Arc"/> wide round the
/// Wizard, following it until the last <see cref="Lock"/>), then sweeps a stream of Shots across that fan,
/// one every <see cref="Every"/> ticks for <see cref="SweepTicks"/>, from one edge to the other.
/// <see cref="Enemy.AimX"/> holds the angle the sweep starts at, <see cref="Enemy.AimY"/> the way it turns.
/// </summary>
public sealed class SweepBrain : EnemyBrain
{
    public const byte Plant = Start;
    public const byte Charge = 2;
    public const byte Sweep = 3;

    public int Near { get; init; } = 70;

    public int Far { get; init; } = 140;

    /// <summary>How near the Wizard must be, in Cells, for it to charge.</summary>
    public int Reach { get; init; } = 200;

    public int Windup { get; init; } = 40;

    public int Lock { get; init; } = 10;

    /// <summary>How wide its sweep is, in <see cref="Turns.Whole"/> units.</summary>
    public int Arc { get; init; } = Turns.Whole / 4;

    public int SweepTicks { get; init; } = 64;

    public int Every { get; init; } = 8;

    public (int Least, int Most) Between { get; init; } = (100, 160);

    public int ShotSpeed { get; init; } = Position.SubCells * 5 / 4;

    public int ShotDamage { get; init; } = 1;

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Charge => (Windup - self.Timer) * 256 / Windup,
        Sweep => 256,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase == Charge ? Fan(self.AimX + (self.AimY * Arc / 2), Arc, 16, ShotSpeed) : null;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Charge:
                if (self.Timer > Lock)
                {
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY) - (self.AimY * Arc / 2);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Sweep, SweepTicks);
                }

                return EnemyAct.Still;
            case Sweep:
                var done = SweepTicks - self.Timer;
                Shot? shot = null;
                if (done % Every == 0)
                {
                    var (vx, vy) = Along(self.AimX + (self.AimY * Arc * done / SweepTicks), ShotSpeed);
                    shot = new Shot(vx, vy, ShotDamage);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Cooldown) = (Plant, sense.Rng.NextInt(Between.Least, Between.Most + 1));
                }

                return new(0, 0, shot);
            default:
                if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
                {
                    (self.Phase, self.Timer, self.AimY) = (Charge, Windup, sense.Rng.NextBool() ? 1 : -1);
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY) - (self.AimY * Arc / 2);
                    return EnemyAct.Still;
                }

                return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
        }
    }
}

/// <summary>
/// Keeps <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard, and when it may, charges for
/// <see cref="Windup"/> ticks (its Telegraph), over the last <see cref="PullTicks"/> of them dragging the
/// Wizard toward it by <see cref="PullSpeed"/> a tick while within <see cref="Reach"/> Cells, then
/// discharges: a ring of <see cref="Shots"/> Shots all round and Sparks <see cref="SparkRadius"/> Cells
/// round its feet.
/// </summary>
public sealed class PullBrain : EnemyBrain
{
    public const byte Lumber = Start;
    public const byte Charge = 2;

    public int Near { get; init; } = 40;

    public int Far { get; init; } = 90;

    /// <summary>How near the Wizard must be, in Cells, for it to charge and to be dragged.</summary>
    public int Reach { get; init; } = 120;

    public int Windup { get; init; } = 60;

    public int PullTicks { get; init; } = 44;

    /// <summary>How hard it drags the Wizard, in sub-Cells a tick: under the Wizard's walk, so walking away escapes it.</summary>
    public int PullSpeed { get; init; } = Position.SubCells * 3 / 10;

    public int Shots { get; init; } = 12;

    public int ShotSpeed { get; init; } = Position.SubCells;

    public int SparkRadius { get; init; } = 12;

    public (int Least, int Most) Between { get; init; } = (120, 180);

    public override int Telegraph(in Enemy self) => self.Phase == Charge ? (Windup - self.Timer) * 256 / Windup : -1;

    public override bool Pulling(in Enemy self) => self.Phase == Charge && self.Timer <= PullTicks;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Phase == Charge)
        {
            var pull = Pulling(self) && sense.Distance <= Reach * Position.SubCells ? PullSpeed : 0;
            if (--self.Timer > 0)
            {
                return EnemyAct.Still with { Pull = pull };
            }

            (self.Phase, self.Cooldown) = (Lumber, sense.Rng.NextInt(Between.Least, Between.Most + 1));
            return EnemyAct.Still with { Ring = new RingOfShots(Shots, IntMath.Angle(sense.ToWizardX, sense.ToWizardY), 0, 0, ShotSpeed, 1), Sparks = SparkRadius };
        }

        if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
        {
            (self.Phase, self.Timer) = (Charge, Windup);
            return EnemyAct.Still;
        }

        return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
    }
}

/// <summary>
/// Waddles straight at the Wizard, and once within <see cref="Reach"/> Cells swells for <see cref="Windup"/>
/// ticks (its Telegraph), standing still, then bursts: its spores splash where it stands and it dies. The
/// burst hurts a Wizard still within reach of its splash, so one that steps away in time is spared.
/// </summary>
public sealed class BurstBrain : EnemyBrain
{
    public const byte Waddle = Start;
    public const byte Swell = 2;

    public int Reach { get; init; } = Lob.Reach;

    public int Windup { get; init; } = 30;

    public override int Telegraph(in Enemy self) => self.Phase == Swell ? (Windup - self.Timer) * 256 / Windup : -1;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        if (self.Phase == Swell)
        {
            return --self.Timer > 0 ? EnemyAct.Still : EnemyAct.Still with { Burst = true };
        }

        if (sense.Distance <= Reach * Position.SubCells)
        {
            (self.Phase, self.Timer) = (Swell, Windup);
            return EnemyAct.Still with { Windup = true };
        }

        return Walk(ref self, sense, sense.ToWizardX, sense.ToWizardY, sense.Kind.Speed);
    }
}

/// <summary>
/// Creeps to <see cref="Near"/> to <see cref="Far"/> Cells from the Wizard for up to <see cref="CreepTicks"/>, then
/// roots where it stands for <see cref="RootTicks"/>. Rooted, whenever it may, it rattles for <see cref="Windup"/>
/// ticks (its Telegraph: the spokes of its fan drawn toward the Wizard, following it until the last
/// <see cref="Lock"/>) and fires <see cref="Fans"/> fans of <see cref="FanShots"/> thorns (of a ring of
/// <see cref="Spokes"/>), <see cref="FanEvery"/> ticks apart. <see cref="Enemy.AimX"/> holds the angle of its
/// fan, <see cref="Enemy.Round"/> the ticks it has left rooted.
/// </summary>
public sealed class RootBrain : EnemyBrain
{
    public const byte Creep = Start;
    public const byte Root = 2;
    public const byte Rattle = 3;
    public const byte Thorns = 4;

    public int Near { get; init; } = 70;

    public int Far { get; init; } = 130;

    public int CreepTicks { get; init; } = 180;

    public (int Least, int Most) RootTicks { get; init; } = (300, 420);

    /// <summary>How near the Wizard must be, in Cells, for it to rattle.</summary>
    public int Reach { get; init; } = 180;

    public int Windup { get; init; } = 36;

    public int Lock { get; init; } = 10;

    public (int Least, int Most) Between { get; init; } = (90, 140);

    public int Fans { get; init; } = 3;

    public int FanEvery { get; init; } = 10;

    public int FanShots { get; init; } = 3;

    public int Spokes { get; init; } = 32;

    public int ShotSpeed { get; init; } = Position.SubCells * 13 / 10;

    public override int Telegraph(in Enemy self) => self.Phase switch
    {
        Rattle => (Windup - self.Timer) * 256 / Windup,
        Thorns => 256,
        _ => -1,
    };

    public override RingOfShots? RingAhead(in Enemy self) => self.Phase is Rattle or Thorns ? Fan(self) : null;

    public override bool Rooted(in Enemy self) => self.Phase is Root or Rattle or Thorns;

    public override EnemyAct Think(ref Enemy self, in EnemySense sense)
    {
        switch (self.Phase)
        {
            case Root:
                if (--self.Round <= 0)
                {
                    (self.Phase, self.Timer) = (Creep, CreepTicks);
                    return EnemyAct.Still;
                }

                if (--self.Cooldown <= 0 && sense.Distance <= Reach * Position.SubCells)
                {
                    (self.Phase, self.Timer, self.AimX) = (Rattle, Windup, IntMath.Angle(sense.ToWizardX, sense.ToWizardY));
                    return EnemyAct.Still with { Windup = true };
                }

                return EnemyAct.Still;
            case Rattle:
                self.Round--;
                if (self.Timer > Lock)
                {
                    self.AimX = IntMath.Angle(sense.ToWizardX, sense.ToWizardY);
                }

                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Timer) = (Thorns, Fans * FanEvery);
                }

                return EnemyAct.Still;
            case Thorns:
                self.Round--;
                RingOfShots? fan = self.Timer % FanEvery == 0 ? Fan(self) : null;
                if (--self.Timer <= 0)
                {
                    (self.Phase, self.Cooldown) = (Root, sense.Rng.NextInt(Between.Least, Between.Most + 1));
                }

                return EnemyAct.Still with { Ring = fan };
            default:
                var distance = sense.Distance;
                if (--self.Timer <= 0 || (distance >= Near * Position.SubCells && distance <= Far * Position.SubCells))
                {
                    (self.Phase, self.Round, self.Cooldown) = (Root, sense.Rng.NextInt(RootTicks.Least, RootTicks.Most + 1), sense.Rng.NextInt(Between.Least / 2, Between.Most / 2 + 1));
                    return EnemyAct.Still;
                }

                return Keep(ref self, sense, Near, Far, sense.Kind.Speed);
        }
    }

    // Its FanShots spokes of a ring of Spokes round its aim; a gap takes the rest.
    private RingOfShots Fan(in Enemy self) =>
        new(Spokes, self.AimX - (FanShots / 2 * Turns.Whole / Spokes), self.AimX + (Turns.Whole / 2), Turns.Whole - (FanShots * Turns.Whole / Spokes), ShotSpeed, 1);
}
