using Wandcrawl.Core.Determinism;

namespace Wandcrawl.Core.Enemies;

/// <summary>
/// The Health of the Wizard or an enemy, with what hits leave on it: Grace (ticks in which no hit
/// lands), the hit flash, the Knockback still moving it (sub-Cells per tick) and the ticks it has
/// left Burning.
/// </summary>
public record struct Health(int Points, int Max) : IStateHashed
{
    /// <summary>Ticks a hit flashes.</summary>
    public const int FlashTicks = 8;

    public int Grace { get; set; }

    public int Flash { get; set; }

    public int Burning { get; set; }

    public int KnockX { get; set; }

    public int KnockY { get; set; }

    public readonly bool Dead => Points <= 0;

    /// <summary>
    /// Takes <paramref name="damage"/> unless in Grace or dead, then holds <paramref name="grace"/> ticks
    /// of Grace and is knocked by (<paramref name="knockX"/>, <paramref name="knockY"/>). Returns whether the hit landed.
    /// </summary>
    public bool Hurt(int damage, int grace, int knockX = 0, int knockY = 0)
    {
        if (Grace > 0 || Dead)
        {
            return false;
        }

        Points = Math.Max(0, Points - damage);
        Grace = grace;
        Flash = FlashTicks;
        if (knockX != 0 || knockY != 0)
        {
            (KnockX, KnockY) = (knockX, knockY);
        }

        return true;
    }

    public readonly void AddTo(StateHasher hasher)
    {
        hasher.Add(Points);
        hasher.Add(Max);
        hasher.Add(Grace);
        hasher.Add(Flash);
        hasher.Add(Burning);
        hasher.Add(KnockX);
        hasher.Add(KnockY);
    }
}
