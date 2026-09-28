using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>What an enemy did on the last tick that is heard or seen: started a Telegraph, fired, summoned adds, lobbed, slammed into a wall, burst up out of the sand or vanished.</summary>
public enum EnemyEvent : byte
{
    Windup,
    Fired,
    Summoned,
    Lobbed,
    Impact,
    Surfaced,
    Vanished,
}

/// <summary>
/// Runs every enemy in Entity order: counts down its spawn Telegraph, lets its brain think, walks it
/// (slowed by its Footing, kept apart from the others, and a buried one only through sand) unless it is
/// rooted, fires its Shots, rings and Walls of Shots and throws its Lobs; one that bursts splashes where it
/// stands, hurting the Wizard within reach, and dies. An enemy touching the Wizard hurts it and knocks it
/// away, unless it is out of reach. Adds it summons, and the moves it makes elsewhere in its Room, are asked
/// of the <see cref="EncounterSystem"/> through <see cref="Summons"/> and <see cref="Relocations"/>. Draws from its own Rng stream.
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
    private readonly List<(Position At, Lob Lob)> _lobbed = [];
    private readonly List<(Position At, int Room, Summoning Summon)> _summons = [];
    private readonly List<(Entity Enemy, int Room, Relocation Move)> _relocations = [];
    private readonly List<(EnemyEvent What, Position At, EnemyKindId Kind)> _events = [];

    /// <summary>What enemies did on the last tick, where, by kind. Output for sound and sight, never read back.</summary>
    public IReadOnlyList<(EnemyEvent What, Position At, EnemyKindId Kind)> Events => _events;

    /// <summary>The adds summoned on the last tick: where the summoner stands, its Room, and what it calls up. Read by the <see cref="EncounterSystem"/>, which spawns them.</summary>
    public IReadOnlyList<(Position At, int Room, Summoning Summon)> Summons => _summons;

    /// <summary>The enemies that asked on the last tick to move elsewhere in their Room, and how. Read by the <see cref="EncounterSystem"/>, which moves them.</summary>
    public IReadOnlyList<(Entity Enemy, int Room, Relocation Move)> Relocations => _relocations;

    public void Update(Run run)
    {
        var world = run.World;
        var kinds = run.Content.Enemies;
        _fired.Clear();
        _lobbed.Clear();
        _summons.Clear();
        _relocations.Clear();
        _events.Clear();
        _crowd.Clear();
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var kind = kinds[enemies[i].Kind];
                _crowd.Add((positions[i], enemies[i].Active && !kind.Brain.Untouchable(enemies[i]) ? kind.Radius : 0));
            }
        }

        var target = world.Get<Position>(wizard);
        ref var hurt = ref world.Get<Health>(wizard);
        var vanished = world.Get<Wizard>(wizard).Vanished;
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

                var underfoot = layer.TryGetCell(at.CellX, at.CellY, out var cell) ? cell.Material : MaterialId.None;
                var act = kind.Brain.Think(ref enemy, new EnemySense(at, target, kind, rng) { Underfoot = underfoot, Health = healths[i] });
                if (kind.Brain.Rooted(enemy))
                {
                    enemy.Stuck = 0;
                }
                else
                {
                    Move(ref enemy, ref at, act, kind.Radius, index, kind.Brain.Buried(enemy));
                }

                Act(enemy, at, act, target);
                if (act.Burst)
                {
                    // The burst only hurts; its spores are laid as it is slain, as any slain puffball's are.
                    _lobbed.Add((at, new Lob(at.X, at.Y, 1, MaterialId.Gas, 0, 1)));
                    healths[i].Points = 0;
                    continue;
                }

                if (act.Sparks > 0)
                {
                    Discharge(layer, at.CellX, at.CellY, act.Sparks);
                }

                if (act.Pull > 0 && !hurt.Dead && !vanished && !Steering.Within(at, target, kind.Radius + WizardSystem.Radius + 2))
                {
                    ref var dragged = ref world.Get<Position>(wizard);
                    var (px, py) = Steering.Toward((long)(at.X - dragged.X) * 64, (long)(at.Y - dragged.Y) * 64, act.Pull);
                    dragged = Body.Walk(layer, dragged, px, py, WizardSystem.Radius);
                    target = dragged;
                }

                if (act.Relocate is { } move)
                {
                    _relocations.Add((chunk.Entities[i], enemy.Room, move));
                }

                if (!hurt.Dead && !vanished && !kind.Brain.Untouchable(enemy) && Steering.Within(at, target, kind.Radius + WizardSystem.Radius + 1))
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

        foreach (var (at, lob) in _lobbed)
        {
            world.Create(at, lob);
        }
    }

    /// <summary>Gathers what an enemy standing at <paramref name="at"/> fires, lobs and summons by <paramref name="act"/>, the Wizard at <paramref name="target"/>.</summary>
    private void Act(in Enemy enemy, Position at, in EnemyAct act, Position target)
    {
        if (act.Windup)
        {
            _events.Add((EnemyEvent.Windup, at, enemy.Kind));
        }

        if (act.Impact)
        {
            _events.Add((EnemyEvent.Impact, at, enemy.Kind));
        }

        if (act.Surface)
        {
            _events.Add((EnemyEvent.Surfaced, at, enemy.Kind));
        }

        if (act.Vanish)
        {
            _events.Add((EnemyEvent.Vanished, at, enemy.Kind));
        }

        if (act.Fire is { } shot)
        {
            _fired.Add((at, shot));
            _events.Add((EnemyEvent.Fired, at, enemy.Kind));
        }

        if (act.Ring is { } ring)
        {
            foreach (var angle in ring.Angles())
            {
                var (sin, cos) = IntMath.SinCos(angle);
                _fired.Add((at, new Shot((int)IntMath.Scale(ring.Speed, sin), -(int)IntMath.Scale(ring.Speed, cos), ring.Damage)));
            }

            _events.Add((EnemyEvent.Fired, at, enemy.Kind));
        }

        if (act.Wall is { } wall)
        {
            var (sin, cos) = IntMath.SinCos(wall.Angle);
            var (vx, vy) = ((int)IntMath.Scale(wall.Speed, sin), -(int)IntMath.Scale(wall.Speed, cos));
            foreach (var offset in wall.Offsets())
            {
                // Across the Wall is a quarter turn clockwise from its way.
                _fired.Add((new Position(at.X + (int)IntMath.Scale(offset * Sub, cos), at.Y + (int)IntMath.Scale(offset * Sub, sin)), new Shot(vx, vy, wall.Damage)));
            }

            _events.Add((EnemyEvent.Fired, at, enemy.Kind));
        }

        if (act.Summon is { } summon)
        {
            _summons.Add((at, enemy.Room, summon));
            _events.Add((EnemyEvent.Summoned, at, enemy.Kind));
        }

        if (act.Lob is { } lob)
        {
            for (var i = 0; i < lob.Count; i++)
            {
                // The first lands at the Wizard's feet, the rest round it.
                var (dx, dy) = i == 0 ? (0, 0) : IntMath.Around(0, 0, rng.NextInt(lob.Spread / 2, lob.Spread + 1), (rng.NextInt(Turns.Whole / lob.Count) + (i * Turns.Whole / lob.Count)) % Turns.Whole);
                _lobbed.Add((at, new Lob(target.X + (dx * Sub), target.Y + (dy * Sub), lob.Flight, lob.Material, lob.Amount, lob.Damage, lob.AlightEvery)));
            }

            _events.Add((EnemyEvent.Lobbed, at, enemy.Kind));
        }
    }

    /// <summary>
    /// Sets Sparks on the open Cells within <paramref name="radius"/> of world Cell (x, y) that hold nothing over
    /// their Ground, and charges the water among them; walls, and what lies over the floor, are left to the
    /// Sparks' Reactions round them.
    /// </summary>
    internal static void Discharge(MaterialLayer layer, int x, int y, int radius)
    {
        for (var dy = -radius; dy <= radius; dy++)
        {
            var reach = (int)IntMath.Sqrt(((long)radius * radius) - ((long)dy * dy));
            for (var dx = -reach; dx <= reach; dx++)
            {
                if (!layer.TryGetCell(x + dx, y + dy, out var cell) || FootingCatalog.Of(cell).Impassable)
                {
                    continue;
                }

                if (cell.Material == MaterialId.Water)
                {
                    layer.Place(x + dx, y + dy, MaterialId.ChargedWater);
                }
                else if (cell.IsBare)
                {
                    layer.Place(x + dx, y + dy, MaterialId.Spark);
                }
            }
        }
    }

    /// <summary>
    /// Walks the enemy by its act, slowed by its Footing and pushed from the enemies crowding it, and counts the
    /// ticks it is blocked. A <paramref name="buried"/> one is blocked by any Cell it cannot burrow through.
    /// </summary>
    private void Move(ref Enemy enemy, ref Position at, EnemyAct act, int radius, int self, bool buried)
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
        if (buried)
        {
            // Under the sand it keeps to the sand: a step onto anything else is no step at all.
            var to = new Position(at.X + dx, at.Y + dy);
            enemy.Stuck = layer.TryGetCell(to.CellX, to.CellY, out var ahead) && EnemyBrain.Burrowable(ahead.Material) ? 0 : enemy.Stuck + 1;
            at = enemy.Stuck == 0 ? to : at;
            return;
        }

        at = Body.Walk(layer, at, dx, dy, radius);
        var moved = Steering.Length(at.X - before.X, at.Y - before.Y);
        enemy.Stuck = moved * 2 < Steering.Length(act.MoveX, act.MoveY) * percent / 100 ? enemy.Stuck + 1 : 0;
    }
}
