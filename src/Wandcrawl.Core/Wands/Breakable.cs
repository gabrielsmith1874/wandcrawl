using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Generation;
using Wandcrawl.Core.Materials;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// A Breakable: an urn, a stack of crates or a barrel standing in a Room, drawn as the prop
/// <paramref name="Look"/>. A Projectile passing within <see cref="Radius"/> of its foot, or a Blast
/// reaching it, breaks it, and it spills <paramref name="Spill"/> (none for <see cref="MaterialId.None"/>)
/// where it stood. It is no body: nothing collides with it, and no Chain or Homing seeks it.
/// </summary>
public record struct Breakable(PropKind Look, MaterialId Spill) : IStateHashed
{
    /// <summary>How near its foot a Projectile's ground point must pass to break it, in Cells, grown by the Projectile's Area.</summary>
    public const int Radius = 4;

    /// <summary>How many Cells of its Material a broken Breakable spills.</summary>
    public const int SpillCells = MaterialLayer.MaxDepositCells;

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add((int)Look);
        hasher.Add((int)Spill);
    }
}
