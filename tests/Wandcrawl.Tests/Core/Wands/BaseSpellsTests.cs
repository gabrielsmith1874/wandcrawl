using Wandcrawl.Core.Determinism;
using Wandcrawl.Core.Materials;
using Wandcrawl.Core.Mods;
using Wandcrawl.Core.Rendering;
using Wandcrawl.Core.Wands;

namespace Wandcrawl.Tests.Core.Wands;

public class BaseSpellsTests
{
    private static SpellDef Spell(string name) => Content.Base.Spells.Get(NamespacedId.Of(name));

    [Fact]
    public void The_mvp_spells_are_registered_with_their_kinds_and_sprites()
    {
        Assert.Equal(BaseSpells.Names, Content.Base.Spells.Ids.Select(id => id.Name));
        Assert.Equal(SpellKind.Projectile, Spell(BaseSpells.SparkBolt).Kind);
        Assert.Equal(SpellKind.Projectile, Spell(BaseSpells.BouncingBurst).Kind);
        Assert.Equal(SpellKind.Modifier, Spell(BaseSpells.Trigger).Kind);
        Assert.True(Spell(BaseSpells.Trigger).Trigger);
        Assert.Equal(SpellKind.Modifier, Spell(BaseSpells.DamagePlus).Kind);
        Assert.Equal(SpellKind.Modifier, Spell(BaseSpells.FireTrail).Kind);
        Assert.Equal(SpellKind.Modifier, Spell(BaseSpells.DoubleSpell).Kind);

        foreach (var spell in Content.Base.Spells.All)
        {
            Assert.Contains(spell.Icon, SpriteNames.All);
            Assert.False(string.IsNullOrEmpty(spell.Name));
            Assert.False(string.IsNullOrEmpty(spell.Description));
            Assert.All(spell.Name + spell.Description, c => Assert.Contains(c, "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -:./!+%'<>?,"));
            if (spell.Kind == SpellKind.Projectile)
            {
                Assert.Contains(SpriteNames.Projectile(spell.Look, 0), SpriteNames.All);
                Assert.True(spell.Projectile.Speed > 0 && spell.Projectile.Lifetime > 0 && spell.Projectile.Damage > 0);
            }
        }
    }

    [Fact]
    public void The_modifiers_add_damage_a_fire_trail_and_a_copy_and_raise_the_cost()
    {
        var bolt = Spell(BaseSpells.SparkBolt).Projectile;

        Assert.Equal(bolt.Damage + 10, Spell(BaseSpells.DamagePlus).Modify!(bolt).Damage);
        Assert.Equal(MaterialId.Fire, Spell(BaseSpells.FireTrail).Modify!(bolt).Trail);
        Assert.Equal(1, Spell(BaseSpells.DoubleSpell).ExtraProjectiles);
        Assert.True(Spell(BaseSpells.BouncingBurst).Projectile.Bounces > 0);
        Assert.All(Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Modifier), s => Assert.True(s.ManaMultiplier > 100));
    }

    [Fact]
    public void The_starting_wand_holds_two_spark_bolts_in_five_places()
    {
        var wand = BaseSpells.StartingWand(Content.Base, new Rng(1));
        var casts = new List<string>();
        for (var tick = 0; tick < 600 && casts.Count < 3; tick++)
        {
            if (wand.Step(held: true) is { } result)
            {
                casts.Add(string.Join(" + ", result.Projectiles.Select(Describe)));
            }
        }

        Assert.Equal(5, wand.Places.Count);
        Assert.Equal(3, wand.Places.Count(p => p is null));
        Assert.Equal(["spark-bolt 3", "spark-bolt 3", "spark-bolt 3"], casts);
    }

    private static string Describe(CastProjectile p) =>
        $"{Content.Base.Spells[p.Spell].Id.Name} {p.Stats.Damage}"
        + (p.Stats.Trail == MaterialId.Fire ? " fire" : "")
        + (p.Payload is { } payload ? $" [{string.Join(", ", payload.Select(Describe))}]" : "");

    [Theory]
    [InlineData("no-such-spell")]
    [InlineData("damage-plus")]
    [InlineData("spark-bolt+spark-bolt")]
    [InlineData("spark-bolt+damage-plus/spark-bolt")]
    [InlineData("spark-bolt+trigger/damage-plus")]
    [InlineData("spark-bolt+trigger/spark-bolt/spark-bolt")]
    [InlineData("spark-bolt+damage-plus+fire-trail+trigger")]
    public void A_deck_that_puts_a_spell_where_it_cannot_go_is_refused(string place)
    {
        Assert.ThrowsAny<ArgumentException>(() => BaseSpells.Make(Content.Base, BaseSpells.StartingStats, [place], new Rng(1)));
    }

    [Fact]
    public void A_wand_spelled_out_is_made_again_alike()
    {
        string[] deck = ["spark-bolt+damage-plus+trigger/bouncing-burst", "-+fire-trail", "bouncing-burst+double-spell"];
        var wand = BaseSpells.Make(Content.Base, BaseSpells.StartingStats, deck, new Rng(1));

        Assert.Equal(deck, BaseSpells.Spell(Content.Base.Spells, wand));
    }
}
