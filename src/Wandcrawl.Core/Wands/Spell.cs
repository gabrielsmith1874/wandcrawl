using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;

namespace Wandcrawl.Core.Wands;

/// <summary>The two kinds of Spell the draw rule knows. An engine concept, so a closed enum (ADR 0008, ADR 0013).</summary>
public enum SpellKind : byte
{
    /// <summary>Sits in a place of the Wand, is drawn and fires.</summary>
    Projectile,

    /// <summary>Sits in a Socket and changes only the Projectile of its place and that Projectile's Payloads.</summary>
    Modifier,
}

/// <summary>A Spell in <see cref="Content.Spells"/>.</summary>
public readonly record struct SpellId(int Index) : IHandle<SpellId>
{
    public static SpellId At(int index) => new(index);
}

/// <summary>
/// The Tags of a Projectile, and the Tags a Modifier supports (ADR 0017). An engine concept the Socket rule reads, so
/// a closed set of flags (ADR 0008).
/// </summary>
[Flags]
public enum SpellTags : byte
{
    None = 0,

    /// <summary>A quick bolt that flies straight at what it strikes.</summary>
    Bolt = 1,

    /// <summary>A slow burst that bounces about the Room.</summary>
    Burst = 2,

    /// <summary>A ball that bursts in a Blast where it hits.</summary>
    Blast = 4,

    Any = Bolt | Burst | Blast,
}

/// <summary>A Spell and its Rank (ADR 0017): what a slot of a Wand or a Loose Spell holds.</summary>
public readonly record struct RankedSpell(SpellId Spell, int Rank = 1);

/// <summary>
/// What a Projectile carries into the world. <see cref="Speed"/> is sub-Cells per tick, <see cref="Lifetime"/>
/// ticks, <see cref="Bounces"/> how many walls it bounces off before a wall stops it, and <see cref="Trail"/>
/// the Material it sets in the Cells it passes (<see cref="MaterialId.None"/> for none).
/// </summary>
public readonly record struct ProjectileStats(int Damage, int Speed, int Lifetime, int Bounces = 0, MaterialId Trail = MaterialId.None) : IStateHashed
{
    /// <summary>How many more bodies its first hit arcs on to, each the nearest one not yet struck in sight of the last.</summary>
    public int Chains { get; init; }

    /// <summary>How many bodies it passes through, hurting each, before one stops it.</summary>
    public int Pierces { get; init; }

    /// <summary>How many Projectiles it splits into where a body stops it, 0 for none. They split no more.</summary>
    public int Forks { get; init; }

    /// <summary>How far it turns toward the nearest body each tick, in 1/<see cref="Raster.Turns.Whole"/> of a turn.</summary>
    public int Homing { get; init; }

    /// <summary>The radius of its Blast where it hits, in Cells; 0 for none.</summary>
    public int Blast { get; init; }

    /// <summary>Whether it sets what it hits Burning and its Blast sets the Cells it reaches alight.</summary>
    public bool Ignites { get; init; }

    /// <summary>The percent added to how near it must pass a body to hit it and to the radius of its Blast.</summary>
    public int Area { get; init; }

    /// <summary><paramref name="cells"/> grown by <see cref="Area"/>.</summary>
    public int Grown(int cells) => cells * (100 + Area) / 100;

    public void AddTo(StateHasher hasher)
    {
        hasher.Add(Damage);
        hasher.Add(Speed);
        hasher.Add(Lifetime);
        hasher.Add(Bounces);
        hasher.Add((int)Trail);
        hasher.Add(Chains);
        hasher.Add(Pierces);
        hasher.Add(Forks);
        hasher.Add(Homing);
        hasher.Add(Blast);
        hasher.Add(Ignites ? 1 : 0);
        hasher.Add(Area);
    }
}

/// <summary>
/// One Spell: its kind and the values it adds to a cast (Cast Delay and Recharge Time in ticks, Spread
/// in 1/<see cref="Raster.Turns.Whole"/> of a turn, each may be negative), what a Projectile costs and
/// puts in the world, and what a Modifier does to the Projectile it supports (ADR 0013).
/// </summary>
public sealed record SpellDef(NamespacedId Id, SpellKind Kind) : IDefinition
{
    /// <summary>The name the interface shows, in the letters <see cref="Raster.TinyFont"/> draws.</summary>
    public string Name { get; init; } = "";

    /// <summary>What it does, in a sentence the interface shows, in the letters <see cref="Raster.TinyFont"/> draws.</summary>
    public string Description { get; init; } = "";

    /// <summary>A Projectile's cost in whole Mana. Only a Projectile reads it.</summary>
    public int Mana { get; init; }

    /// <summary>
    /// The Mana Multiplier of a Modifier at Rank 1, a percent: what it takes above 100 adds to its Projectile's cost, below 100 takes from it.
    /// Only a Modifier reads it; see <see cref="ManaExtraAt"/>.
    /// </summary>
    public int ManaMultiplier { get; init; } = 100;

    public int CastDelay { get; init; }

    public int RechargeTime { get; init; }

    public int Spread { get; init; }

    /// <summary>How many more copies of its Projectile a Modifier fires at Rank 1, each rolling its own Spread; each Rank adds as many.</summary>
    public int ExtraProjectiles { get; init; }

    /// <summary>How many more places a Modifier draws into the cast after its own at Rank 1; each Rank adds as many.</summary>
    public int ExtraDraws { get; init; }

    /// <summary>What a Projectile launches at Rank 1.</summary>
    public ProjectileStats Projectile { get; init; }

    /// <summary>What a Modifier does to its Projectile at a Rank.</summary>
    public Func<ProjectileStats, int, ProjectileStats>? Modify { get; init; }

    /// <summary>What a Modifier says it does at a Rank, when it says more than <see cref="Description"/>; null says <see cref="Description"/> at every Rank.</summary>
    public Func<int, string>? DescribeAt { get; init; }

    /// <summary>A Projectile's Tags. Only a Projectile reads it.</summary>
    public SpellTags Tags { get; init; }

    /// <summary>The Tags of the Projectiles a Modifier supports: a Socket under any other Projectile refuses it. Only a Modifier reads it.</summary>
    public SpellTags Supports { get; init; } = SpellTags.Any;

    /// <summary>Whether two of it at the same Rank combine into one of the next Rank.</summary>
    public bool Combines { get; init; } = true;

    /// <summary>Whether a Modifier is a Trigger: its Payload Socket holds a Projectile that its Projectile releases where it hits, with every Modifier of its place. Only a Modifier reads it.</summary>
    public bool Trigger { get; init; }

    /// <summary>The Family of a Modifier that counts as another under a Projectile; null for its own. A Projectile holds one Modifier of each Family.</summary>
    public NamespacedId? Family { get; init; }

    /// <summary>The Family it belongs to: <see cref="Family"/>, or its own id.</summary>
    public NamespacedId FamilyId => Family ?? Id;

    /// <summary>The Sprite name its Projectile is drawn with, one per <see cref="Rendering.SpriteNames.ProjectileDirections"/>.</summary>
    public string Look { get; init; } = "";

    /// <summary>The Sprite name of its icon in the interface.</summary>
    public string Icon { get; init; } = "";

    /// <summary>The Sound Cue its Projectile raises where it bounces or meets something.</summary>
    public SoundCue Impact { get; init; } = SoundCue.Impact;

    /// <summary>How its Projectile glows, trails and hits: presentation only.</summary>
    public Rendering.SpellEffect Effect { get; init; } = Rendering.SpellEffect.Default;

    /// <summary>What a Modifier's Mana Multiplier adds to its Projectile's cost at <paramref name="rank"/>, a percent: half as much again for each Rank above 1.</summary>
    public int ManaExtraAt(int rank) => (ManaMultiplier - 100) * (rank + 1) / 2;

    /// <summary>What a Projectile launches at <paramref name="rank"/>: its damage raised by half its Rank 1 damage for each Rank above 1.</summary>
    public ProjectileStats ProjectileAt(int rank) => Projectile with { Damage = Projectile.Damage * (rank + 1) / 2 };

    /// <summary>Its description at <paramref name="rank"/>.</summary>
    public string DescriptionAt(int rank) => DescribeAt?.Invoke(rank) ?? Description;

    /// <summary>
    /// Its name at <paramref name="rank"/>: a Modifier named with a "+" gains one for each Rank to "+++", then shows its Rank,
    /// "DAMAGE+4"; a Projectile shows its Rank above 1 in Roman numerals, "FIREBALL III".
    /// </summary>
    public string NameAt(int rank)
    {
        if (rank <= 1)
        {
            return Name;
        }

        if (Kind == SpellKind.Modifier)
        {
            return !Name.EndsWith('+') ? Name + "+" + rank.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : rank <= 3 ? Name + new string('+', rank - 1)
                : Name + rank.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return Name + " " + Roman(rank);
    }

    /// <summary><paramref name="n"/> in Roman numerals, for 1 to 3999; its digits past that.</summary>
    internal static string Roman(int n)
    {
        if (n is < 1 or > 3999)
        {
            return n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        (int Value, string Letters)[] steps = [(1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"), (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")];
        var text = "";
        foreach (var (value, letters) in steps)
        {
            while (n >= value)
            {
                (text, n) = (text + letters, n - value);
            }
        }

        return text;
    }
}
