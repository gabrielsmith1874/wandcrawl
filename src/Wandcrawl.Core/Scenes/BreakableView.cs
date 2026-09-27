using Arch.Core;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Core.Scenes;

/// <summary>
/// Draws each Breakable still standing as the prop it looks like, and throws shards of it, a ring over
/// the ground and a puff of dust where one breaks: fired clay for an urn, splintered wood for crates and a barrel.
/// Presentation only.
/// </summary>
internal sealed class BreakableView(StructureView props, Effects effects)
{
    // Every Breakable standing in the world.
    private static readonly QueryDescription Standing = new QueryDescription().WithAll<Breakable, Position>();

    private const int Sub = Position.SubCells;

    // What each look breaks into, by PropKind: the Ramp its Sprite is painted in.
    private readonly EffectLook[] _shards = Shards();

    private readonly List<Prop> _standing = [];

    /// <summary>Queues the Breakables of <paramref name="world"/> near the view of <paramref name="camera"/>.</summary>
    public void Queue(WorldRenderer renderer, Camera camera, int width, int height, World world, long tick)
    {
        _standing.Clear();
        foreach (ref var chunk in world.Query(Standing))
        {
            var breakables = chunk.GetSpan<Breakable>();
            var at = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                _standing.Add(new Prop(breakables[i].Look, at[i].CellX, at[i].CellY));
            }
        }

        props.Queue(renderer, camera, width, height, _standing, lit: false, tick);
    }

    /// <summary>Throws the shards and dust of each Breakable broken on the last tick.</summary>
    public void Record(IReadOnlyList<(PropKind Look, int X, int Y)> broken)
    {
        foreach (var (look, x, y) in broken)
        {
            var (sx, sy) = ((x * Sub) + (Sub / 2), (y * Sub) + (Sub / 2));
            var shards = _shards[(int)look];
            effects.Burst(shards, sx, sy, 0, 7, 10, BurstParts.Ring | BurstParts.Flat);
            effects.Spray(MoteKind.Debris, shards, sx, sy, Sub * 5, 20, 260, 0, Turns.Whole, 40, lift: 170, size: 2);
            effects.Spray(MoteKind.Smoke, EffectLook.Dust, sx, sy, Sub * 2, 5, 60, 0, Turns.Whole, 28, lift: 40, size: 3);
        }
    }

    private static EffectLook[] Shards()
    {
        var shards = new EffectLook[Enum.GetValues<PropKind>().Length];
        Array.Fill(shards, EffectLook.Wood);
        shards[(int)PropKind.Urn] = EffectLook.Clay;
        return shards;
    }
}
