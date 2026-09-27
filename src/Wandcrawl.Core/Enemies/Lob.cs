using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// A glob an enemy lobbed, flying in an arc over everything to land on the ground at
/// (<see cref="ToX"/>, <see cref="ToY"/>), in sub-Cells, after <see cref="Flight"/> ticks, where it
/// splashes <see cref="Amount"/> Cells of <see cref="Material"/> (every <see cref="AlightEvery"/>th alight,
/// when above 0) and hurts the Wizard it lands on. Its <see cref="Position"/> is the point on the ground under it.
/// </summary>
public record struct Lob(int ToX, int ToY, int Flight, MaterialId Material, int Amount, int Damage, int AlightEvery = 0) : IStateHashed
{
    /// <summary>How high it flies at the top of its arc, in Cells.</summary>
    public const int Peak = 40;

    /// <summary>How near the Wizard's feet it must land to hurt it, in Cells.</summary>
    public const int Reach = WizardSystem.Radius + 6;

    public int Age { get; set; }

    /// <summary>How high over its ground point it flies now, in Cells: a parabola over its flight.</summary>
    public readonly int Height => Flight <= 0 ? 0 : 4 * Peak * Age * (Flight - Age) / (Flight * Flight);

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(ToX);
        hasher.Add(ToY);
        hasher.Add(Flight);
        hasher.Add((int)Material);
        hasher.Add(Amount);
        hasher.Add(Damage);
        hasher.Add(AlightEvery);
        hasher.Add(Age);
    }
}

/// <summary>
/// Flies every Lob in Entity order toward where it lands, and lands it: its Material splashes round the
/// spot as Deposits, and the Wizard standing within <see cref="Lob.Reach"/> is hurt and knocked away,
/// unless in Grace or vanished in a Blink.
/// </summary>
public sealed class LobSystem(Entity wizard, MaterialLayer layer) : ISystem
{
    // A splash is laid as Deposits round its middle, this many Cells out.
    private const int SplashStep = 4;

    // A splash lies only on open floor: never on a wall, a pillar or a shut Door's slab.
    private static readonly Predicate<Cell> Open = cell => !FootingCatalog.Of(cell).Impassable;

    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Lob, Position>();

    private readonly List<Entity> _landed = [];
    private readonly List<(int X, int Y, MaterialId Material)> _splashes = [];

    /// <summary>Where Lobs landed on the last tick, in Cells. Output for sound and sight, never read back.</summary>
    public IReadOnlyList<(int X, int Y, MaterialId Material)> Splashes => _splashes;

    public void Update(Run run)
    {
        var world = run.World;
        _splashes.Clear();
        var target = world.Get<Position>(wizard);
        ref var health = ref world.Get<Health>(wizard);
        var vanished = world.Get<Wizard>(wizard).Vanished;
        foreach (ref var chunk in world.Query(Flying))
        {
            var lobs = chunk.GetSpan<Lob>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                ref var lob = ref lobs[i];
                ref var at = ref positions[i];
                var left = Math.Max(1, lob.Flight - lob.Age);
                at = new Position(at.X + ((lob.ToX - at.X) / left), at.Y + ((lob.ToY - at.Y) / left));
                if (++lob.Age < lob.Flight)
                {
                    continue;
                }

                at = new Position(lob.ToX, lob.ToY);
                Splash(lob, at.CellX, at.CellY);
                // Hurt(0) would still grant Grace, so a harmless Lob touches no one.
                if (lob.Damage > 0 && !health.Dead && !vanished && Steering.Within(at, target, Lob.Reach))
                {
                    var (kx, ky) = Steering.Toward((long)(target.X - at.X) * 64, (long)(target.Y - at.Y) * 64, EnemySystem.WizardKnock);
                    health.Hurt(lob.Damage, EnemySystem.WizardGrace, kx, ky);
                }

                _landed.Add(chunk.Entities[i]);
            }
        }

        foreach (var entity in _landed)
        {
            world.Destroy(entity);
        }

        _landed.Clear();
    }

    /// <summary>Lays the Lob's Material round (x, y) on open floor: a Deposit in the middle, then round it, until its amount is laid.</summary>
    private void Splash(in Lob lob, int x, int y)
    {
        _splashes.Add((x, y, lob.Material));
        var left = lob.Amount - layer.Deposit(x, y, lob.Material, lob.Amount, lob.AlightEvery, Open);
        ReadOnlySpan<(int X, int Y)> round = [(1, 0), (0, 1), (-1, 0), (0, -1), (1, 1), (-1, 1), (-1, -1), (1, -1)];
        foreach (var (dx, dy) in round)
        {
            if (left <= 0)
            {
                break;
            }

            left -= layer.Deposit(x + (dx * SplashStep), y + (dy * SplashStep), lob.Material, left, lob.AlightEvery, Open);
        }
    }
}
