using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Wands;

/// <summary>
/// The Spells of the worked examples in docs/design/vision.md, with their values exactly, and a few
/// more for the rules the examples do not reach, registered as the Mod <see cref="Id"/>.
/// </summary>
public sealed class ExampleSpells : IMod
{
    public const string Id = "examples";

    public static Content Loaded { get; } = new ContentBuilder().Add(Id, new ExampleSpells()).Build();

    public void Register(ModBuilder builder)
    {
        var spells = builder.Content.Spells;
        var bolt = new ProjectileStats(3, 256, 60);
        spells.Register(new SpellDef(builder.Id("spark-bolt"), SpellKind.Projectile) { Mana = 5, CastDelay = 3, Spread = WandStats.Degrees(-1), Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("trigger"), SpellKind.Trigger) { Mana = 10, CastDelay = 3, Spread = WandStats.Degrees(-1), Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("bouncing-burst"), SpellKind.Projectile) { Mana = 5, CastDelay = -2, Projectile = bolt with { Bounces = 10 } });
        spells.Register(new SpellDef(builder.Id("double-spell"), SpellKind.Multicast) { Draws = 2 });
        spells.Register(new SpellDef(builder.Id("damage-plus"), SpellKind.Modifier) { Mana = 5, CastDelay = 5, Modify = p => p with { Damage = p.Damage + 10 } });

        // Beyond the examples.
        spells.Register(new SpellDef(builder.Id("free-bolt"), SpellKind.Projectile) { Projectile = bolt });
        spells.Register(new SpellDef(builder.Id("battery"), SpellKind.Modifier) { Mana = -50 });
        spells.Register(new SpellDef(builder.Id("slow-recharge"), SpellKind.Modifier) { RechargeTime = 20 });
        spells.Register(new SpellDef(builder.Id("fast-recharge"), SpellKind.Modifier) { RechargeTime = -50, CastDelay = -40 });
        spells.Register(new SpellDef(builder.Id("scatter"), SpellKind.Modifier) { Spread = WandStats.Degrees(30) });
        spells.Register(new SpellDef(builder.Id("dear-bolt"), SpellKind.Projectile) { Mana = 50, Projectile = bolt });
    }

    /// <summary>The example Wand: Spells per Cast 1, no Shuffle, Mana 100 charging 1 a tick, Cast Delay 10, Recharge Time 30, Spread 0.</summary>
    public static WandStats Stats { get; } = new(Mana: 100, ManaChargeSpeed: 60, CastDelay: 10, RechargeTime: 30, SpellsPerCast: 1, Shuffle: false, Capacity: 10, Spread: 0);

    public static Wand Wand(WandStats stats, params string[] deck) => Seeded(stats, 7, deck);

    public static Wand Seeded(WandStats stats, ulong seed, params string[] deck) =>
        new(Loaded.Spells, stats, [.. deck.Select(n => (SpellId?)Loaded.Spells.HandleOf(new NamespacedId(Id, n)))], new Rng(seed));

    public static string Name(SpellId id) => Loaded.Spells[id].Id.Name;

    /// <summary>A Projectile as the tests read it: "spark-bolt 13", a Trigger with its Payload "trigger 13 [bouncing-burst 3]".</summary>
    public static string Describe(CastProjectile p) =>
        $"{Name(p.Spell)} {p.Stats.Damage}" + (p.Payload is { } payload ? $" [{string.Join(", ", payload.Select(Describe))}]" : "");
}
