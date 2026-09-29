using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Simulation;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// A Loose Spell: a Spell of its <see cref="Rank"/> lying in the world, on a Pedestal or where it was dropped. It waits
/// <see cref="Armed"/> for the Wizard to come within <see cref="Reach"/>; one just dropped waits
/// until the Wizard has stepped out of reach first, so it is not taken straight back.
/// </summary>
public record struct LooseSpell(SpellId Spell, bool OnPedestal, bool Armed, int Rank = 1) : IStateHashed
{
    /// <summary>How near its Cell, on each axis, the Wizard's feet must come to take it, in Cells.</summary>
    public const int Reach = 10;

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Spell.Index);
        hasher.Add((OnPedestal ? 1 : 0) | (Armed ? 2 : 0));
        hasher.Add(Rank);
    }
}

/// <summary>
/// Gives the Wizard's Wand every armed Loose Spell it comes within reach of, in Entity order, while the
/// Wand has a free place; a full Wand leaves them lying.
/// </summary>
public sealed class LooseSpellSystem(Entity wizard, Wand wand) : ISystem
{
    /// <summary>Every Loose Spell lying in the world.</summary>
    public static readonly QueryDescription Lying = new QueryDescription().WithAll<LooseSpell, Position>();

    private readonly List<Entity> _gone = [];
    private readonly List<RankedSpell> _taken = [];

    /// <summary>The Spells the Wand took on the last tick, with their Ranks, in the order taken.</summary>
    public IReadOnlyList<RankedSpell> Taken => _taken;

    /// <summary>Lays <paramref name="spell"/> of Rank 1 at <paramref name="at"/>: on a Pedestal, ready to take, or dropped, once the Wizard has stepped away.</summary>
    public static Entity Lay(World world, Position at, SpellId spell, bool onPedestal) => Lay(world, at, new RankedSpell(spell), onPedestal);

    /// <summary>Lays <paramref name="spell"/> at <paramref name="at"/> with its Rank, as <see cref="Lay(World, Position, SpellId, bool)"/> does.</summary>
    public static Entity Lay(World world, Position at, RankedSpell spell, bool onPedestal) =>
        world.Create(at, new LooseSpell(spell.Spell, onPedestal, onPedestal, spell.Rank));

    /// <summary>Whether the Wizard standing at <paramref name="wizard"/> is within reach of a Loose Spell at <paramref name="at"/>.</summary>
    public static bool InReach(Position wizard, Position at) =>
        Math.Abs(wizard.CellX - at.CellX) <= LooseSpell.Reach && Math.Abs(wizard.CellY - at.CellY) <= LooseSpell.Reach;

    public void Update(Run run)
    {
        _taken.Clear();
        var world = run.World;
        var feet = world.Get<Position>(wizard);
        foreach (ref var chunk in world.Query(Lying))
        {
            var spells = chunk.GetSpan<LooseSpell>();
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                ref var loose = ref spells[i];
                var near = InReach(feet, positions[i]);
                if (!loose.Armed)
                {
                    loose.Armed = !near;
                }
                else if (near && wand.Put(loose.Spell, loose.Rank) >= 0)
                {
                    _taken.Add(new(loose.Spell, loose.Rank));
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
}
