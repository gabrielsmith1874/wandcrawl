using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// A Shot an enemy fired: its velocity in sub-Cells per tick, the Health it takes from the Wizard and
/// its age in ticks. Its <see cref="Position"/> is the point on the ground under it.
/// </summary>
public record struct Shot(int Vx, int Vy, int Damage) : IStateHashed
{
    /// <summary>How high above its ground point a Shot flies and is drawn, in Cells: an enemy's mouth.</summary>
    public const int Height = 8;

    /// <summary>Ticks a Shot flies before it falls apart.</summary>
    public const int Lifetime = 200;

    /// <summary>How near the Wizard's feet a Shot's ground point must pass to hit it, in Cells.</summary>
    public const int Reach = WizardSystem.Radius + 3;

    public int Age { get; set; }

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Vx);
        hasher.Add(Vy);
        hasher.Add(Damage);
        hasher.Add(Age);
    }
}

/// <summary>What a Shot met on the last tick: a wall, steam it dissolved in, or the Wizard.</summary>
public enum ShotEnd : byte
{
    Wall,
    Steam,
    Wizard,
}

/// <summary>
/// Moves every Shot in Entity order a Cell at a time: a wall stops it, steam dissolves it (steam is
/// cover), and it hits the Wizard when it passes within <see cref="Shot.Reach"/> of its feet, unless
/// the Wizard is in Grace, knocking it along the Shot's way.
/// </summary>
public sealed class ShotSystem(Entity wizard, MaterialLayer layer) : ISystem
{
    private static readonly QueryDescription Flying = new QueryDescription().WithAll<Shot, Position>();

    private readonly List<Entity> _gone = [];
    private readonly List<(ShotEnd End, int X, int Y)> _ends = [];

    /// <summary>Where Shots ended on the last tick, on the ground, in Cells. Output for sound and light, never read back.</summary>
    public IReadOnlyList<(ShotEnd End, int X, int Y)> Ends => _ends;

    public void Update(Run run)
    {
        var world = run.World;
        _ends.Clear();
        var target = world.Get<Position>(wizard);
        ref var health = ref world.Get<Health>(wizard);
        var airborne = world.Get<Wizard>(wizard).Airborne;
        foreach (ref var chunk in world.Query(Flying))
        {
            var shots = chunk.GetSpan<Shot>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (!Fly(ref shots[i], ref positions[i], target, ref health, airborne))
                {
                    _gone.Add(chunk.Entities[i]);
                }
            }
        }

        foreach (var entity in _gone)
        {
            world.Destroy(entity);
        }

        _gone.Clear();
    }

    private bool Fly(ref Shot shot, ref Position at, Position target, ref Health health, bool airborne)
    {
        if (++shot.Age > Shot.Lifetime)
        {
            return false;
        }

        var steps = (Math.Max(Math.Abs(shot.Vx), Math.Abs(shot.Vy)) / Position.SubCells) + 1;
        var start = at;
        for (var s = 1; s <= steps; s++)
        {
            at = new Position(start.X + (shot.Vx * s / steps), start.Y + (shot.Vy * s / steps));
            var (x, y) = (at.CellX, at.CellY);
            if (FootingCatalog.At(layer, x, y).Impassable)
            {
                _ends.Add((ShotEnd.Wall, x, y));
                return false;
            }

            if (layer.TryGetCell(x, y, out var cell) && cell.Material == MaterialId.Steam)
            {
                _ends.Add((ShotEnd.Steam, x, y));
                return false;
            }

            if (!health.Dead && Steering.Within(at, target, Shot.Reach))
            {
                if (health.Grace > 0 || airborne)
                {
                    // The Wizard in Grace, or in the air in a Dodge Roll, lets it pass.
                    continue;
                }

                var (kx, ky) = Steering.Toward((long)shot.Vx * 64, (long)shot.Vy * 64, EnemySystem.WizardKnock);
                health.Hurt(shot.Damage, EnemySystem.WizardGrace, kx, ky);
                _ends.Add((ShotEnd.Wizard, x, y));
                return false;
            }
        }

        return true;
    }
}
