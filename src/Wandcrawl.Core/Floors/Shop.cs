using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Enemies;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Simulation;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// A Ware the Shop sells for <see cref="Price"/> Gold, on a Pedestal, or one a Boss leaves where it falls, with no Price:
/// what it gives, a <see cref="Spell"/> for the Wand, <see cref="Heal"/> points of Health, a Wand <see cref="Upgrade"/>, or
/// more than one. <see cref="Near"/> is whether the Wizard was within <see cref="Reach"/> on the last tick.
/// </summary>
public record struct Ware(SpellId? Spell, int Heal, int Price) : IStateHashed
{
    /// <summary>How near its Cell, on each axis, the Wizard's feet must come to buy it, in Cells.</summary>
    public const int Reach = 8;

    /// <summary>The Wand Upgrade it gives, or null.</summary>
    public WandUpgradeId? Upgrade { get; init; }

    public bool Near { get; set; }

    /// <summary>
    /// Whether the Wand has room for what it gives, its Wand Upgrade still changes the Wand, and the Wizard's Health is not
    /// full while it heals, whatever it costs.
    /// </summary>
    public readonly bool OfUse(Wand wand, in Health health, Registry<WandUpgradeId, WandUpgrade>? upgrades = null) =>
        (Spell is not { } spell || wand.HasRoomFor(spell)) && (Heal == 0 || health.Points < health.Max)
        && (Upgrade is not { } upgrade || upgrades is null || upgrades[upgrade].Applies(wand.Stats));

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Spell?.Index ?? -1);
        hasher.Add(Heal);
        hasher.Add(Price);
        hasher.Add(Upgrade?.Index ?? -1);
        hasher.Add(Near ? 1 : 0);
    }
}

/// <summary>
/// The Shop's stock: two Spells, a Wand Upgrade and a Heart (<see cref="HeartPoints"/> of Health), for Gold. Prices are
/// working values; balance is the owner's QA.
/// </summary>
public static class Shop
{
    /// <summary>Spells for sale in each Shop.</summary>
    public const int Spells = 2;

    public const int SpellPrice = 30;

    public const int UpgradePrice = 40;

    public const int HeartPrice = 15;

    /// <summary>Health a Heart gives back: one Heart.</summary>
    public const int HeartPoints = 2;

    /// <summary>The Wares of a Shop in play: its Spells, a Wand Upgrade and a Heart.</summary>
    public const int Wares = Spells + 2;

    /// <summary>Cells north of the middle of the Shop its Wares stand.</summary>
    public const int North = Pedestal.North;

    /// <summary>Cells from the middle of the Stall to its outermost Wares; the rest stand evenly between.</summary>
    public const int Span = 40;

    /// <summary>
    /// The wares of the Shop of <paramref name="plan"/>, west to east in a row north of its middle, spread evenly <see cref="Span"/>
    /// either way of it: two
    /// Spells drawn from the random pool of <paramref name="spells"/>, different where the pool allows,
    /// a Wand Upgrade of <paramref name="upgrades"/> that still changes a Wand of <paramref name="stats"/> when both are given, and
    /// a Heart. A pure function of the Floor's seed and the Wand Stats, from a stream of its own.
    /// </summary>
    public static IReadOnlyList<(int X, int Y, Ware Ware)> Of(FloorPlan plan, Registry<SpellId, SpellDef> spells, Registry<WandUpgradeId, WandUpgrade>? upgrades = null, WandStats? stats = null)
    {
        var pool = spells.Handles.Where(s => !spells.IsExcluded(s)).ToList();
        var rng = Rng.Stream(plan.Seed, "floor.wares");
        var wares = new List<Ware>();
        for (var i = 0; i < Spells && pool.Count > 0; i++)
        {
            var spell = pool[rng.NextInt(pool.Count)];
            wares.Add(new Ware(spell, 0, SpellPrice));
            if (pool.Count > 1)
            {
                pool.Remove(spell);
            }
        }

        if (upgrades is not null && stats is not null && Roll(upgrades, stats, rng) is { } upgrade)
        {
            wares.Add(new Ware(null, 0, UpgradePrice) { Upgrade = upgrade });
        }

        wares.Add(new Ware(null, HeartPoints, HeartPrice));
        var (cx, cy) = plan.ShapeOf(plan.Shop).Center;
        var gaps = Math.Max(1, wares.Count - 1);
        return [.. wares.Select((w, i) => (cx + (((2 * i) - (wares.Count - 1)) * Span / gaps), cy - North, w))];
    }

    /// <summary>A Wand Upgrade of <paramref name="upgrades"/> drawn from <paramref name="rng"/> among those that still change a Wand of <paramref name="stats"/>, or null when none does.</summary>
    public static WandUpgradeId? Roll(Registry<WandUpgradeId, WandUpgrade> upgrades, WandStats stats, Rng rng)
    {
        var pool = upgrades.Handles.Where(u => !upgrades.IsExcluded(u) && upgrades[u].Applies(stats)).ToList();
        return pool.Count == 0 ? null : pool[rng.NextInt(pool.Count)];
    }
}

/// <summary>
/// Sells the Wizard every Ware it comes within reach of, in Entity order, when its <see cref="Purse"/>
/// holds the Price and the Ware is of use (<see cref="Ware.OfUse"/>): its Spell goes into the Wand, its Wand Upgrade
/// onto the Wand's Wand Stats and its Heal onto the Wizard's Health. A Ware it cannot buy stays, and is refused once as the Wizard comes up to it.
/// </summary>
public sealed class ShopSystem(Entity wizard, Wand wand) : ISystem
{
    /// <summary>Every Ware for sale.</summary>
    public static readonly QueryDescription Stocked = new QueryDescription().WithAll<Ware, Position>();

    private readonly List<Entity> _gone = [];
    private readonly List<Ware> _bought = [];

    /// <summary>The Wares bought on the last tick, in the order bought.</summary>
    public IReadOnlyList<Ware> Bought => _bought;

    /// <summary>Whether the Wizard came up to a Ware it could not buy on the last tick.</summary>
    public bool Refused { get; private set; }

    public static Entity Lay(World world, Position at, Ware ware) => world.Create(at, ware);

    /// <summary>Whether the Wizard standing at <paramref name="wizard"/> is within reach of a Ware at <paramref name="at"/>.</summary>
    public static bool InReach(Position wizard, Position at) =>
        Math.Abs(wizard.CellX - at.CellX) <= Ware.Reach && Math.Abs(wizard.CellY - at.CellY) <= Ware.Reach;

    public void Update(Run run)
    {
        _bought.Clear();
        Refused = false;
        var world = run.World;
        var feet = world.Get<Position>(wizard);
        ref var purse = ref world.Get<Purse>(wizard);
        ref var health = ref world.Get<Health>(wizard);
        foreach (ref var chunk in world.Query(Stocked))
        {
            var wares = chunk.GetSpan<Ware>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                ref var ware = ref wares[i];
                var near = InReach(feet, positions[i]);
                if (near && purse.Gold >= ware.Price && ware.OfUse(wand, health, run.Content.WandUpgrades))
                {
                    purse.Gold -= ware.Price;
                    if (ware.Spell is { } spell)
                    {
                        wand.Put(spell);
                    }

                    if (ware.Upgrade is { } upgrade)
                    {
                        wand.Upgrade(run.Content.WandUpgrades[upgrade].Apply(wand.Stats));
                    }

                    health.Points = Math.Min(health.Max, health.Points + ware.Heal);

                    _bought.Add(ware);
                    _gone.Add(chunk.Entities[i]);
                    continue;
                }

                Refused |= near && !ware.Near;
                ware.Near = near;
            }
        }

        foreach (var entity in _gone)
        {
            world.Destroy(entity);
        }

        _gone.Clear();
    }
}
