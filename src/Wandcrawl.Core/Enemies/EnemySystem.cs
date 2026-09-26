using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// Runs every enemy in Entity order: counts down its spawn Telegraph, lets its brain think, walks it
/// (slowed by its Footing, kept apart from the others) and fires its Shots; an enemy touching the Wizard
/// hurts it and knocks it away. Draws from its own Rng stream.
/// </summary>
public sealed class EnemySystem(Entity wizard, MaterialLayer layer, Rng rng) : ISystem
{
    /// <summary>Ticks of Grace after the Wizard is hit.</summary>
    public const int WizardGrace = 60;

    /// <summary>How hard a hit knocks the Wizard, in sub-Cells per tick at first.</summary>
    public const int WizardKnock = Position.SubCells * 5 / 2;

    private const int Sub = Position.SubCells;

    // How hard enemies standing too close push each other apart, in sub-Cells per tick.
    private const int Crowding = Sub / 4;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    private readonly List<(Position At, int Radius)> _crowd = [];
    private readonly List<(Position At, Shot Shot)> _fired = [];

    /// <summary>Where Shots were fired on the last tick, on the ground, in Cells. Output for sound, never read back.</summary>
    public IReadOnlyList<(Position At, Shot Shot)> Fired => _fired;

    public void Update(Run run)
    {
        var world = run.World;
        var kinds = run.Content.Enemies;
        _fired.Clear();
        _crowd.Clear();
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                _crowd.Add((positions[i], enemies[i].Active ? kinds[enemies[i].Kind].Radius : 0));
            }
        }

        var target = world.Get<Position>(wizard);
        ref var hurt = ref world.Get<Health>(wizard);
        var airborne = world.Get<Wizard>(wizard).Airborne;
        var index = 0;
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var healths = chunk.GetSpan<Health>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++, index++)
            {
                ref var enemy = ref enemies[i];
                ref var at = ref positions[i];
                if (healths[i].Dead)
                {
                    continue;
                }

                var kind = kinds[enemy.Kind];
                if (!enemy.Active)
                {
                    if (--enemy.Timer <= 0)
                    {
                        var (least, most) = kind.Brain.Opening;
                        (enemy.Phase, enemy.Timer, enemy.Cooldown) = (EnemyBrain.Start, 0, rng.NextInt(least, most + 1));
                    }

                    continue;
                }

                var act = kind.Brain.Think(ref enemy, new EnemySense(at, target, kind, rng));
                Move(ref enemy, ref at, act, kind.Radius, index);
                if (act.Fire is { } shot)
                {
                    _fired.Add((at, shot));
                }

                if (!hurt.Dead && !airborne && Steering.Within(at, target, kind.Radius + WizardSystem.Radius + 1))
                {
                    var (kx, ky) = Steering.Toward((long)(target.X - at.X) * 64, (long)(target.Y - at.Y) * 64, WizardKnock);
                    hurt.Hurt(kind.ContactDamage, WizardGrace, kx, ky);
                }
            }
        }

        foreach (var (at, shot) in _fired)
        {
            world.Create(at, shot);
        }
    }

    /// <summary>Walks the enemy by its act, slowed by its Footing and pushed from the enemies crowding it, and counts the ticks it is blocked.</summary>
    private void Move(ref Enemy enemy, ref Position at, EnemyAct act, int radius, int self)
    {
        var (dx, dy) = (act.MoveX, act.MoveY);
        var percent = FootingCatalog.At(layer, at.CellX, at.CellY).SpeedPercent;
        (dx, dy) = (dx * percent / 100, dy * percent / 100);
        for (var j = 0; j < _crowd.Count; j++)
        {
            var (other, reach) = _crowd[j];
            if (j != self && reach > 0 && Steering.Within(at, other, radius + reach))
            {
                var (px, py) = other == at ? (j < self ? Crowding : -Crowding, 0) : Steering.Toward((long)(at.X - other.X) * 64, (long)(at.Y - other.Y) * 64, Crowding);
                (dx, dy) = (dx + px, dy + py);
            }
        }

        if (dx == 0 && dy == 0)
        {
            enemy.Stuck = 0;
            return;
        }

        var before = at;
        at = Body.Walk(layer, at, dx, dy, radius);
        var moved = Steering.Length(at.X - before.X, at.Y - before.Y);
        enemy.Stuck = moved * 2 < Steering.Length(act.MoveX, act.MoveY) * percent / 100 ? enemy.Stuck + 1 : 0;
    }
}
