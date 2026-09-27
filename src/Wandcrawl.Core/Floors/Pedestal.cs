using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Floors;

/// <summary>A Pedestal: the Spell it holds, standing in Room <see cref="Room"/> at world Cell (<see cref="X"/>, <see cref="Y"/>).</summary>
public readonly record struct Pedestal(int Room, int X, int Y, SpellId Spell)
{
    /// <summary>Pedestals on each Floor.</summary>
    public const int PerFloor = 3;

    /// <summary>Cells north of the middle of its Room a Pedestal stands, inside the clear middle, off the spot a walk through the Room passes.</summary>
    public const int North = 24;

    /// <summary>
    /// The Pedestals of the Floor laid out as <paramref name="plan"/>: <see cref="PerFloor"/> Rooms other
    /// than the start, the exit and the Shop, each holding a Spell drawn from the random pool of
    /// <paramref name="spells"/>. A pure function of the Floor's seed, from a stream of its own, so the
    /// Floor's layout never depends on it.
    /// </summary>
    public static IReadOnlyList<Pedestal> Of(FloorPlan plan, Registry<SpellId, SpellDef> spells)
    {
        var pool = spells.Handles.Where(s => !spells.IsExcluded(s)).ToArray();
        if (pool.Length == 0)
        {
            return [];
        }

        var rooms = plan.Rooms.Select(r => r.Index).Where(r => r != plan.Start && r != plan.Exit && r != plan.Shop).ToList();
        var rng = Rng.Stream(plan.Seed, "floor.pedestals");
        var pedestals = new List<Pedestal>(PerFloor);
        while (pedestals.Count < PerFloor && rooms.Count > 0)
        {
            var i = rng.NextInt(rooms.Count);
            var room = rooms[i];
            rooms.RemoveAt(i);
            var (x, y) = plan.ShapeOf(room).Center;
            pedestals.Add(new Pedestal(room, x, y - North, pool[rng.NextInt(pool.Length)]));
        }

        pedestals.Sort((a, b) => a.Room.CompareTo(b.Room));
        return pedestals;
    }
}
