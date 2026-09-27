using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Raster;

namespace Wandcrawl.Core.Wands;

/// <summary>
/// The Wand Stats. <see cref="Mana"/> is whole Mana; <see cref="ManaChargeSpeed"/> is 1/<see cref="Wand.ManaUnit"/>
/// Mana per tick, so a second adds exactly the stat; <see cref="CastDelay"/> and <see cref="RechargeTime"/>
/// are ticks; <see cref="Spread"/> is 1/<see cref="Turns.Whole"/> of a turn; <see cref="Sockets"/> is how many
/// Modifiers each place can hold (ADR 0013).
/// </summary>
public sealed record WandStats(int Mana, int ManaChargeSpeed, int CastDelay, int RechargeTime, int SpellsPerCast, bool Shuffle, int Capacity, int Spread, int Sockets) : IStateHashed
{
    /// <summary><paramref name="degrees"/> in 1/<see cref="Turns.Whole"/> of a turn, rounded toward zero.</summary>
    public static int Degrees(int degrees) => degrees * Turns.Whole / 360;

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Mana);
        hasher.Add(ManaChargeSpeed);
        hasher.Add(CastDelay);
        hasher.Add(RechargeTime);
        hasher.Add(SpellsPerCast);
        hasher.Add(Shuffle ? 1 : 0);
        hasher.Add(Capacity);
        hasher.Add(Spread);
        hasher.Add(Sockets);
    }
}
