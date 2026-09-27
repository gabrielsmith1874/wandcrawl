using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Movement;

namespace Wandcrawl.Core.Floors;

/// <summary>
/// A Vent on world Cell (<paramref name="X"/>, <paramref name="Y"/>), which runs for <paramref name="Burst"/>
/// ticks of every <paramref name="Period"/>, the first from tick <paramref name="Phase"/>. What it does
/// follows from its <paramref name="Material"/>: fire and sparks are set on every Cell of the Inside within
/// <paramref name="Radius"/> each tick of the burst. Gas and liquid spread from the Vent out to
/// <paramref name="Radius"/> over the burst, into bare Cells only, so they never put out what burns:
/// gas over open ground, a liquid only where the Room laid it, refilling its pools without flooding the ground round them.
/// </summary>
public readonly record struct Vent(int X, int Y, MaterialId Material, int Period, int Phase = 0, int Burst = 1, int Radius = 0)
{
    /// <summary>Whether it runs on <paramref name="tick"/>: a pure function of the tick, so it keeps no state.</summary>
    public bool RunsOn(long tick) => tick >= Phase && (tick - Phase) % Period < Burst;
}

/// <summary>The Vents of a Room, run by the scene each tick while their Cells lie in the Active Chunks.</summary>
public abstract partial class RoomScript
{
    /// <summary>Its Vents, in a fixed order.</summary>
    public List<Vent> Vents { get; } = [];

    /// <summary>Runs every Vent due on <paramref name="tick"/> whose Cell lies in the Active Chunks, in order.</summary>
    public void RunVents(MaterialLayer layer, long tick)
    {
        foreach (var vent in Vents)
        {
            if (!vent.RunsOn(tick) || !layer.TryGetCell(vent.X, vent.Y, out _))
            {
                continue;
            }

            if (MaterialCatalog.Get(vent.Material).Phase is MaterialPhase.Liquid or MaterialPhase.Gas)
            {
                Spread(layer, vent, (int)((tick - vent.Phase) % vent.Period));
            }
            else
            {
                Ring(vent.Radius, -1, (x, y) =>
                {
                    if (Inside.Contains(x, y))
                    {
                        layer.Place(x, y, vent.Material);
                    }
                }, vent);
            }
        }
    }

    /// <summary>Fills each bare Cell of the ring the Vent reaches on <paramref name="step"/> of its burst that takes its gas or liquid.</summary>
    private void Spread(MaterialLayer layer, Vent vent, int step)
    {
        var liquid = MaterialCatalog.Get(vent.Material).Phase == MaterialPhase.Liquid;
        var outer = vent.Radius * (step + 1) / vent.Burst;
        var inner = step == 0 ? -1 : vent.Radius * step / vent.Burst;
        Ring(outer, inner, (x, y) =>
        {
            if (Inside.Contains(x, y) && layer.TryGetCell(x, y, out var cell) && cell.IsBare
                && (liquid ? Interior(x, y).Material == vent.Material : !FootingCatalog.Of(cell).Impassable))
            {
                layer.Place(x, y, vent.Material);
            }
        }, vent);
    }

    /// <summary>Calls <paramref name="each"/> for every world Cell within <paramref name="outer"/> Cells of the Vent and beyond <paramref name="inner"/>, row by row.</summary>
    private static void Ring(int outer, int inner, Action<int, int> each, Vent vent)
    {
        for (var dy = -outer; dy <= outer; dy++)
        {
            var reach = (int)IntMath.Sqrt(((long)outer * outer) - ((long)dy * dy));
            var hole = inner >= Math.Abs(dy) ? (int)IntMath.Sqrt(((long)inner * inner) - ((long)dy * dy)) : -1;
            for (var dx = -reach; dx <= reach; dx++)
            {
                if (Math.Abs(dx) > hole)
                {
                    each(vent.X + dx, vent.Y + dy);
                }
            }
        }
    }
}
