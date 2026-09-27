using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// An enemy: its kind, the Room it fights in, and what its brain is doing. <see cref="Phase"/> is
/// <see cref="Spawning"/> while its spawn Telegraph shows, then one of its brain's own; <see cref="Timer"/>
/// counts the ticks left in the phase, <see cref="Cooldown"/> those until it may attack again. <see cref="AimX"/>
/// and <see cref="AimY"/> are the way it will dash or shoot, <see cref="Side"/> the way it circles (1 or -1),
/// <see cref="Stuck"/> the ticks its walk has been blocked, <see cref="Detour"/> those left stepping round what blocked it,
/// <see cref="Round"/> the attacks it has made, which picks the next of a brain that takes turns, and
/// <see cref="Stage"/> how far through its fight it is: a tomb shroud risen again, a Boss unbound;
/// <see cref="Risen"/> whether it has already risen again once from being slain.
/// <see cref="Gold"/> is what it drops when slain: its kind's for an enemy of an Encounter, none for an add.
/// </summary>
public record struct Enemy(EnemyKindId Kind, int Room) : IStateHashed
{
    public const byte Spawning = 0;

    /// <summary>The <see cref="Stage"/> of an enemy whose fight is over, slain with its Boss: it never rises again.</summary>
    public const int Spent = int.MaxValue;

    public byte Phase { get; set; }

    public int Timer { get; set; }

    public int Cooldown { get; set; }

    public int AimX { get; set; }

    public int AimY { get; set; }

    public int Side { get; set; }

    public int Stuck { get; set; }

    public int Detour { get; set; }

    public int Round { get; set; }

    public int Gold { get; set; }

    public int Stage { get; set; }

    public bool Risen { get; set; }

    public readonly bool Active => Phase != Spawning;

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Kind.Index);
        hasher.Add(Room);
        hasher.Add(Phase);
        hasher.Add(Timer);
        hasher.Add(Cooldown);
        hasher.Add(AimX);
        hasher.Add(AimY);
        hasher.Add(Side);
        hasher.Add(Stuck);
        hasher.Add(Detour);
        hasher.Add(Round);
        hasher.Add(Gold);
        hasher.Add(Stage);
        hasher.Add(Risen ? 1 : 0);
    }
}
