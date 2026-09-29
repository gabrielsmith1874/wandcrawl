using System.Text.RegularExpressions;
using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>
/// The Spells of the worked examples in docs/design/vision.md, with their values exactly, and a few
/// more for the rules the examples do not reach, registered as the Mod <see cref="Id"/>.
/// </summary>
public sealed partial class ExampleSpells : IMod
{
    public const string Id = "examples";

    public static Content Loaded { get; } = new ContentBuilder().Add(Id, new ExampleSpells()).Build();

    public void Register(ModBuilder builder)
    {
        var spells = builder.Content.Spells;
        var bolt = new ProjectileStats(3, 256, 60);
        spells.Register(new SpellDef(builder.Id("spark-bolt"), SpellKind.Projectile) { Mana = 5, CastDelay = 3, Spread = WandStats.Degrees(-1), Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("trigger"), SpellKind.Modifier) { ManaMultiplier = 120, Trigger = true });
        spells.Register(new SpellDef(builder.Id("bouncing-burst"), SpellKind.Projectile) { Mana = 5, CastDelay = -2, Projectile = bolt with { Bounces = 10 } });
        spells.Register(new SpellDef(builder.Id("projectile-plus"), SpellKind.Modifier) { ManaMultiplier = 200, ExtraProjectiles = 1 });
        spells.Register(new SpellDef(builder.Id("damage-plus"), SpellKind.Modifier) { ManaMultiplier = 150, CastDelay = 5, Modify = (p, rank) => p with { Damage = p.Damage + (10 * rank) } });

        // Beyond the examples.
        spells.Register(new SpellDef(builder.Id("free-bolt"), SpellKind.Projectile) { Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("battery"), SpellKind.Projectile) { Mana = -50, Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("slow-recharge"), SpellKind.Modifier) { RechargeTime = 20 });
        spells.Register(new SpellDef(builder.Id("fast-recharge"), SpellKind.Modifier) { RechargeTime = -50, CastDelay = -40 });
        spells.Register(new SpellDef(builder.Id("scatter"), SpellKind.Modifier) { Spread = WandStats.Degrees(30) });
        spells.Register(new SpellDef(builder.Id("dear-bolt"), SpellKind.Projectile) { Mana = 50, Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("slow-bolt"), SpellKind.Projectile) { Mana = 5, RechargeTime = 7, Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("heavy"), SpellKind.Modifier) { ManaMultiplier = 150, Modify = (p, _) => p with { Damage = p.Damage + 10 } });
        spells.Register(new SpellDef(builder.Id("costly"), SpellKind.Modifier) { ManaMultiplier = 150 });
        spells.Register(new SpellDef(builder.Id("thrifty"), SpellKind.Modifier) { ManaMultiplier = 40 });
        spells.Register(new SpellDef(builder.Id("twin-trigger"), SpellKind.Modifier) { Trigger = true, Combines = false });
        spells.Register(new SpellDef(builder.Id("multicast"), SpellKind.Modifier) { ExtraDraws = 1 });
        spells.Register(new SpellDef(builder.Id("bolt"), SpellKind.Projectile) { Mana = 5, Projectile = bolt, Tags = SpellTags.Bolt });
        spells.Register(new SpellDef(builder.Id("blast"), SpellKind.Projectile) { Mana = 5, Projectile = bolt, Tags = SpellTags.Blast });
        spells.Register(new SpellDef(builder.Id("bolt-only"), SpellKind.Modifier) { Supports = SpellTags.Bolt });
    }

    /// <summary>The example Wand: Spells per Cast 1, no Shuffle, Mana 100 charging 1 a tick, Cast Delay 10, Recharge Time 30, Spread 0, 2 Sockets a place.</summary>
    public static WandStats Stats { get; } = new(Mana: 100, ManaChargeSpeed: 60, CastDelay: 10, RechargeTime: 30, SpellsPerCast: 1, Shuffle: false, Capacity: 10, Spread: 0, Sockets: 2);

    /// <summary>A Wand of <paramref name="deck"/>, its places spelled as <see cref="BaseSpells.Make"/> reads them with the example Spells' names.</summary>
    public static Wand Wand(WandStats stats, params string[] deck) => Seeded(stats, 7, deck);

    public static Wand Seeded(WandStats stats, ulong seed, params string[] deck) =>
        BaseSpells.Make(Loaded, stats, deck.Select(place => SpellName().Replace(place, m => $"{Id}:{m.Value}")), new Rng(seed));

    public static SpellId Spell(string name) => Loaded.Spells.HandleOf(new NamespacedId(Id, name));

    public static string Name(SpellId id) => Loaded.Spells[id].Id.Name;

    /// <summary>A Projectile as the tests read it: "spark-bolt 13", one carrying a Payload "spark-bolt 13 [bouncing-burst 13]".</summary>
    public static string Describe(CastProjectile p) =>
        $"{Name(p.Spell)} {p.Stats.Damage}" + (p.Payload is { } payload ? $" [{string.Join(", ", payload.Select(Describe))}]" : "");

    [GeneratedRegex("[a-z][a-z-]*")]
    private static partial Regex SpellName();
}
