using System.Globalization;
using Wandcrawl.Core.Audio;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Entities;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Raster;
using Wandcrawl.Core.Rendering;

namespace Wandcrawl.Core.Wands;

/// <summary>The base game's Spells and the Wizard's starting Wand. Values are working values; balance is the owner's QA.</summary>
public static class BaseSpells
{
    public const string SparkBolt = "spark-bolt";
    public const string BouncingBurst = "bouncing-burst";
    public const string Lightning = "lightning";
    public const string Fireball = "fireball";
    public const string Trigger = "trigger";
    public const string FireTrail = "fire-trail";
    public const string ProjectilePlus = "projectile-plus";
    public const string DamagePlus = "damage-plus";
    public const string AreaPlus = "area-plus";
    public const string ChainPlus = "chain-plus";
    public const string RicochetPlus = "ricochet-plus";
    public const string ForkPlus = "fork-plus";
    public const string HomingPlus = "homing-plus";
    public const string ExplodePlus = "explode-plus";
    public const string PiercePlus = "pierce-plus";
    public const string SpeedPlus = "speed-plus";
    public const string DurationPlus = "duration-plus";
    public const string EfficiencyPlus = "efficiency-plus";
    public const string MulticastPlus = "multicast-plus";

    /// <summary>The Modifiers whose strength grows with their Rank, named with a "+", in registration order.</summary>
    public static IReadOnlyList<string> RankedModifiers { get; } = [ProjectilePlus, DamagePlus, AreaPlus, ChainPlus, RicochetPlus, ForkPlus, HomingPlus, ExplodePlus, PiercePlus, SpeedPlus, DurationPlus, EfficiencyPlus, MulticastPlus];

    /// <summary>The base Spells' names, in registration order.</summary>
    public static IReadOnlyList<string> Names { get; } = [SparkBolt, BouncingBurst, Lightning, Fireball, Trigger, FireTrail, .. RankedModifiers];

    private const int Sub = Position.SubCells;

    /// <summary>The starting Wand's Wand Stats.</summary>
    public static WandStats StartingStats { get; } = new(Mana: 120, ManaChargeSpeed: 40, CastDelay: 8, RechargeTime: 24, SpellsPerCast: 1, Shuffle: false, Capacity: 5, Spread: WandStats.Degrees(5), Sockets: 1);

    /// <summary>The Starting Spells a run opens on the Spell Choice of, in the order its panels show.</summary>
    public static IReadOnlyList<string> StartingSpells { get; } = [Fireball, SparkBolt, Lightning];

    /// <summary>The starting Deck where no Starting Spell is chosen: one Spark Bolt. Four places and every Socket are left free for Spells found.</summary>
    public static IReadOnlyList<string> StartingDeck { get; } = [SparkBolt];

    /// <summary>The starting Wand, its Spells read from <paramref name="content"/>, drawing from <paramref name="rng"/>.</summary>
    public static Wand StartingWand(Content content, Rng rng) => Make(content, StartingStats, StartingDeck, rng);

    /// <summary>
    /// A Wand of <paramref name="stats"/> holding the places spelled by <paramref name="deck"/> in Wand order. A place is
    /// its Projectile's key (or "-" for none), then each of its Modifiers after a "+", a Trigger's Payload after a "/";
    /// any Spell of a Rank above 1 is followed by a "*" and its Rank: "fireball*2+damage-plus*3+fire-trail+trigger/bouncing-burst".
    /// </summary>
    public static Wand Make(Content content, WandStats stats, IEnumerable<string> deck, Rng rng)
    {
        var places = deck.ToList();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(places.Count, stats.Capacity, nameof(deck));
        var slots = new SpellId?[Wand.SlotCount(stats)];
        var ranks = new int[slots.Length];
        for (var place = 0; place < places.Count; place++)
        {
            var parts = places[place].Split('+');
            var (projectile, rank) = Ranked(parts[0]);
            var sockets = Math.Min(Wand.MaxSockets, stats.Sockets + (projectile is "-" or "" ? 0 : rank - 1));
            if (parts.Length - 1 > sockets)
            {
                throw new ArgumentException($"'{places[place]}' has more Modifiers than its {sockets} Sockets.", nameof(deck));
            }

            (slots[place], ranks[place]) = projectile is "-" or "" ? ((SpellId?)null, 0) : (Find(content, projectile, SpellKind.Projectile), rank);
            for (var s = 1; s < parts.Length; s++)
            {
                var (modifier, payload) = parts[s].Split('/') switch
                {
                    [var m] => (m, null),
                    [var m, var p] => (m, p),
                    _ => throw new ArgumentException($"'{parts[s]}' has more than one Payload.", nameof(deck)),
                };
                var socket = stats.Capacity + (place * Wand.MaxSockets) + s - 1;
                var (key, strength) = Ranked(modifier);
                (slots[socket], ranks[socket]) = (Find(content, key, SpellKind.Modifier), strength);
                if (payload is not null)
                {
                    var (released, level) = Ranked(payload);
                    var slot = stats.Capacity + ((stats.Capacity + place) * Wand.MaxSockets) + s - 1;
                    (slots[slot], ranks[slot]) = (Find(content, released, SpellKind.Projectile), level);
                }
            }
        }

        return new Wand(content.Spells, stats, slots, rng, ranks);
    }

    /// <summary>Each place of <paramref name="wand"/> spelled as <see cref="Make"/> reads it, empty trailing places left out.</summary>
    public static IReadOnlyList<string> Spell(Registry<SpellId, SpellDef> spells, Wand wand)
    {
        string Of(int slot) => wand.Slots[slot] is { } id
            ? spells[id].Id.Key + (wand.RankOf(slot) > 1 ? string.Create(CultureInfo.InvariantCulture, $"*{wand.RankOf(slot)}") : "")
            : "-";
        var places = new List<string>();
        for (var place = 0; place < wand.Places.Count; place++)
        {
            var text = Of(place);
            for (var s = 0; s < wand.SocketsOf(place); s++)
            {
                if (wand.Slots[wand.SocketSlot(place, s)] is not null)
                {
                    text += "+" + Of(wand.SocketSlot(place, s)) + (wand.Slots[wand.PayloadSlot(place, s)] is not null ? "/" + Of(wand.PayloadSlot(place, s)) : "");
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

    /// <summary>A Spell's key and its Rank from how a Deck spells it: "fireball*2" is Fireball of Rank 2, "fireball" of Rank 1.</summary>
    private static (string Key, int Rank) Ranked(string text) => text.Split('*') switch
    {
        [var key] => (key, 1),
        [var key, var n] when int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out var rank) && rank >= 1 => (key, rank),
        _ => throw new ArgumentException($"'{text}' has a Rank that is not a whole number from 1, or more than one '*'.", nameof(text)),
    };

    internal static SpellId Find(Content content, string key, SpellKind kind)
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
        var spark = new ProjectileStats(Damage: 9, Speed: Sub * 7 / 2, Lifetime: 50);

        Add(new(builder.Id(SparkBolt), SpellKind.Projectile)
        {
            Name = "SPARK BOLT",
            Description = "A QUICK BOLT OF ARCANE ENERGY.",
            Mana = 5,
            CastDelay = 3,
            Spread = WandStats.Degrees(-1),
            Projectile = spark,
            Tags = SpellTags.Bolt,
            Look = SpriteNames.SparkLook,
            Effect = new(EffectLook.Arcane) { Trail = MoteKind.Glint, TrailEvery = 2, Sparks = 6 },
        });
        Add(new(builder.Id(BouncingBurst), SpellKind.Projectile)
        {
            Name = "BOUNCING BURST",
            Description = "A SLOW GOLDEN BURST THAT BOUNCES OFF WALLS UP TO 10 TIMES.",
            Mana = 5,
            CastDelay = -2,
            Projectile = new(Damage: 9, Speed: Sub * 5 / 2, Lifetime: 120, Bounces: 10),
            Tags = SpellTags.Burst,
            Look = SpriteNames.BurstLook,
            Impact = SoundCue.Bounce,
            Effect = new(EffectLook.Gold) { Trail = MoteKind.Ember, TrailEvery = 1, Sparks = 8 },
        });
        Add(new(builder.Id(Lightning), SpellKind.Projectile)
        {
            Name = "LIGHTNING",
            Description = "A FAST BOLT THAT ARCS ON FROM WHAT IT HITS TO 3 MORE ENEMIES.",
            Mana = 10,
            CastDelay = 6,
            Projectile = new(Damage: 12, Speed: Sub * 6, Lifetime: 24) { Chains = 3 },
            Tags = SpellTags.Bolt,
            Look = SpriteNames.LightningLook,
            Impact = SoundCue.Zap,
            Effect = new(EffectLook.Storm) { Trail = MoteKind.Glint, TrailEvery = 1, Sparks = 8 },
        });
        Add(new(builder.Id(Fireball), SpellKind.Projectile)
        {
            Name = "FIREBALL",
            Description = "A SLOW BALL OF FIRE THAT EXPLODES WHERE IT HITS, SETTING ALL NEAR IT ALIGHT.",
            Mana = 15,
            CastDelay = 12,
            Projectile = new(Damage: 15, Speed: Sub * 2, Lifetime: 100) { Blast = 12, Ignites = true },
            Tags = SpellTags.Blast,
            Look = SpriteNames.FireballLook,
            Impact = SoundCue.Explosion,
            Effect = new(EffectLook.Fire) { Trail = MoteKind.Flame, TrailEvery = 1, Sparks = 10 },
        });
        Add(new(builder.Id(Trigger), SpellKind.Modifier)
        {
            Name = "TRIGGER",
            Description = "WHERE THE PROJECTILE HITS, IT RELEASES THE PROJECTILE IN THIS SOCKET'S PAYLOAD, WITH THE SAME MODIFIERS.",
            ManaMultiplier = 110,
            Trigger = true,
            Combines = false,
        });
        Add(new(builder.Id(FireTrail), SpellKind.Modifier)
        {
            Name = "FIRE TRAIL",
            Description = "THE PROJECTILE SETS ALIGHT EVERY CELL IT CROSSES.",
            ManaMultiplier = 130,
            Combines = false,
            Modify = (p, _) => p with { Trail = MaterialId.Fire },
        });

        // Each Modifier named with a "+": its strength at every Rank. Only Rank 1 lies on Pedestals; combining makes the rest.
        void Plus(string key, string name, int mana, Func<int, string> describe, Func<int, ProjectileStats, ProjectileStats>? modify, int castDelay = 0, int copies = 0, int draws = 0, SpellTags supports = SpellTags.Any) =>
            Add(new SpellDef(builder.Id(key), SpellKind.Modifier)
            {
                Name = name + "+",
                Description = describe(1),
                DescribeAt = describe,
                ManaMultiplier = mana,
                CastDelay = castDelay,
                ExtraProjectiles = copies,
                ExtraDraws = draws,
                Supports = supports,
                Modify = modify is null ? null : (p, rank) => modify(rank, p),
            });
        static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        static string Plural(int n, string one, string many) => N(n) + " " + (n == 1 ? one : many);

        Plus(ProjectilePlus, "PROJECTILE", 170, r => $"THE PROJECTILE FIRES {Plural(r, "MORE COPY", "MORE COPIES")} OF ITSELF.", null, copies: 1);
        Plus(DamagePlus, "DAMAGE", 140, r => $"THE PROJECTILE DEALS {N(25 + (25 * r))}% MORE DAMAGE.", (r, p) => p with { Damage = p.Damage * (125 + (25 * r)) / 100 }, castDelay: 5);
        Plus(AreaPlus, "AREA", 130, r => $"THE PROJECTILE HITS FROM {N(25 + (25 * r))}% FARTHER AND ITS BLAST REACHES {N(25 + (25 * r))}% WIDER. BLASTS AND BURSTS ONLY.", (r, p) => p with { Area = p.Area + 25 + (25 * r) }, supports: SpellTags.Blast | SpellTags.Burst);
        Plus(ChainPlus, "CHAIN", 140, r => $"WHERE THE PROJECTILE FIRST HITS, IT ARCS ON TO {Plural(r, "MORE ENEMY", "MORE ENEMIES")}. BOLTS ONLY.", (r, p) => p with { Chains = p.Chains + r }, supports: SpellTags.Bolt);
        Plus(RicochetPlus, "RICOCHET", 115, r => $"THE PROJECTILE BOUNCES OFF {N(1 + r)} MORE WALLS. BOLTS AND BLASTS ONLY.", (r, p) => p with { Bounces = p.Bounces + 1 + r }, supports: SpellTags.Bolt | SpellTags.Blast);
        Plus(ForkPlus, "FORK", 150, r => $"WHERE AN ENEMY STOPS THE PROJECTILE, IT SPLITS IN {N(1 + r)}. BOLTS AND BURSTS ONLY.", (r, p) => p with { Forks = Math.Max(p.Forks, 1 + r) }, supports: SpellTags.Bolt | SpellTags.Burst);
        Plus(HomingPlus, "HOMING", 130, r => r == 1 ? "THE PROJECTILE TURNS TOWARD THE NEAREST ENEMY." : "THE PROJECTILE TURNS HARDER TOWARD THE NEAREST ENEMY.", (r, p) => p with { Homing = p.Homing + Math.Min(Turns.Whole * r / 60, Turns.Whole / 12) });
        Plus(ExplodePlus, "EXPLODE", 150, r => r == 1 ? "THE PROJECTILE EXPLODES WHERE IT HITS, HURTING ALL NEAR IT. BOLTS AND BURSTS ONLY." : "THE PROJECTILE EXPLODES WIDER WHERE IT HITS, HURTING ALL NEAR IT. BOLTS AND BURSTS ONLY.", (r, p) => p with { Blast = p.Blast + 6 + (4 * r) }, supports: SpellTags.Bolt | SpellTags.Burst);
        Plus(PiercePlus, "PIERCE", 120, r => $"THE PROJECTILE PASSES THROUGH {Plural(r, "ENEMY", "ENEMIES")}. BOLTS ONLY.", (r, p) => p with { Pierces = p.Pierces + r }, supports: SpellTags.Bolt);
        Plus(SpeedPlus, "SPEED", 110, r => $"THE PROJECTILE FLIES {N(SpeedPercent(r) - 100)}% FASTER.", (r, p) => p with { Speed = p.Speed * SpeedPercent(r) / 100 });
        Plus(DurationPlus, "DURATION", 110, r => $"THE PROJECTILE FLIES {N(25 + (25 * r))}% LONGER.", (r, p) => p with { Lifetime = p.Lifetime * (125 + (25 * r)) / 100 });
        Plus(EfficiencyPlus, "EFFICIENCY", 70, r => $"THE PROJECTILE AND ITS PAYLOADS COST {N(15 * (r + 1))}% LESS MANA.", null);
        Plus(MulticastPlus, "MULTICAST", 130, r => $"THE WAND CASTS THE NEXT {Plural(r, "PROJECTILE", "PROJECTILES")} TOGETHER WITH THIS ONE.", null, draws: 1);
    }

    /// <summary>How fast Speed+ of <paramref name="rank"/> makes its Projectile fly, a percent: 40% faster at Rank 1, 20% more for each Rank, at most three times as fast.</summary>
    private static int SpeedPercent(int rank) => Math.Min(300, 120 + (20 * rank));
}
