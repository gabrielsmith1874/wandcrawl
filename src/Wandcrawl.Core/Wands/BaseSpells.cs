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

    /// <summary>The Modifiers that combine, each into its stronger form (<see cref="Stronger"/>), in registration order.</summary>
    public static IReadOnlyList<string> Combining { get; } = [ProjectilePlus, DamagePlus, AreaPlus, ChainPlus, RicochetPlus, ForkPlus, HomingPlus, ExplodePlus, PiercePlus, SpeedPlus, DurationPlus];

    /// <summary>The base Spells' names, in registration order.</summary>
    public static IReadOnlyList<string> Names { get; } =
        [SparkBolt, BouncingBurst, Lightning, Fireball, Trigger, FireTrail, .. Combining.SelectMany(name => (string[])[name, Stronger(name)])];

    /// <summary>The name of the Modifier two of <paramref name="name"/> combine into: "projectile-plus-plus" for "projectile-plus".</summary>
    public static string Stronger(string name) => name + "-plus";

    private const int Sub = Position.SubCells;

    /// <summary>The starting Wand's Wand Stats.</summary>
    public static WandStats StartingStats { get; } = new(Mana: 120, ManaChargeSpeed: 40, CastDelay: 8, RechargeTime: 24, SpellsPerCast: 1, Shuffle: false, Capacity: 5, Spread: WandStats.Degrees(5), Sockets: 2);

    /// <summary>The Starting Spells a run opens on the Spell Choice of, in the order its panels show.</summary>
    public static IReadOnlyList<string> StartingSpells { get; } = [Fireball, SparkBolt, Lightning];

    /// <summary>The starting Deck where no Starting Spell is chosen: one Spark Bolt. Four places and every Socket are left free for Spells found.</summary>
    public static IReadOnlyList<string> StartingDeck { get; } = [SparkBolt];

    /// <summary>The starting Wand, its Spells read from <paramref name="content"/>, drawing from <paramref name="rng"/>.</summary>
    public static Wand StartingWand(Content content, Rng rng) => Make(content, StartingStats, StartingDeck, rng);

    /// <summary>
    /// A Wand of <paramref name="stats"/> holding the places spelled by <paramref name="deck"/> in Wand order. A place is
    /// its Projectile's key (or "-" for none), then "*" and how many Sockets it grew by when any, then each of
    /// its Modifiers after a "+", a Trigger's Payload after a "/": "spark-bolt*1+damage-plus+fire-trail+trigger/bouncing-burst".
    /// </summary>
    public static Wand Make(Content content, WandStats stats, IEnumerable<string> deck, Rng rng)
    {
        var places = deck.ToList();
        ArgumentOutOfRangeException.ThrowIfGreaterThan(places.Count, stats.Capacity, nameof(deck));
        var slots = new SpellId?[Wand.SlotCount(stats)];
        var grown = new int[places.Count];
        var pitch = stats.Sockets + Wand.MaxGrown;
        for (var place = 0; place < places.Count; place++)
        {
            var parts = places[place].Split('+');
            var (projectile, growth) = parts[0].Split('*') switch
            {
                [var p] => (p, "0"),
                [var p, var n] => (p, n),
                _ => throw new ArgumentException($"'{parts[0]}' has more than one '*'.", nameof(deck)),
            };
            grown[place] = int.TryParse(growth, NumberStyles.None, CultureInfo.InvariantCulture, out var g) && g <= Wand.MaxGrown
                ? g
                : throw new ArgumentException($"'{parts[0]}' grows by more than {Wand.MaxGrown} Sockets or not by a number.", nameof(deck));
            if (parts.Length - 1 > stats.Sockets + grown[place])
            {
                throw new ArgumentException($"'{places[place]}' has more Modifiers than its {stats.Sockets + grown[place]} Sockets.", nameof(deck));
            }

            slots[place] = projectile is "-" or "" ? null : Find(content, projectile, SpellKind.Projectile);
            for (var s = 1; s < parts.Length; s++)
            {
                var (modifier, payload) = parts[s].Split('/') switch
                {
                    [var m] => (m, null),
                    [var m, var p] => (m, p),
                    _ => throw new ArgumentException($"'{parts[s]}' has more than one Payload.", nameof(deck)),
                };
                slots[stats.Capacity + (place * pitch) + s - 1] = Find(content, modifier, SpellKind.Modifier);
                if (payload is not null)
                {
                    slots[stats.Capacity + ((stats.Capacity + place) * pitch) + s - 1] = Find(content, payload, SpellKind.Projectile);
                }
            }
        }

        return new Wand(content.Spells, stats, slots, rng, grown);
    }

    /// <summary>Each place of <paramref name="wand"/> spelled as <see cref="Make"/> reads it, empty trailing places left out.</summary>
    public static IReadOnlyList<string> Spell(Registry<SpellId, SpellDef> spells, Wand wand)
    {
        var places = new List<string>();
        for (var place = 0; place < wand.Places.Count; place++)
        {
            var text = wand.Places[place] is { } id ? spells[id].Id.Key : "-";
            var grown = wand.SocketsOf(place) - wand.Stats.Sockets;
            text += grown > 0 ? string.Create(CultureInfo.InvariantCulture, $"*{grown}") : "";
            for (var s = 0; s < wand.SocketsOf(place); s++)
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
        Add(new(builder.Id(Lightning), SpellKind.Projectile)
        {
            Name = "LIGHTNING",
            Description = "A FAST BOLT THAT ARCS ON FROM WHAT IT HITS TO 3 MORE ENEMIES.",
            Mana = 10,
            CastDelay = 6,
            Projectile = new(Damage: 4, Speed: Sub * 6, Lifetime: 24) { Chains = 3 },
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
            Projectile = new(Damage: 5, Speed: Sub * 2, Lifetime: 100) { Blast = 12, Ignites = true },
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
        });
        Add(new(builder.Id(FireTrail), SpellKind.Modifier)
        {
            Name = "FIRE TRAIL",
            Description = "THE PROJECTILE SETS ALIGHT EVERY CELL IT CROSSES.",
            ManaMultiplier = 130,
            Modify = p => p with { Trail = MaterialId.Fire },
        });

        // Each combining Modifier (strength 1) and its stronger form (strength 2); only the first lies on Pedestals.
        void Pair(string key, string name, (int One, int Two) mana, (string One, string Two) description, Func<int, ProjectileStats, ProjectileStats>? modify, int castDelay = 0, int copies = 0)
        {
            var (id, into) = (builder.Id(key), builder.Id(Stronger(key)));
            var modifier = new SpellDef(id, SpellKind.Modifier) { CastDelay = castDelay };
            Add(modifier with { Name = name + "+", Description = description.One, ManaMultiplier = mana.One, CombinesInto = into, ExtraProjectiles = copies, Modify = modify is null ? null : p => modify(1, p) });
            Add(modifier with { Id = into, Name = name + "++", Description = description.Two, ManaMultiplier = mana.Two, Family = id, ExtraProjectiles = copies * 2, Modify = modify is null ? null : p => modify(2, p) });
            spells.Exclude(into);
        }

        Pair(ProjectilePlus, "PROJECTILE", (170, 200), ("THE PROJECTILE FIRES ONE MORE COPY OF ITSELF.", "THE PROJECTILE FIRES TWO MORE COPIES OF ITSELF."), null, copies: 1);
        Pair(DamagePlus, "DAMAGE", (140, 160), ("THE PROJECTILE DEALS 10 MORE DAMAGE.", "THE PROJECTILE DEALS 15 MORE DAMAGE."), (strength, p) => p with { Damage = p.Damage + 5 + (5 * strength) }, castDelay: 5);
        Pair(AreaPlus, "AREA", (130, 145), ("THE PROJECTILE HITS FROM 50% FARTHER AND ITS BLAST REACHES 50% WIDER.", "THE PROJECTILE HITS FROM 75% FARTHER AND ITS BLAST REACHES 75% WIDER."), (strength, p) => p with { Area = p.Area + 25 + (25 * strength) });
        Pair(ChainPlus, "CHAIN", (140, 160), ("WHERE THE PROJECTILE FIRST HITS, IT ARCS ON TO 1 MORE ENEMY.", "WHERE THE PROJECTILE FIRST HITS, IT ARCS ON TO 2 MORE ENEMIES."), (strength, p) => p with { Chains = p.Chains + strength });
        Pair(RicochetPlus, "RICOCHET", (115, 125), ("THE PROJECTILE BOUNCES OFF 2 MORE WALLS.", "THE PROJECTILE BOUNCES OFF 3 MORE WALLS."), (strength, p) => p with { Bounces = p.Bounces + 1 + strength });
        Pair(ForkPlus, "FORK", (150, 170), ("WHERE AN ENEMY STOPS THE PROJECTILE, IT SPLITS IN 2.", "WHERE AN ENEMY STOPS THE PROJECTILE, IT SPLITS IN 3."), (strength, p) => p with { Forks = Math.Max(p.Forks, 1 + strength) });
        Pair(HomingPlus, "HOMING", (130, 145), ("THE PROJECTILE TURNS TOWARD THE NEAREST ENEMY.", "THE PROJECTILE TURNS HARD TOWARD THE NEAREST ENEMY."), (strength, p) => p with { Homing = p.Homing + (Turns.Whole * strength / 60) });
        Pair(ExplodePlus, "EXPLODE", (150, 170), ("THE PROJECTILE EXPLODES WHERE IT HITS, HURTING ALL NEAR IT.", "THE PROJECTILE EXPLODES WIDER WHERE IT HITS, HURTING ALL NEAR IT."), (strength, p) => p with { Blast = p.Blast + 6 + (4 * strength) });
        Pair(PiercePlus, "PIERCE", (120, 135), ("THE PROJECTILE PASSES THROUGH 1 ENEMY.", "THE PROJECTILE PASSES THROUGH 2 ENEMIES."), (strength, p) => p with { Pierces = p.Pierces + strength });
        Pair(SpeedPlus, "SPEED", (110, 115), ("THE PROJECTILE FLIES 40% FASTER.", "THE PROJECTILE FLIES 60% FASTER."), (strength, p) => p with { Speed = p.Speed * (120 + (20 * strength)) / 100 });
        Pair(DurationPlus, "DURATION", (110, 115), ("THE PROJECTILE FLIES 50% LONGER.", "THE PROJECTILE FLIES 75% LONGER."), (strength, p) => p with { Lifetime = p.Lifetime * (125 + (25 * strength)) / 100 });
    }
}
