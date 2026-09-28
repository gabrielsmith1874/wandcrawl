using Arch.Core;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Movement;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Enemies;

/// <summary>What happened to a body on the last tick, where, in Cells, and to which Enemy Kind (none for the Wizard).</summary>
public enum BodyEvent : byte
{
    Ignited,
    Quenched,
    Shocked,
    Slain,
    Downed,
}

/// <summary>
/// Tends every body with Health, the Wizard first, then the enemies in Entity order: counts down its
/// Grace and hit flash, moves it by its Knockback, and lets the Materials under its feet act on it. Fire
/// sets it Burning, as does the flame of a lit brazier an enemy touches (never the Wizard); Burning hurts
/// an enemy now and then, never the Wizard, and sets alight whatever burns underfoot, until it burns out
/// or water puts it out. An enemy of an Aflame kind burns always, unhurt, but in water. Charged water shocks an enemy standing in it now and then, never the Wizard. An enemy of a kind
/// with Regrowth heals on moss and grass while not Burning, and a Boss heals for each Tethered enemy alive in
/// its Room. An enemy with no Health left is slain, drops its Gold as Coins where it fell, leaves its spores, if
/// any, and is taken out of the world, asking for what it Splits into through <see cref="Splits"/> when
/// slain while not Burning (never with its Boss), unless its brain lies it down to rise again; fire catching
/// one lying so slays it for good. A Run that holds enemies worth Gold registers
/// <see cref="Coin"/>, so the Coins are hashed.
/// </summary>
/// <param name="braziers">The foot of every lit brazier, which the scene may refill between Floors.</param>
public sealed class HealthSystem(Entity wizard, MaterialLayer layer, IReadOnlyList<(int X, int Y)>? braziers = null) : ISystem
{
    /// <summary>Ticks the Wizard burns, and the steps standing in fire keeps it alight by; a whole number of the one in the other.</summary>
    public const int WizardBurnTicks = 70;

    public const int WizardBurnEvery = 35;

    /// <summary>Ticks an enemy burns, every how many it is hurt meanwhile, and by how much.</summary>
    public const int EnemyBurnTicks = 140;

    public const int EnemyBurnEvery = 20;

    public const int EnemyBurnDamage = 2;

    /// <summary>Every how many ticks charged water shocks an enemy standing in it, and by how much.</summary>
    public const int ShockEvery = 20;

    public const int ShockDamage = 2;

    /// <summary>Ticks between the heals a Boss takes from the enemies Tethered to it.</summary>
    public const int TetherEvery = 30;

    // A Burning body sets alight what burns under it every this many ticks.
    private const int SpreadEvery = 6;

    private static readonly QueryDescription Enemies = new QueryDescription().WithAll<Enemy, Health, Position>();

    private readonly List<Entity> _slain = [];
    private readonly List<(int X, int Y, int Gold)> _drops = [];
    private readonly List<(Position At, int Amount)> _spores = [];
    private readonly List<(Position At, int Room, Summoning Summon)> _splits = [];
    private int[] _tethers = [];
    private readonly List<(BodyEvent What, int X, int Y, EnemyKindId? Kind)> _events = [];
    private readonly List<(int X, int Y, int Damage)> _wounds = [];
    private readonly IReadOnlyList<(int X, int Y)> _braziers = braziers ?? [];

    /// <summary>What happened to bodies on the last tick. Output for sound and sight, never read back.</summary>
    public IReadOnlyList<(BodyEvent What, int X, int Y, EnemyKindId? Kind)> Events => _events;

    /// <summary>Where Burning or a shock hurt an enemy on the last tick, in Cells, and by how much. Output for sight, never read back.</summary>
    public IReadOnlyList<(int X, int Y, int Damage)> Wounds => _wounds;

    /// <summary>What the enemies slain on the last tick Split into: where each fell, its Room, and what crawls out. Read by the <see cref="EncounterSystem"/>, which spawns them.</summary>
    public IReadOnlyList<(Position At, int Room, Summoning Summon)> Splits => _splits;

    public void Update(Run run)
    {
        var world = run.World;
        _events.Clear();
        _wounds.Clear();
        _splits.Clear();
        if (world.Get<Wizard>(wizard).Vanished)
        {
            // A vanished Wizard is not there to be pushed.
            ref var held = ref world.Get<Health>(wizard);
            (held.KnockX, held.KnockY) = (0, 0);
        }

        Tend(run.Tick, ref world.Get<Health>(wizard), ref world.Get<Position>(wizard), WizardSystem.Radius, null, WizardBurnTicks, WizardBurnEvery, 0, EnemySystem.WizardGrace, false);
        CountTethers(world, run.Content);
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var healths = chunk.GetSpan<Health>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                if (!enemies[i].Active)
                {
                    continue;
                }

                var kind = enemies[i].Kind;
                var def = run.Content.Enemies[kind];
                Tend(run.Tick, ref healths[i], ref positions[i], def.Radius, kind, EnemyBurnTicks, EnemyBurnEvery, def.Aflame ? 0 : EnemyBurnDamage, 0, def.Aflame, def.Regrowth);
                var room = enemies[i].Room;
                if (def.TetherHeal > 0 && !healths[i].Dead && room >= 0 && room < _tethers.Length && run.Tick % TetherEvery == 0)
                {
                    healths[i].Points = Math.Min(healths[i].Max, healths[i].Points + (def.TetherHeal * _tethers[room]));
                }

                if (def.Brain.Downed(enemies[i]) && healths[i].Burning > 0)
                {
                    healths[i].Points = 0;
                }
                else if (healths[i].Dead && def.Brain.Fall(ref enemies[i], healths[i]) is > 0 and var rise)
                {
                    (healths[i].Points, healths[i].Burning, healths[i].KnockX, healths[i].KnockY) = (rise, 0, 0, 0);
                    _events.Add((BodyEvent.Downed, positions[i].CellX, positions[i].CellY, kind));
                }

                if (healths[i].Dead)
                {
                    _slain.Add(chunk.Entities[i]);
                    _events.Add((BodyEvent.Slain, positions[i].CellX, positions[i].CellY, kind));
                    if (enemies[i].Gold > 0)
                    {
                        _drops.Add((positions[i].CellX, positions[i].CellY, enemies[i].Gold));
                    }

                    if (def.Spores > 0)
                    {
                        _spores.Add((positions[i], def.Spores));
                    }

                    if (def.SplitsInto is { } split && healths[i].Burning == 0 && enemies[i].Stage != Enemy.Spent)
                    {
                        _splits.Add((positions[i], room, split));
                    }
                }
            }
        }

        foreach (var entity in _slain)
        {
            world.Destroy(entity);
        }

        foreach (var (at, amount) in _spores)
        {
            world.Create(at, new Lob(at.X, at.Y, 1, MaterialId.Gas, amount, 0));
        }

        _slain.Clear();
        _spores.Clear();
        foreach (var (x, y, gold) in _drops)
        {
            CoinSystem.Drop(world, layer, x, y, gold);
        }

        _drops.Clear();
    }

    /// <summary>Counts the Tethered enemies past their spawn Telegraph in each Room.</summary>
    private void CountTethers(World world, Content content)
    {
        Array.Clear(_tethers);
        foreach (ref var chunk in world.Query(Enemies))
        {
            var enemies = chunk.GetSpan<Enemy>();
            var healths = chunk.GetSpan<Health>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var room = enemies[i].Room;
                if (room < 0 || !enemies[i].Active || healths[i].Dead || !content.Enemies[enemies[i].Kind].Tethered)
                {
                    continue;
                }

                if (room >= _tethers.Length)
                {
                    Array.Resize(ref _tethers, room + 1);
                }

                _tethers[room]++;
            }
        }
    }

    /// <summary>Whether world Cell (<paramref name="x"/>, <paramref name="y"/>) is within <paramref name="reach"/> Cells of one of <paramref name="braziers"/>, across and down alike.</summary>
    internal static bool NearFlame(IReadOnlyList<(int X, int Y)> braziers, int x, int y, int reach)
    {
        for (var i = 0; i < braziers.Count; i++)
        {
            if (Math.Abs(braziers[i].X - x) <= reach && Math.Abs(braziers[i].Y - y) <= reach)
            {
                return true;
            }
        }

        return false;
    }

    private void Tend(long tick, ref Health health, ref Position at, int radius, EnemyKindId? kind, int burnTicks, int burnEvery, int burnDamage, int grace, bool aflame, int regrowth = 0)
    {
        if (health.Dead)
        {
            return;
        }

        health.Grace = Math.Max(0, health.Grace - 1);
        health.Flash = Math.Max(0, health.Flash - 1);
        if (health.KnockX != 0 || health.KnockY != 0)
        {
            at = Body.Walk(layer, at, health.KnockX, health.KnockY, radius);

            // Knockback dies away by a quarter a tick, and stops once under a sixteenth of a Cell.
            (health.KnockX, health.KnockY) = (health.KnockX * 3 / 4, health.KnockY * 3 / 4);
            if (Math.Abs(health.KnockX) + Math.Abs(health.KnockY) < Position.SubCells / 16)
            {
                (health.KnockX, health.KnockY) = (0, 0);
            }
        }

        var (x, y) = (at.CellX, at.CellY);
        var underfoot = layer.TryGetCell(x, y, out var cell) ? cell.Material : MaterialId.None;

        if (regrowth > 0 && health.Burning == 0 && underfoot is MaterialId.Moss or MaterialId.Grass && tick % regrowth == 0)
        {
            health.Points = Math.Min(health.Max, health.Points + 1);
        }

        // Charged water shocks an enemy standing in it on every tick of the shock's beat, never the Wizard.
        if (kind is not null && underfoot == MaterialId.ChargedWater && tick % ShockEvery == 0)
        {
            var before = health.Points;
            if (health.Hurt(ShockDamage, 0))
            {
                _wounds.Add((x, y, before - health.Points));
                _events.Add((BodyEvent.Shocked, x, y, kind));
            }
        }

        if (underfoot is MaterialId.Water or MaterialId.ChargedWater)
        {
            if (health.Burning > 0)
            {
                health.Burning = 0;
                _events.Add((BodyEvent.Quenched, x, y, kind));
            }

            return;
        }

        // An enemy's body touches a brazier's flame while its foot is within its radius of the brazier's.
        if (aflame || underfoot == MaterialId.Fire || (kind is not null && NearFlame(_braziers, x, y, radius)))
        {
            if (health.Burning == 0)
            {
                _events.Add((BodyEvent.Ignited, x, y, kind));
                health.Burning = burnTicks;
            }
            else if (health.Burning < burnTicks - burnEvery)
            {
                // Kept alight by whole steps, so it is still hurt every burnEvery ticks.
                health.Burning += burnEvery;
            }
        }

        if (health.Burning == 0)
        {
            return;
        }

        // Hurt(0) would still grant Grace and flash, so a body that takes no burn damage is never hurt.
        var points = health.Points;
        if (--health.Burning % burnEvery == 0 && burnDamage > 0 && health.Hurt(burnDamage, grace) && kind is not null)
        {
            _wounds.Add((x, y, points - health.Points));
        }

        if (health.Burning % SpreadEvery == 0 && underfoot != MaterialId.Fire && MaterialCatalog.Get(underfoot).BurnTicks > 0)
        {
            layer.Place(x, y, MaterialId.Fire);
        }
    }
}
