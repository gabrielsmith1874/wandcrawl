using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Wands;

/// <summary>The base game's Spells and the Wizard's starting Wand. Values are working values; balance is the owner's QA.</summary>
public static class BaseSpells
{
    public const string SparkBolt = "spark-bolt";
    public const string BouncingBurst = "bouncing-burst";
    public const string SparkBoltWithTrigger = "spark-bolt-trigger";
    public const string DamagePlus = "damage-plus";
    public const string FireTrail = "fire-trail";
    public const string DoubleSpell = "double-spell";

    /// <summary>The base Spells' names, in registration order.</summary>
    public static IReadOnlyList<string> Names { get; } = [SparkBolt, BouncingBurst, SparkBoltWithTrigger, DamagePlus, FireTrail, DoubleSpell];

    private const int Sub = Position.SubCells;

    /// <summary>The starting Wand's Wand Stats.</summary>
    public static WandStats StartingStats { get; } = new(Mana: 120, ManaChargeSpeed: 40, CastDelay: 8, RechargeTime: 24, SpellsPerCast: 1, Shuffle: false, Capacity: 10, Spread: WandStats.Degrees(5));

    /// <summary>
    /// The starting Deck: a Spark Bolt, a Bouncing Burst, a burning Spark Bolt, then a Double Spell whose
    /// Damage Plus drives a Spark Bolt With Trigger carrying a Bouncing Burst, and wraps to the first
    /// Spark Bolt. Two places are left free for Spells found.
    /// </summary>
    public static IReadOnlyList<string> StartingDeck { get; } = [SparkBolt, BouncingBurst, FireTrail, SparkBolt, DoubleSpell, DamagePlus, SparkBoltWithTrigger, BouncingBurst];

    /// <summary>The starting Wand, its Spells read from <paramref name="content"/>, drawing from <paramref name="rng"/>.</summary>
    public static Wand StartingWand(Content content, Rng rng) => Make(content, StartingStats, StartingDeck, rng);

    /// <summary>A Wand of <paramref name="stats"/> holding the Spells named by <paramref name="deck"/> (their keys) in order.</summary>
    public static Wand Make(Content content, WandStats stats, IEnumerable<string> deck, Rng rng) =>
        new(content.Spells, stats, [.. deck.Select(key => (SpellId?)(content.Spells.TryFind(key, out var id) ? id : throw new ArgumentException($"No Spell '{key}' is registered.", nameof(deck))))], rng);

    internal static void Register(ModBuilder builder)
    {
        var spells = builder.Content.Spells;
        void Add(SpellDef def) => spells.Register(def with { Icon = SpriteNames.SpellIcon(def.Id.Name) });
        var spark = new ProjectileStats(Damage: 3, Speed: Sub * 7 / 2, Lifetime: 50);

        Add(new(builder.Id(SparkBolt), SpellKind.Projectile)
        {
            Name = "SPARK BOLT",
            Mana = 5,
            CastDelay = 3,
            Spread = WandStats.Degrees(-1),
            Projectile = spark,
            Look = SpriteNames.SparkLook,
            Effect = new(EffectLook.Arcane) { Trail = MoteKind.Glint, TrailEvery = 2, Sparks = 6 },
        });
        Add(new(builder.Id(BouncingBurst), SpellKind.Projectile)
        {
            Name = "BOUNCING BURST",
            Mana = 5,
            CastDelay = -2,
            Projectile = new(Damage: 3, Speed: Sub * 5 / 2, Lifetime: 120, Bounces: 10),
            Look = SpriteNames.BurstLook,
            Impact = SoundCue.Bounce,
            Effect = new(EffectLook.Gold) { Trail = MoteKind.Ember, TrailEvery = 1, Sparks = 8 },
        });
        Add(new(builder.Id(SparkBoltWithTrigger), SpellKind.Trigger)
        {
            Name = "SPARK BOLT WITH TRIGGER",
            Mana = 10,
            CastDelay = 3,
            Spread = WandStats.Degrees(-1),
            Projectile = spark,
            Look = SpriteNames.TriggerLook,
            Impact = SoundCue.Release,
            Effect = new(EffectLook.Crystal) { Trail = MoteKind.Glint, TrailEvery = 1, Sparks = 12, HitRadius = 8 },
        });
        Add(new(builder.Id(DamagePlus), SpellKind.Modifier)
        {
            Name = "DAMAGE PLUS",
            Mana = 5,
            CastDelay = 5,
            Modify = p => p with { Damage = p.Damage + 10 },
        });
        Add(new(builder.Id(FireTrail), SpellKind.Modifier)
        {
            Name = "FIRE TRAIL",
            Mana = 10,
            Modify = p => p with { Trail = MaterialId.Fire },
        });
        Add(new(builder.Id(DoubleSpell), SpellKind.Multicast)
        {
            Name = "DOUBLE SPELL",
            Draws = 2,
        });
    }
}
