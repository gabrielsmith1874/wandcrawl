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
    public void The_base_spells_are_registered_with_their_kinds_and_sprites()
    {
        Assert.Equal(BaseSpells.Names, Content.Base.Spells.Ids.Select(id => id.Name));
        Assert.Equal(
            [BaseSpells.SparkBolt, BaseSpells.BouncingBurst, BaseSpells.Lightning, BaseSpells.Fireball],
            Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Projectile).Select(s => s.Id.Name));
        Assert.True(Spell(BaseSpells.Trigger).Trigger);

        foreach (var spell in Content.Base.Spells.All)
        {
            Assert.Contains(spell.Icon, SpriteNames.All);
            Assert.False(string.IsNullOrEmpty(spell.Name));
            Assert.False(string.IsNullOrEmpty(spell.Description));
            foreach (var rank in (int[])[1, 2, 3, 4, 12])
            {
                Assert.All(spell.NameAt(rank) + spell.DescriptionAt(rank), c => Assert.Contains(c, "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 -:./!+%'<>?,"));
            }

            if (spell.Kind == SpellKind.Projectile)
            {
                Assert.Contains(SpriteNames.Projectile(spell.Look, 0), SpriteNames.All);
                Assert.True(spell.Projectile.Speed > 0 && spell.Projectile.Lifetime > 0 && spell.Projectile.Damage > 0);
            }
        }
    }

    [Fact]
    public void Lightning_chains_and_a_fireball_explodes_and_ignites_by_default()
    {
        Assert.Equal(3, Spell(BaseSpells.Lightning).Projectile.Chains);
        Assert.True(Spell(BaseSpells.Fireball).Projectile.Blast > 0);
        Assert.True(Spell(BaseSpells.Fireball).Projectile.Ignites);
        Assert.Equal(0, Spell(BaseSpells.SparkBolt).Projectile.Chains + Spell(BaseSpells.SparkBolt).Projectile.Blast);
    }

    [Fact]
    public void Every_modifier_but_efficiency_raises_the_cost_and_fire_trail_sets_a_fire_trail()
    {
        var bolt = Spell(BaseSpells.SparkBolt).Projectile;

        Assert.Equal(MaterialId.Fire, Spell(BaseSpells.FireTrail).Modify!(bolt, 1).Trail);
        Assert.All(Content.Base.Spells.All.Where(s => s.Kind == SpellKind.Modifier && s.Id.Name != BaseSpells.EfficiencyPlus), s => Assert.True(s.ManaMultiplier > 100));
        Assert.True(Spell(BaseSpells.EfficiencyPlus).ManaMultiplier < 100);
    }

    [Theory]
    [InlineData(BaseSpells.ProjectilePlus, 1, 2, 3)]
    [InlineData(BaseSpells.DamagePlus, 50, 75, 100)]
    [InlineData(BaseSpells.AreaPlus, 50, 75, 100)]
    [InlineData(BaseSpells.ChainPlus, 1, 2, 3)]
    [InlineData(BaseSpells.RicochetPlus, 2, 3, 4)]
    [InlineData(BaseSpells.ForkPlus, 2, 3, 4)]
    [InlineData(BaseSpells.HomingPlus, 68, 136, 204)]
    [InlineData(BaseSpells.ExplodePlus, 10, 14, 18)]
    [InlineData(BaseSpells.PiercePlus, 1, 2, 3)]
    [InlineData(BaseSpells.SpeedPlus, 40, 60, 80)]
    [InlineData(BaseSpells.DurationPlus, 50, 75, 100)]
    [InlineData(BaseSpells.EfficiencyPlus, -30, -45, -60)]
    [InlineData(BaseSpells.MulticastPlus, 1, 2, 3)]
    public void A_modifier_named_with_a_plus_grows_stronger_and_dearer_with_its_rank(string name, int one, int two, int three)
    {
        var modifier = Spell(name);

        Assert.Equal((one, two, three), (Gain(name, modifier, 1), Gain(name, modifier, 2), Gain(name, modifier, 3)));
        Assert.True(modifier.Combines);
        Assert.Equal(modifier.Id, modifier.FamilyId);
        Assert.Equal(modifier.Name + "+", modifier.NameAt(2));
        Assert.Equal(modifier.Name + "4", modifier.NameAt(4));
        Assert.True(Math.Abs(modifier.ManaExtraAt(2)) > Math.Abs(modifier.ManaExtraAt(1)));
    }

    [Fact]
    public void Projectiles_show_their_rank_in_roman_numerals_and_triggers_and_fire_trail_never_combine()
    {
        Assert.Equal("FIREBALL", Spell(BaseSpells.Fireball).NameAt(1));
        Assert.Equal("FIREBALL IV", Spell(BaseSpells.Fireball).NameAt(4));
        Assert.Equal("DAMAGE+++", Spell(BaseSpells.DamagePlus).NameAt(3));
        Assert.Equal("DAMAGE+4", Spell(BaseSpells.DamagePlus).NameAt(4));
        Assert.False(Spell(BaseSpells.Trigger).Combines);
        Assert.False(Spell(BaseSpells.FireTrail).Combines);
    }

    [Fact]
    public void Every_base_spell_lies_on_pedestals_since_combining_makes_every_higher_rank()
    {
        var spells = Content.Base.Spells;

        Assert.DoesNotContain(spells.Handles, spells.IsExcluded);
    }

    [Fact]
    public void Each_projectile_has_a_tag_and_the_tag_bound_modifiers_support_only_some()
    {
        Assert.Equal(SpellTags.Bolt, Spell(BaseSpells.SparkBolt).Tags);
        Assert.Equal(SpellTags.Bolt, Spell(BaseSpells.Lightning).Tags);
        Assert.Equal(SpellTags.Burst, Spell(BaseSpells.BouncingBurst).Tags);
        Assert.Equal(SpellTags.Blast, Spell(BaseSpells.Fireball).Tags);
        Assert.Equal(SpellTags.Bolt, Spell(BaseSpells.ChainPlus).Supports);
        Assert.Equal(SpellTags.Bolt, Spell(BaseSpells.PiercePlus).Supports);
        Assert.Equal(SpellTags.Blast | SpellTags.Burst, Spell(BaseSpells.AreaPlus).Supports);
        Assert.Equal(SpellTags.Any, Spell(BaseSpells.DamagePlus).Supports);
        Assert.ThrowsAny<ArgumentException>(() => BaseSpells.Make(Content.Base, BaseSpells.StartingStats, ["fireball+chain-plus"], new Rng(1)));
    }

    /// <summary>What <paramref name="modifier"/> of the Family <paramref name="name"/> at <paramref name="rank"/> adds to a plain bolt, in that Family's own unit: percent for damage, speed and lifetime.</summary>
    private static int Gain(string name, SpellDef modifier, int rank)
    {
        var bolt = new ProjectileStats(Damage: 100, Speed: 1000, Lifetime: 100);
        var p = modifier.Modify?.Invoke(bolt, rank) ?? bolt;
        return name switch
        {
            BaseSpells.ProjectilePlus => modifier.ExtraProjectiles * rank,
            BaseSpells.MulticastPlus => modifier.ExtraDraws * rank,
            BaseSpells.EfficiencyPlus => modifier.ManaExtraAt(rank),
            BaseSpells.DamagePlus => p.Damage - bolt.Damage,
            BaseSpells.AreaPlus => p.Area,
            BaseSpells.ChainPlus => p.Chains,
            BaseSpells.RicochetPlus => p.Bounces,
            BaseSpells.ForkPlus => p.Forks,
            BaseSpells.HomingPlus => p.Homing,
            BaseSpells.ExplodePlus => p.Blast,
            BaseSpells.PiercePlus => p.Pierces,
            BaseSpells.SpeedPlus => (p.Speed * 100 / bolt.Speed) - 100,
            _ => (p.Lifetime * 100 / bolt.Lifetime) - 100,
        };
    }

    [Fact]
    public void The_starting_wand_holds_one_spark_bolt_in_five_places()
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
        Assert.Equal(4, wand.Places.Count(p => p is null));
        Assert.Equal(["spark-bolt 9", "spark-bolt 9", "spark-bolt 9"], casts);
        Assert.Equal(1, wand.Stats.Sockets);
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
    [InlineData("spark-bolt+damage-plus+damage-plus")]
    [InlineData("spark-bolt+damage-plus*2+damage-plus")]
    [InlineData("spark-bolt+trigger+trigger")]
    [InlineData("spark-bolt*0")]
    [InlineData("spark-bolt*-1")]
    [InlineData("spark-bolt*x")]
    [InlineData("spark-bolt*2*2")]
    [InlineData("spark-bolt*3+damage-plus+fire-trail+trigger+projectile-plus")]
    [InlineData("fireball+pierce-plus")]
    public void A_deck_that_puts_a_spell_where_it_cannot_go_is_refused(string place)
    {
        Assert.ThrowsAny<ArgumentException>(() => BaseSpells.Make(Content.Base, BaseSpells.StartingStats, [place], new Rng(1)));
    }

    [Fact]
    public void A_wand_spelled_out_is_made_again_alike()
    {
        string[] deck = ["spark-bolt*4+damage-plus*2+fire-trail+projectile-plus+trigger/bouncing-burst*2", "-+fire-trail", "bouncing-burst+projectile-plus"];
        var wand = BaseSpells.Make(Content.Base, BaseSpells.StartingStats, deck, new Rng(1));

        Assert.Equal(deck, BaseSpells.Spell(Content.Base.Spells, wand));
    }
}
