using Arch.Core;
using Wandcrawl.Core.Entities;

namespace Wandcrawl.Core.Rendering;

/// <summary>
/// Where each Entity stood before the latest tick, so a display frame drawn between two ticks can
/// show it part of the way (ADR 0007). Presentation only: never hashed, never read by a system.
/// A scene captures it at the start of every tick, so on a tick where the world holds still an
/// Entity's two positions agree and it is drawn still.
/// </summary>
public sealed class Motion
{
    /// <summary>A blend of this draws the latest tick exactly, as headless renders and Golden Snapshots do.</summary>
    public const int Full = 256;

    /// <summary>Farthest an Entity blends across in one tick, in Cells; a longer move (a respawn or a rehoming) is a jump, drawn at once.</summary>
    public const int MaxBlendCells = 8;

    private static readonly QueryDescription Placed = new QueryDescription().WithAll<Position>();

    private (Position Before, int Version, long Capture)[] _before = [];
    private long _capture;

    /// <summary>Records every Entity's position, before the tick about to run changes them.</summary>
    public void Capture(World world)
    {
        _capture++;
        foreach (ref var chunk in world.Query(Placed))
        {
            var positions = chunk.GetSpan<Position>();
            for (var i = 0; i < chunk.Count; i++)
            {
                var entity = chunk.Entities[i];
                if (entity.Id >= _before.Length)
                {
                    Array.Resize(ref _before, Math.Max(entity.Id + 1, _before.Length * 2));
                }

                _before[entity.Id] = (positions[i], entity.Version, _capture);
            }
        }
    }

    /// <summary>
    /// Where to draw <paramref name="entity"/>, now at <paramref name="now"/>, <paramref name="blend"/>/<see cref="Full"/>
    /// of the way from its position before the latest tick. An Entity new this tick, or one that jumped, is drawn where it is.
    /// </summary>
    public Position At(Entity entity, Position now, int blend)
    {
        if (blend >= Full || entity.Id >= _before.Length)
        {
            return now;
        }

        var (before, version, capture) = _before[entity.Id];
        var (dx, dy) = (now.X - before.X, now.Y - before.Y);
        const int Reach = MaxBlendCells * Position.SubCells;
        if (capture != _capture || version != entity.Version || Math.Abs(dx) > Reach || Math.Abs(dy) > Reach)
        {
            return now;
        }

        return new Position(before.X + (dx * blend >> 8), before.Y + (dy * blend >> 8));
    }
}
