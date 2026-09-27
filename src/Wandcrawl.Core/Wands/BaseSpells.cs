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
    public const string Trigger = "trigger";
    public const string DamagePlus = "damage-plus";
    public const string FireTrail = "fire-trail";
    public const string DoubleSpell = "double-spell";

    /// <summary>The base Spells' names, in registration order.</summary>
    public static IReadOnlyList<string> Names { get; } = [SparkBolt, BouncingBurst, Trigger, DamagePlus, FireTrail, DoubleSpell];

    private const int Sub = Position.SubCells;

    /// <summary>The starting Wand's Wand Stats.</summary>
    public static WandStats StartingStats { get; } = new(Mana: 120, ManaChargeSpeed: 40, CastDelay: 8, RechargeTime: 24, SpellsPerCast: 1, Shuffle: false, Capacity: 5, Spread: WandStats.Degrees(5), Sockets: 2);

    /// <summary>The starting Deck: two Spark Bolts. Three places and every Socket are left free for Spells found.</summary>
    public static IReadOnlyList<string> StartingDeck { get; } = [SparkBolt, SparkBolt];

    /// <summary>The starting Wand, its Spells read from <paramref name="content"/>, drawing from <paramref name="rng"/>.</summary>
    public static Wand StartingWand(Content content, Rng rng) => Make(content, StartingStats, StartingDeck, rng);

    /// <summary>
    /// A Wand of <paramref name="stats"/> holding the places spelled by <paramref name="deck"/> in Wand order. A place is
    /// its Projectile's key (or "-" for none), then each of its Modifiers after a "+", a Trigger's Payload after a "/":
    /// "spark-bolt+damage-plus+trigger/bouncing-burst".
    /// </summary>
    public static Wand Make(Content content, WandStats stats, IEnumerable<string> deck, Rng rng)
    {
        var places = deck.ToList();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(places.Count, stats.Capacity, nameof(deck));
        var slots = new SpellId?[stats.Capacity * (1 + (2 * stats.Sockets))];
        for (var place = 0; place < places.Count; place++)
        {
            var parts = places[place].Split('+');
            if (parts.Length - 1 > stats.Sockets)
            {
                throw new ArgumentException($"'{places[place]}' has more Modifiers than the Wand's {stats.Sockets} Sockets.", nameof(deck));
            }

            slots[place] = parts[0] is "-" or "" ? null : Find(content, parts[0], SpellKind.Projectile);
            for (var s = 1; s < parts.Length; s++)
            {
                var (modifier, payload) = parts[s].Split('/') switch
                {
                    [var m] => (m, null),
                    [var m, var p] => (m, p),
                    _ => throw new ArgumentException($"'{parts[s]}' has more than one Payload.", nameof(deck)),
                };
                slots[stats.Capacity + (place * stats.Sockets) + s - 1] = Find(content, modifier, SpellKind.Modifier);
                if (payload is not null)
                {
                    slots[stats.Capacity + ((stats.Capacity + place) * stats.Sockets) + s - 1] = Find(content, payload, SpellKind.Projectile);
                }
            }
        }

        return new Wand(content.Spells, stats, slots, rng);
    }

    /// <summary>Each place of <paramref name="wand"/> spelled as <see cref="Make"/> reads it, empty trailing places left out.</summary>
    public static IReadOnlyList<string> Spell(Registry<SpellId, SpellDef> spells, Wand wand)
    {
        var places = new List<string>();
        for (var place = 0; place < wand.Places.Count; place++)
        {
            var text = wand.Places[place] is { } id ? spells[id].Id.Key : "-";
            for (var s = 0; s < wand.Stats.Sockets; s++)
            {
                if (wand.Slots[wand.SocketSlot(place, s)] is { } modifier)
                {
                    text += "+" + spells[modifier].Id.Key + (wand.Slots[wand.PayloadSlot(place, s)] is { } payload ? "/" + spells[payload].Id.Key : "");
                }
            }

            places.Add(text);
        }

        while (places.Count > 0 && places[^1] == "-")
        {
            places.RemoveAt(places.Count - 1);
        }

        return places;
    }

    private static SpellId Find(Content content, string key, SpellKind kind)
    {
        if (!content.Spells.TryFind(key, out var id))
        {
            throw new ArgumentException($"No Spell '{key}' is registered.", nameof(key));
        }

        return content.Spells[id].Kind == kind
            ? id
            : throw new ArgumentException(kind == SpellKind.Projectile
                ? $"'{key}' is a Modifier: write it after its Projectile, as 'spark-bolt+{key}'."
                : $"'{key}' is a Projectile: a Socket holds only a Modifier.", nameof(key));
    }

    internal static void Register(ModBuilder builder)
    {
        var spells = builder.Content.Spells;
        void Add(SpellDef def) => spells.Register(def with { Icon = SpriteNames.SpellIcon(def.Id.Name) });
        var spark = new ProjectileStats(Damage: 3, Speed: Sub * 7 / 2, Lifetime: 50);

        Add(new(builder.Id(SparkBolt), SpellKind.Projectile)
        {
            Name = "SPARK BOLT",
            Description = "A QUICK BOLT OF ARCANE ENERGY.",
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
            Description = "A SLOW GOLDEN BURST THAT BOUNCES OFF WALLS UP TO 10 TIMES.",
            Mana = 5,
            CastDelay = -2,
            Projectile = new(Damage: 3, Speed: Sub * 5 / 2, Lifetime: 120, Bounces: 10),
            Look = SpriteNames.BurstLook,
            Impact = SoundCue.Bounce,
            Effect = new(EffectLook.Gold) { Trail = MoteKind.Ember, TrailEvery = 1, Sparks = 8 },
        });
        Add(new(builder.Id(Trigger), SpellKind.Modifier)
        {
            Name = "TRIGGER",
            Description = "WHERE THE PROJECTILE HITS, IT RELEASES THE PROJECTILE IN THIS SOCKET'S PAYLOAD, WITH THE SAME MODIFIERS.",
            ManaMultiplier = 110,
            Trigger = true,
        });
        Add(new(builder.Id(DamagePlus), SpellKind.Modifier)
        {
            Name = "DAMAGE PLUS",
            Description = "THE PROJECTILE DEALS 10 MORE DAMAGE.",
            ManaMultiplier = 140,
            CastDelay = 5,
            Modify = p => p with { Damage = p.Damage + 10 },
        });
        Add(new(builder.Id(FireTrail), SpellKind.Modifier)
        {
            Name = "FIRE TRAIL",
            Description = "THE PROJECTILE SETS ALIGHT EVERY CELL IT CROSSES.",
            ManaMultiplier = 130,
            Modify = p => p with { Trail = MaterialId.Fire },
        });
        Add(new(builder.Id(DoubleSpell), SpellKind.Modifier)
        {
            Name = "DOUBLE SPELL",
            Description = "THE PROJECTILE FIRES ONE MORE COPY OF ITSELF.",
            ManaMultiplier = 170,
            ExtraProjectiles = 1,
        });
    }
}
